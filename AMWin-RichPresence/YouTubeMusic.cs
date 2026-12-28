using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Automation;
using Windows.Media.Control;

namespace AMWin_RichPresence;

internal static class YouTubeMusic {
    // Chromium collapses whitespace in accessible names, SMTC preserves the original metadata.
    private static string Normalize(string text) => Regex.Replace(text, @"\s+", " ").Trim();
    // Chrome appends a localized memory badge after the audio marker.
    internal static string TabCaption(string text) => Regex.Replace(Normalize(text),
        @" - (?:高記憶體用量|High memory usage) - [0-9]{1,5}(?:[.,][0-9]{1,3})? (?:MB|GB)\z", "");
    internal static bool Matches(string title, string caption) {
        if (string.IsNullOrWhiteSpace(title)) return false;
        title = Normalize(title);
        caption = Normalize(caption);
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
        var match = Regex.Match(url, @"\A(?:https://)?music\.youtube\.com/watch\?([^#]*)");
        if (!match.Success) return null;
        string? video = null;
        foreach (var item in match.Groups[1].Value.Split('&')) {
            var pair = item.Split('=', 2);
            if (Uri.UnescapeDataString(pair[0]) != "v") continue;
            if (video != null || pair.Length != 2) return null;
            video = Uri.UnescapeDataString(pair[1]);
            if (!Regex.IsMatch(video, @"\A[A-Za-z0-9_-]{11}\z")) return null;
        }
        return video;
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
            var name = TabCaption(tab.Current.Name);
            if (Matches(title, name) && (selected || name.EndsWith("音訊播放中") || name.EndsWith("Audio playing")
                || name.EndsWith("正在播放音訊") || name.EndsWith("正在播放音效")))
                return window.Current.ProcessId + "/" + window.Current.NativeWindowHandle + "/" +
                    string.Join(".", tab.GetRuntimeId());
        }
        return null;
    }

    private static bool FindStrictTab(string title, out string? video, out bool verified) {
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

    internal readonly record struct AudioTab(string Caption, bool Selected, string? Url);
    private static readonly string[] AudioMarkers = {
        " - 音訊播放中", " - 正在播放音訊", " - 正在播放音效", " - Audio playing"
    };

    internal static bool AudioMatch(string title, AudioTab tab) {
        if (tab.Selected && (tab.Url == null || !Origin(tab.Url))) return false;
        var name = TabCaption(tab.Caption);
        foreach (var suffix in AudioMarkers) {
            if (!name.EndsWith(suffix, StringComparison.Ordinal)) continue;
            var caption = name[..^suffix.Length];
            return (caption.EndsWith(" | YouTube Music", StringComparison.Ordinal) ||
                    caption.EndsWith(" - YouTube Music", StringComparison.Ordinal)) && Matches(title, caption);
        }
        return false;
    }

    // Match the entire set, including duplicate sessions and same-title tabs. Never use first-match wins.
    internal static (int Index, string? Video)? Unique(string[] titles, List<AudioTab> tabs) {
        (int, string?)? result = null;
        for (int i = 0; i < titles.Length; ++i) {
            foreach (var tab in tabs) {
                if (!AudioMatch(titles[i], tab)) continue;
                if (result != null) return null;
                result = (i, tab.Selected ? VideoId(tab.Url!) : null);
            }
        }
        return result;
    }

    private static List<AudioTab> PlayingTabs() {
        var found = new List<AudioTab>();
        var processes = Process.GetProcessesByName("chrome").Select(p => { using (p) return p.Id; }).ToList();
        foreach (var hwnd in Win32.GetTopLevelWindows(processes)) {
            var window = AutomationElement.FromHandle(hwnd);
            if (window.Current.ClassName != "Chrome_WidgetWin_1") continue;
            var strip = window.FindFirst(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Tab));
            if (strip == null) continue;
            foreach (AutomationElement tab in strip.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem))) {
                if (tab.Current.ClassName != "Tab" || tab.Current.ProcessId != window.Current.ProcessId) continue;
                var name = TabCaption(tab.Current.Name);
                if (!name.Contains("YouTube Music", StringComparison.Ordinal) ||
                    !AudioMarkers.Any(a => name.EndsWith(a, StringComparison.Ordinal))) continue;
                if (!tab.TryGetCurrentPattern(SelectionItemPattern.Pattern, out var item)) return new();
                bool selected = ((SelectionItemPattern)item).Current.IsSelected;
                string? url = null;
                if (selected) {
                    var doc = window.FindFirst(TreeScope.Descendants,
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
                    if (doc == null || !doc.TryGetCurrentPattern(ValuePattern.Pattern, out var value)) return new();
                    url = ((ValuePattern)value).Current.Value;
                    if (!Origin(url)) continue;
                    // The tab caption follows playback faster than the minimized document.
                    // Keep origin checks but discard a stale video ID.
                    if (IsIconic(hwnd) && !AudioMarkers.Any(m => name == Normalize(doc.Current.Name) + m))
                        url = "https://music.youtube.com/";
                }
                found.Add(new(name, selected, url));
            }
        }
        return found;
    }

    // Chrome on Windows registers a distinct application ID for the installed PWA.
    internal static bool IsPlayerApp(string id) =>
        id.Equals("Chrome._crx_cinhimbnkkghhklpknlkffjgod", StringComparison.OrdinalIgnoreCase) ||
        id.Equals("Chrome._crx_cinhimbnkkaeohfgghhklpknlkffjgod", StringComparison.OrdinalIgnoreCase);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hwnd);
    private static readonly TabTrust pwaTrust = new();

    // A minimized PWA may keep the previous document title and watch URL.
    // Its dedicated Windows media ID, origin and previously verified window must agree.
    internal static bool AcceptPwa(TabTrust identity, string key, string url, bool exact, bool minimized, long now) {
        if (!Origin(url)) { identity.Reset(); return false; }
        if (!minimized && !exact) return false;
        return identity.Match(key, exact && !minimized, now);
    }

    private static bool PwaDocument(string title, out string? video) {
        video = null;
        var processes = Process.GetProcessesByName("chrome").Select(p => { using (p) return p.Id; }).ToList();
        (string Key, string Url, bool Exact, bool Minimized)? candidate = null;
        foreach (var hwnd in Win32.GetTopLevelWindows(processes)) {
            var window = AutomationElement.FromHandle(hwnd);
            if (window.Current.ClassName != "Chrome_WidgetWin_1" || window.Current.Name != "YouTube Music") continue;
            var doc = window.FindFirst(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
            if (candidate != null || doc == null || !doc.TryGetCurrentPattern(ValuePattern.Pattern, out var value)) {
                pwaTrust.Reset();
                return false;
            }
            var key = $"{window.Current.ProcessId}/{hwnd}/{string.Join(".",doc.GetRuntimeId())}";
            candidate = (key, ((ValuePattern)value).Current.Value, Matches(title, doc.Current.Name), IsIconic(hwnd));
        }
        if (candidate is not { } app || !AcceptPwa(pwaTrust, app.Key, app.Url, app.Exact, app.Minimized, Environment.TickCount64))
            return false;
        if (app.Exact) video = VideoId(app.Url);
        return true;
    }

    internal static string Source { get; private set; } = "idle";
    internal static string CoverStatus { get; private set; } = "idle";
    private static readonly CoverHost covers = new();
    private static Task<string?>? pending;
    private static (string App, string Title, string? Artist, string? Album) pendingKey;
    private static async Task<string?> ResolveCover(Windows.Storage.Streams.IRandomAccessStreamReference thumbnail, Func<bool> allowed) {
        try { return await covers.Resolve(thumbnail, allowed); }
        catch (Exception error) when (error is not OutOfMemoryException) { return null; }
    }
    internal static void ForgetTab() {
        pwaTrust.Reset();
        trust.Reset();
        Source = CoverStatus = "idle";
        Verified = false;
    }

    // A missing or sentinel time must not discard the whole presence.
    internal static void ApplyTimeline(AppleMusicInfo song, DateTime updated, TimeSpan position,
        TimeSpan duration, DateTime now) {
        if (position < TimeSpan.Zero || duration <= position || updated > now ||
            position.Ticks > updated.Ticks) return;
        var start = updated - position;
        if (duration.Ticks > DateTime.MaxValue.Ticks - start.Ticks) return;
        var end = start + duration;
        if (end <= now) return;
        song.PlaybackStart = start;
        song.PlaybackEnd = end;
    }

    internal static Task<AppleMusicInfo?> ReadAsync() => ReadAsync(null);
    internal static async Task<AppleMusicInfo?> ReadAsync(Func<bool>? allowed) {
        Source = CoverStatus = "idle";
        var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        var playing = manager.GetSessions().Where(s =>
            (IsPlayerApp(s.SourceAppUserModelId) || s.SourceAppUserModelId.Equals("Chrome", StringComparison.OrdinalIgnoreCase)) &&
            s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing).ToArray();
        // Dedicated PWA metadata is independent of Chrome tabs. Never pair it with a browser tab.
        var pwa = playing.Where(s => IsPlayerApp(s.SourceAppUserModelId)).ToArray();
        var sessions = pwa.Length == 0 ? playing : pwa;
        Verified = false;
        bool strict = Properties.Settings.Default.StrictYouTube;
        if (pwa.Length > 1 || (pwa.Length == 0 && playing.Length > 0)) pwaTrust.Reset();
        if (sessions.Length == 0) return null;
        if (!strict || sessions.Length != 1) trust.Reset();
        if (strict && sessions.Length != 1) return null;

        var tracks = await Task.WhenAll(sessions.Select(async s => await s.TryGetMediaPropertiesAsync()));
        if (tracks.Any(t => t == null || string.IsNullOrWhiteSpace(t.Title))) return null;
        string? id;
        bool verified;
        int index = 0;
        // Verify playback before asking Chrome UI Automation for tab captions.
        // The homepage can show only "YouTube Music", and the selected tab's
        // document may not implement ValuePattern. Neither invalidates a live report.
        bool fromBridge = false;
        id = null;
        if (ChromeBridge.Enabled && ChromeBridge.TryPlayback(tracks[0].Title, playing.Length, out id)) {
            trust.Reset();
            fromBridge = verified = true;
        } else if (pwa.Length > 0) {
            trust.Reset();
            if (pwa.Length != 1 || !PwaDocument(tracks[0].Title, out id)) return null;
            verified = true;
        } else if (strict) {
            if (!FindStrictTab(tracks[0].Title, out id, out verified) || !verified) return null;
        } else {
            var match = Unique(tracks.Select(t => t.Title).ToArray(), PlayingTabs());
            if (match == null) return null;
            (index, id) = match.Value;
            verified = true;
        }
        var media = tracks[index];
        var session = sessions[index];
        Verified = verified;
        Source = pwa.Length == 1 ? "PWA" : strict ? "strict tab" : "balanced tab";
        if (fromBridge) {
            Source = (pwa.Length == 1 ? "PWA" : "Chrome") + " / extension + Windows";
            if (id == null) CoverStatus = "no verified video";
        } else if (ChromeBridge.Enabled && id == null) {
            // Never re-use a document rejected above for an ambiguous title or player count.
            CoverStatus = "awaiting extension";
        }
        bool MayUpload() => allowed != null && allowed() && Properties.Settings.Default.StrictYouTube == strict &&
            session.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        var song = new AppleMusicInfo(media.Title, "", media.AlbumTitle ?? "", media.Artist ?? "") { IsPaused = false };
        if (id != null) {
            CoverStatus = "YouTube";
            song.SongUrl = "https://music.youtube.com/watch?v=" + id;
            song.CoverArtUrl = $"https://i.ytimg.com/vi/{id}/hqdefault.jpg";
        }
        if (allowed != null && allowed()) {
            if (id == null && verified && media.Thumbnail != null) {
                try {
                    // A slow image host must not hold up the new song or timeline.
                    // Serialize cache access and only consume results for the current track.
                    var key = (session.SourceAppUserModelId, media.Title, media.Artist, media.AlbumTitle);
                    if (pending != null && pending.IsCompleted && pendingKey != key) pending = null;
                    if (pending == null) {
                        pendingKey = key;
                        pending = ResolveCover(media.Thumbnail, MayUpload);
                        await Task.WhenAny(pending, Task.Delay(650));
                    }
                    if (pendingKey == key && pending.IsCompleted) {
                        song.CoverArtUrl = await pending;
                        pending = null;
                    }
                    if (pending != null) CoverStatus = "loading";
                    else if (song.CoverArtUrl == null && allowed()) CoverStatus = "unavailable";
                    else if (song.CoverArtUrl != null) CoverStatus = "verified PNG";
                } catch (Exception ex) when (ex is not OutOfMemoryException) {
                    CoverStatus = "unavailable " + ex.GetType().Name;
                }
                if (song.CoverArtUrl != null) {
                    var current = await session.TryGetMediaPropertiesAsync();
                    if (current?.Title != media.Title || current.Artist != media.Artist || current.AlbumTitle != media.AlbumTitle ||
                        session.GetPlaybackInfo()?.PlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                        return null;
                    if (!MayUpload()) return null;
                }
            }
        }
        var timeline = session.GetTimelineProperties();
        if (timeline != null) ApplyTimeline(song, timeline.LastUpdatedTime.UtcDateTime,
            timeline.Position, timeline.EndTime, DateTime.UtcNow);
        if (Properties.Settings.Default.StrictYouTube != strict ||
            session.GetPlaybackInfo()?.PlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
            return null;
        return song;
    }
}
