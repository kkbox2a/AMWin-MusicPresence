using System;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Automation;
using Windows.Media.Control;

namespace AMWin_RichPresence;

internal static class YouTubeMusic {
    internal static bool Matches(string title, string caption) {
        if (string.IsNullOrWhiteSpace(title)) return false;
        return new[] { " | YouTube Music", " - YouTube Music" }.Any(suffix => {
            var expected = title.Trim() + suffix;
            return caption == expected || caption.StartsWith(expected + " - Google Chrome", StringComparison.Ordinal)
                || caption == expected + " - 正在播放音訊" || caption == expected + " - Audio playing"
                || caption == expected + " - 音訊播放中" || caption == expected + " - 正在播放音效";
        });
    }

    internal static string? VideoId(string url) {
        var result = Regex.Match(url, @"^(?:https://)?music\.youtube\.com/watch\?v=([A-Za-z0-9_-]{11})(?:&|$)");
        return result.Success ? result.Groups[1].Value : null;
    }

    private static bool FindTab(string title, out string? video) {
        video = null;
        var ids = Process.GetProcessesByName("chrome").Select(p => { using (p) return p.Id; }).ToList();
        foreach (var handle in Win32.GetTopLevelWindows(ids)) {
            try {
                var window = AutomationElement.FromHandle(handle);
                var caption = window.Current.Name;
                if (Matches(title, caption)) {
                    var document = window.FindFirst(TreeScope.Descendants,
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
                    if (document != null && document.TryGetCurrentPattern(ValuePattern.Pattern, out var value)) {
                        string url = ((ValuePattern)value).Current.Value;
                        if (!Regex.IsMatch(url, @"^(?:https://)?music\.youtube\.com(?:/|$)")) continue;
                        video = VideoId(url);
                        return true;
                    }
                }
                // Restrict the tab lookup to Chrome's own tab strip.
                var strip = window.FindFirst(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Tab));
                if (strip == null) continue;
                foreach (AutomationElement tab in strip.FindAll(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem))) {
                    if (tab.Current.ClassName != "Tab") continue;
                    var name = tab.Current.Name;
                    if (Matches(title, name) && (name.EndsWith("音訊播放中") || name.EndsWith("Audio playing")
                        || name.EndsWith("正在播放音訊") || name.EndsWith("正在播放音效"))) return true;
                }
            } catch (ElementNotAvailableException) { }
        }
        return false;
    }

    internal static async Task<AppleMusicInfo?> ReadAsync() {
        var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        foreach (var session in manager.GetSessions()) {
            if (!session.SourceAppUserModelId.Equals("Chrome", StringComparison.OrdinalIgnoreCase) ||
                session.GetPlaybackInfo()?.PlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) continue;
            var media = await session.TryGetMediaPropertiesAsync();
            if (media == null || !FindTab(media.Title, out var id)) continue;
            var song = new AppleMusicInfo(media.Title, "", media.AlbumTitle ?? "", media.Artist ?? "") { IsPaused = false };
            if (id != null) {
                song.SongUrl = "https://music.youtube.com/watch?v=" + id;
                song.CoverArtUrl = $"https://i.ytimg.com/vi/{id}/hqdefault.jpg";
            }
            var timeline = session.GetTimelineProperties();
            if (timeline != null && timeline.EndTime > timeline.Position && timeline.Position >= TimeSpan.Zero) {
                var start = timeline.LastUpdatedTime.UtcDateTime - timeline.Position;
                if (start <= DateTime.UtcNow && start + timeline.EndTime > DateTime.UtcNow) {
                    song.PlaybackStart = start;
                    song.PlaybackEnd = start + timeline.EndTime;
                }
            }
            return song;
        }
        return null;
    }
}
