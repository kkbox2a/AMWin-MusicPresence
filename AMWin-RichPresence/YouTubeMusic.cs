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
            var localized = caption.LastIndexOf(" - " + expected, StringComparison.Ordinal);
            var name = localized > 0 ? caption[(localized + 3)..] : caption;
            return name == expected || name.StartsWith(expected + " - Google Chrome", StringComparison.Ordinal)
                || name == expected + " - 正在播放音訊" || name == expected + " - Audio playing"
                || name == expected + " - 音訊播放中" || name == expected + " - 正在播放音效";
        });
    }

    // Windows UI Automation can strip menu accelerator ampersands in window captions.
    // Keep exact matching for tab names and still validate the selected document origin.
    internal static bool WindowMatches(string title, string caption) =>
        Matches(title, caption) || (title.Contains('&') && Matches(title.Replace("&", ""), caption));

    internal static string? VideoId(string url) {
        var result = Regex.Match(url, @"^(?:https://)?music\.youtube\.com/watch\?v=([A-Za-z0-9_-]{11})(?:&|$)");
        return result.Success ? result.Groups[1].Value : null;
    }

    // A track change can briefly remove the media session or leave the old tab title.
    // Retain identity only, never permission to upload without a fresh exact match.
    internal sealed class TabTrust {
        private string? key;
        private long lastMatch;
        internal const long GapMs = 15000;

        internal void Reset() => key = null;

        internal bool Match(string? candidate, bool selectedOrigin, long now) {
            if (selectedOrigin) key = candidate;
            else if (candidate == null || candidate != key || now - lastMatch > GapMs) {
                Reset();
                return false;
            }
            lastMatch = now;
            return true;
        }
    }
    private static readonly TabTrust trust = new();
    internal static bool Origin(string url) => Regex.IsMatch(url, @"\Ahttps://music\.youtube\.com(?:/|\z)");
    internal static bool Verified { get; private set; }
    private static string? TabKey(AutomationElement window, string title, bool selected) {
        var strip = window.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Tab));
        if (strip == null) return null;
        foreach (AutomationElement tab in strip.FindAll(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem))) {
            if (tab.Current.ClassName != "Tab") continue;
            if (!tab.TryGetCurrentPattern(SelectionItemPattern.Pattern, out var item) ||
                ((SelectionItemPattern)item).Current.IsSelected != selected) continue;
            var name = tab.Current.Name;
            if (Matches(title, name) && (selected || name.EndsWith("音訊播放中") || name.EndsWith("Audio playing")
                || name.EndsWith("正在播放音訊") || name.EndsWith("正在播放音效")))
                return window.Current.ProcessId + "/" + window.Current.NativeWindowHandle + "/" +
                    string.Join(".", tab.GetRuntimeId());
        }
        return null;
    }

    private static bool FindTab(string title, out string? video, out bool verified) {
        verified = false;
        video = null;
        var ids = Process.GetProcessesByName("chrome").Select(p => { using (p) return p.Id; }).ToList();
        foreach (var handle in Win32.GetTopLevelWindows(ids)) {
            try {
                var window = AutomationElement.FromHandle(handle);
                var caption = window.Current.Name;
                if (WindowMatches(title, caption)) {
                    var document = window.FindFirst(TreeScope.Descendants,
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
                    if (document != null && document.TryGetCurrentPattern(ValuePattern.Pattern, out var value)) {
                        string url = ((ValuePattern)value).Current.Value;
                        if (!Origin(url)) {
                            trust.Reset();
                            continue;
                        }
                        verified = trust.Match(TabKey(window, title, true), true, Environment.TickCount64);
                        video = VideoId(url);
                        return true;
                    }
                }
                var key = TabKey(window, title, false);
                if (key != null) {
                    verified = trust.Match(key, false, Environment.TickCount64);
                    return true;
                }
            } catch (ElementNotAvailableException) { }
        }
        return false;
    }

    internal static string CoverStatus { get; private set; } = "idle";
    private static readonly CoverHost covers = new();
    internal static void ForgetTab() => trust.Reset();

    internal static Task<AppleMusicInfo?> ReadAsync() => ReadAsync(null);
    internal static async Task<AppleMusicInfo?> ReadAsync(Func<bool>? allowed) {
        CoverStatus = "idle";
        var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        var sessions = manager.GetSessions().Where(s => s.SourceAppUserModelId.Equals("Chrome", StringComparison.OrdinalIgnoreCase) &&
            s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing).ToArray();
        Verified = false;
        if (sessions.Length > 1) {
            trust.Reset();
            return null;
        }
        foreach (var session in sessions) {
            var media = await session.TryGetMediaPropertiesAsync();
            if (media == null || !FindTab(media.Title, out var id, out var verified)) continue;
            Verified = verified;
            var song = new AppleMusicInfo(media.Title, "", media.AlbumTitle ?? "", media.Artist ?? "") { IsPaused = false };
            if (id != null) {
                CoverStatus = "YouTube";
                song.SongUrl = "https://music.youtube.com/watch?v=" + id;
                song.CoverArtUrl = $"https://i.ytimg.com/vi/{id}/hqdefault.jpg";
            }
            if (allowed != null && allowed()) {
                if (id == null && sessions.Length == 1 && verified && media.Thumbnail != null) {
                    try {
                        song.CoverArtUrl = await covers.Resolve(media.Thumbnail, allowed);
                        if (song.CoverArtUrl == null && allowed()) CoverStatus = "unavailable";
                        else if (song.CoverArtUrl != null) CoverStatus = "verified PNG";
                    } catch (Exception ex) when (ex is not OutOfMemoryException) {
                        CoverStatus = "unavailable " + ex.GetType().Name;
                    }
                    if (song.CoverArtUrl != null) {
                        var current = await session.TryGetMediaPropertiesAsync();
                        if (current?.Title != media.Title || current.Artist != media.Artist ||
                            session.GetPlaybackInfo()?.PlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                            return null;
                        if (!allowed()) song.CoverArtUrl = null;
                    }
                }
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
