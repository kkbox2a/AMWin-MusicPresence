using System;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Automation;
using Windows.Media.Control;

namespace AMWin_RichPresence;

// One instance per polling loop. Only a foreground Apple player can establish tab identity.
internal sealed class AppleMusicBrowser {
    private static readonly HttpClient http = new(new HttpClientHandler {
        AllowAutoRedirect = false, UseCookies = false
    }) { Timeout = TimeSpan.FromSeconds(5), MaxResponseContentBufferSize = 512 * 1024 };
    private static readonly string[] markers = {
        " - 音訊播放中", " - 正在播放音訊", " - 正在播放音效", " - Audio playing"
    };
    private readonly YouTubeMusic.TabTrust trust = new();
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hwnd);

    private record Player(string Key, double Position, double Duration, bool Selected, bool Minimized = false);
    internal record Album(string? Art, string? Link, double Duration, string Name, string? ArtistLink = null);
    private (string Title, string Artist, string Album, string Region) track;
    private DateTime lastSeen;
    private readonly CatalogRequest catalog = new();
    // One pending request across tracks. A slow catalog must not stall a
    // presence transition or attach a late result to a different edition.
    internal sealed class CatalogRequest {
        private Task<Album?>? pending;
        private (string, string, string, string) key;
        private DateTime retry;
        internal async Task<Album?> Read((string, string, string, string) identity, DateTime now,
            Func<Task<Album?>> lookup) {
            if (pending != null && key != identity) {
                if (!pending.IsCompleted) return null;
                _ = pending.Exception;
                pending = null;
            }
            if (pending == null) {
                if (now < retry) return null;
                retry = now.AddSeconds(5);
                key = identity;
                pending = lookup();
                await Task.WhenAny(pending, Task.Delay(350));
            }
            if (!pending.IsCompleted) return null;
            var finished = pending;
            pending = null;
            try { return await finished ?? new Album(null, null, 0, ""); }
            catch (Exception e) when (e is HttpRequestException or JsonException or TaskCanceledException) {
                retry = now.AddMinutes(1);
                return null;
            }
        }
    }
    private DateTime? start;
    private double duration;
    private DateTime seekWatermark;
    private Album? album;
    private string? storefront;
    internal string Status { get; private set; } = "idle";
    internal void Reset() {
        trust.Reset();
        storefront = null;
        BreakTimeline();
        Status = "idle";
    }

    internal void BreakTimeline() {
        start = null;
        lastSeen = default;
        seekWatermark = default;
    }

    internal bool ObservePlayback(DateTime now) {
        var previous = lastSeen;
        lastSeen = now;
        return previous != default && now >= previous &&
            now - previous < TimeSpan.FromMilliseconds(YouTubeMusic.TabTrust.GapMs);
    }

    internal static bool Origin(string url) => Regex.IsMatch(url, @"\Ahttps://music\.apple\.com(?:/|\z)");
    internal static bool Artwork(string url) =>
        Regex.IsMatch(url, @"\Ahttps://is[0-9]+(?:-ssl)?\.mzstatic\.com/image/thumb/[a-zA-Z0-9._~%/-]+\z");
    private static string Clean(string value) =>
        Regex.Replace(value.Replace("\u200e", "").Replace("\u200f",""), @"\s+", " ").Trim();
    internal static bool AppleTab(string value) {
        var name = Clean(value);
        return name == "Apple Music" || name.StartsWith("Apple Music - ", StringComparison.Ordinal) ||
            name.EndsWith(" - Apple Music", StringComparison.Ordinal) || name.EndsWith(" on Apple Music", StringComparison.Ordinal);
    }

    private Player? Find(string title) {
        var ids = Process.GetProcessesByName("chrome").Select(p => { using (p) return p.Id; }).ToList();
        Player? found = null;
        int audible = 0;
        foreach (var handle in Win32.GetTopLevelWindows(ids)) {
            var window = AutomationElement.FromHandle(handle);
            if (window.Current.ClassName != "Chrome_WidgetWin_1") continue;
            var strip = window.FindFirst(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Tab));
            if (strip == null) continue;
            foreach (AutomationElement tab in strip.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem))) {
                if (tab.Current.ClassName != "Tab" || tab.Current.ProcessId != window.Current.ProcessId) continue;
                string name = YouTubeMusic.TabCaption(Clean(tab.Current.Name));
                var suffix = markers.FirstOrDefault(m => name.EndsWith(m, StringComparison.Ordinal));
                if (suffix == null) continue;
                if (++audible > 1) { Reset(); return null; }
                if (!AppleTab(name[..^suffix.Length]) ||
                    !tab.TryGetCurrentPattern(SelectionItemPattern.Pattern, out var pattern)) continue;
                var key = $"{window.Current.ProcessId}/{handle}/{string.Join(".", tab.GetRuntimeId())}";
                if (!((SelectionItemPattern)pattern).Current.IsSelected) {
                    found = new(key, 0, 0, false);
                    continue;
                }
                var doc = window.FindFirst(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
                string? path = doc != null && doc.TryGetCurrentPattern(ValuePattern.Pattern, out var v)
                    ? ((ValuePattern)v).Current.Value : null;
                if (!string.IsNullOrEmpty(path) && !Origin(path)) { Reset(); return null; }
                // A minimized Chrome window can keep the previous track's DOM and slider.
                // Only continue a recently verified, still audible tab. Never establish trust here.
                if (IsIconic(handle)) {
                    found = new(key, 0, 0, false, true);
                    continue;
                }
                if (doc == null || string.IsNullOrEmpty(path)) { Reset(); return null; }
                var country = Regex.Match(path, @"\Ahttps://music\.apple\.com/([a-zA-Z]{2})/");
                storefront = country.Success ? country.Groups[1].Value : null;
                var slider = doc.FindFirst(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.AutomationIdProperty, "playback-progress"));
                if (slider == null || !slider.TryGetCurrentPattern(RangeValuePattern.Pattern, out var range)) return null;
                // Match the now-playing title, not a result elsewhere in the library.
                var container = TreeWalker.ControlViewWalker.GetParent(slider);
                bool matches = false;
                for (int depth = 0; depth < 5 && container != null && container.Current.ControlType != ControlType.Document; depth++) {
                    if (container.FindFirst(TreeScope.Descendants,
                        new PropertyCondition(AutomationElement.NameProperty, Clean(title))) != null) {
                        matches = true;
                        break;
                    }
                    container = TreeWalker.ControlViewWalker.GetParent(container);
                }
                if (!matches) return null;
                var info = ((RangeValuePattern)range).Current;
                found = new(key, info.Value, info.Maximum, true);
            }
        }
        return found != null && trust.Match(found.Key, found.Selected, Environment.TickCount64) ? found : null;
    }

    private static string Field(JsonElement row, string name) =>
        row.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";

    internal static async Task<Album?> Lookup(string title, string artist, string collection, string region, bool desktop = false) {
        if (!Regex.IsMatch(region, @"\A[a-zA-Z]{2}\z") || title.Length + artist.Length > 300) return null;
        var term = Uri.EscapeDataString(artist + " " + title);
        var url = $"https://itunes.apple.com/search?media=music&entity=song&country={region}&limit=10&term={term}";
        using var json = JsonDocument.Parse(await http.GetStringAsync(url));
        return desktop ? DesktopAlbum(json, title, artist, collection) : SelectAlbum(json, title, artist, collection);
    }

    // One bounded album snapshot for desktop playback. Only warm the album
    // identified by a verified track link. Never guess the next queue item.
    internal sealed class DesktopCatalog {
        private readonly object gate = new();
        private (string region, string id, long until, JsonDocument? data) snapshot;
        private long nextRequest;
        private int revision;

        internal static string? AlbumId(string? url) {
            if (url == null || !Origin(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;
            var m = Regex.Match(uri.PathAndQuery, @"\A/(?:[a-zA-Z]{2}/)?album/(?:[^/]+/)?([1-9][0-9]*)/?\?i=[1-9][0-9]*\z");
            return m.Success ? m.Groups[1].Value : null;
        }

        internal static Album? FromAlbum(JsonDocument data, string id, string title, string artist, string collection) {
            if (string.IsNullOrWhiteSpace(collection)) return null;
            var hit = SelectAlbum(data, title, artist, collection, includeArtist: true);
            return hit?.Art != null && hit.Duration > 0 && AlbumId(hit.Link) == id ? hit : null;
        }

        internal Album? Read(string region, string title, string artist, string collection) {
            lock (gate) {
                if (snapshot.data == null || snapshot.region != region || Environment.TickCount64 >= snapshot.until)
                    return null;
                return FromAlbum(snapshot.data, snapshot.id, title, artist, collection);
            }
        }

        internal async Task Warm(string region, Album match) {
            var id = AlbumId(match.Link);
            if (id == null || !Regex.IsMatch(region, @"\A[a-zA-Z]{2}\z") || match.Name.EndsWith(" - Single")) return;
            int ticket;
            lock (gate) {
                var now = Environment.TickCount64;
                if (now < nextRequest || (snapshot.region == region && snapshot.id == id && now < snapshot.until)) return;
                nextRequest = now + 15000;
                ticket = ++revision;
            }
            try {
                var url = $"https://itunes.apple.com/lookup?id={id}&entity=song&country={region}&limit=100";
                var data = JsonDocument.Parse(await http.GetStringAsync(url).ConfigureAwait(false));
                lock (gate) {
                    if (ticket != revision) { data.Dispose(); return; }
                    snapshot.data?.Dispose();
                    snapshot = (region, id, Environment.TickCount64 + 1800000, data);
                }
            } catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException) {
                // Speculative metadata only. A miss uses the normal exact track lookup.
            }
        }
    }

    // Null means no catalog evidence (e.g. a localized title). If the catalog
    // identifies the track but not the edition, never use a generic first hit.
    internal static readonly Album Ambiguous = new(null, null, 0, "");
    internal static Album? DesktopAlbum(JsonDocument json, string title, string artist, string collection) {
        var exact = SelectAlbum(json, title, artist, collection, includeArtist: true);
        if (exact != null) return exact;
        if (json.RootElement.ValueKind == JsonValueKind.Object &&
            json.RootElement.TryGetProperty("results", out var rows) && rows.ValueKind == JsonValueKind.Array &&
            rows.EnumerateArray().Any(row => row.ValueKind == JsonValueKind.Object &&
                Clean(Field(row, "trackName")).Equals(Clean(title), StringComparison.OrdinalIgnoreCase) &&
                Clean(Field(row, "artistName")).Equals(Clean(artist), StringComparison.OrdinalIgnoreCase)))
            return Ambiguous;
        return null;
    }

    // An album link needs the track's i parameter even when it is not first.
    // Discard tracking parameters without truncating the path or the song ID.
    private static string? SongLink(string link, JsonElement row) {
        if (!Origin(link) || !Uri.TryCreate(link, UriKind.Absolute, out var uri)) return null;
        var match = Regex.Match(uri.AbsolutePath,
            @"\A/(?:[a-zA-Z]{2}/)?(song|album)/(?:[^/]+/)?([1-9][0-9]*)/?\z");
        if (!match.Success) return null;
        string path = uri.GetLeftPart(UriPartial.Path);
        bool song = match.Groups[1].Value == "song";
        string track = match.Groups[2].Value;
        if (!song) {
            if (row.TryGetProperty("collectionId", out var albumId) && albumId.ToString() != match.Groups[2].Value)
                return null;
            if (uri.Query.Length <= 1) return null;
            var ids = uri.Query[1..].Split('&')
                .Where(p => p == "i" || p.StartsWith("i=", StringComparison.Ordinal)).ToArray();
            if (ids.Length != 1 || !Regex.IsMatch(ids[0], @"\Ai=[1-9][0-9]*\z")) return null;
            track = ids[0][2..];
        }
        // The final path component of an album URL identifies the album, not the song.
        if (row.TryGetProperty("trackId", out var id) && id.ToString() != track) return null;
        return song ? path : path + "?i=" + track;
    }

    private static string? ArtistLink(JsonElement row) {
        var link = Field(row, "artistViewUrl");
        if (!Origin(link) || !Uri.TryCreate(link, UriKind.Absolute, out var uri)) return null;
        var match = Regex.Match(uri.AbsolutePath, @"\A/(?:[a-zA-Z]{2}/)?artist/(?:[^/]+/)?([1-9][0-9]*)/?\z");
        return match.Success && row.TryGetProperty("artistId", out var id) && id.ToString() == match.Groups[1].Value
            ? uri.GetLeftPart(UriPartial.Path) : null;
    }

    internal static Album? SelectAlbum(JsonDocument json, string title, string artist, string collection, bool includeArtist = false) {
        if (json.RootElement.ValueKind != JsonValueKind.Object ||
            !json.RootElement.TryGetProperty("results", out var rows) || rows.ValueKind != JsonValueKind.Array) return null;
        Album? result = null;
        foreach (var row in rows.EnumerateArray()) {
            if (row.ValueKind != JsonValueKind.Object) continue;
            if (!Clean(Field(row, "trackName")).Equals(Clean(title), StringComparison.OrdinalIgnoreCase) ||
                !Clean(Field(row, "artistName")).Equals(Clean(artist), StringComparison.OrdinalIgnoreCase) ||
                (collection.Length > 0 && !Clean(Field(row,"collectionName")).Equals(Clean(collection), StringComparison.OrdinalIgnoreCase))) continue;
            string art = Field(row, "artworkUrl100");
            string link = Field(row, "trackViewUrl");
            double seconds = row.TryGetProperty("trackTimeMillis", out var time) && time.ValueKind == JsonValueKind.Number &&
                time.TryGetDouble(out var ms) && ms is > 0 and <= 86400000 ? ms/1000 : 0;
            var candidate = new Album(Artwork(art) ? art.Replace("100x100bb.jpg","600x600bb.jpg") : null,
                SongLink(link, row), seconds, Field(row, "collectionName"), includeArtist ? ArtistLink(row) : null);
            // Different editions may have identical titles and artists.
            if (result != null && result != candidate) return null;
            result = candidate;
        }
        return result;
    }

    internal static DateTime? SampleStart(DateTime now, DateTime? previous, double position, double length) {
        if (!(position is >= 0 and <= 86400) || (length > 0 && position >= length)) return null;
        var sample = now.AddSeconds(-position);
        if (previous == null || Math.Abs((sample - previous.Value).TotalSeconds) > 2 ||
            (length > 0 && (now - previous.Value).TotalSeconds >= length)) return sample;
        return previous;
    }

    // Chrome keeps the last seek position, not a continuously advancing clock.
    // Only a newer timestamp can correct a previously verified player, even after a UI gap.
    internal static DateTime? BackgroundSeek(DateTime now, DateTime? previous, DateTime watermark,
        DateTime updated, double position, double end, double length, double? rate) {
        if (watermark == default || updated <= watermark || updated > now ||
            (now - updated).TotalSeconds > 5 || rate is not (null or 1) ||
            !(length is > 0 and <= 86400) || !(end is > 0 and <= 86400) ||
            Math.Abs(end - length) > 1 || !(position >= 0 && position < end)) return null;
        var projected = position + (now - updated).TotalSeconds;
        if (projected >= Math.Min(length, end)) return null;
        var sample = SampleStart(now, previous, projected, length);
        return sample != previous ? sample : null;
    }

    private async Task CheckBackgroundSeek(GlobalSystemMediaTransportControlsSession session) {
        try {
            var timeline = session.GetTimelineProperties();
            if (timeline == null || timeline.StartTime != TimeSpan.Zero) return;
            var updated = timeline.LastUpdatedTime.UtcDateTime;
            var candidate = BackgroundSeek(DateTime.UtcNow, start, seekWatermark, updated,
                timeline.Position.TotalSeconds, timeline.EndTime.TotalSeconds, duration,
                session.GetPlaybackInfo()?.PlaybackRate);
            if (candidate == null) return;
            var current = await session.TryGetMediaPropertiesAsync();
            if (current?.Title != track.Title || current.Artist != track.Artist ||
                (current.AlbumTitle ?? "") != track.Album ||
                session.GetPlaybackInfo()?.PlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing ||
                session.GetTimelineProperties()?.LastUpdatedTime.UtcDateTime != updated) return;
            start = candidate;
            seekWatermark = updated;
        } catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException) {
            // A disappearing session must not clear an otherwise usable estimate.
        }
    }

    internal async Task<AppleMusicInfo?> ReadAsync(bool artwork, string region) {
        Status = "idle";
        var sessionsNow = await MediaSessions.SnapshotAsync();
        var playing = sessionsNow.Where(s => s.SourceAppUserModelId == "Chrome" &&
            s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing).ToArray();
        if (playing.Length != 1) {
            if (playing.Length > 1) Reset();
            BreakTimeline();
            return null;
        }
        var session = playing[0];
        var media = await session.TryGetMediaPropertiesAsync();
        if (media == null || string.IsNullOrWhiteSpace(media.Title) || string.IsNullOrWhiteSpace(media.Artist)) { BreakTimeline(); return null; }
        var player = Find(media.Title);
        if (player == null) {
            // The tab strip can be incomplete for a poll when opening a new tab.
            // Drop the old position. Only a later seek can re-establish the clock.
            var missing = DateTime.UtcNow;
            bool canRecover = seekWatermark != default && missing >= lastSeen &&
                missing - lastSeen < TimeSpan.FromMilliseconds(YouTubeMusic.TabTrust.GapMs);
            BreakTimeline();
            if (canRecover) seekWatermark = missing;
            return null;
        }
        var now = DateTime.UtcNow;
        region = storefront ?? region.ToLowerInvariant();
        var identity = (media.Title, media.Artist, media.AlbumTitle ?? "", region);
        bool continuous = ObservePlayback(now);
        if (track != identity || (!continuous && start.HasValue)) seekWatermark = default;
        if (track != identity) {
            // A new track on a continuously verified tab starts near the detection time.
            start = !player.Selected && continuous ? now : null;
            track = identity;
            album = null;
            duration = 0;
        }
        if (player.Selected) duration = player.Duration;
        if (artwork && album == null) {
            album = await catalog.Read(track, now, () => Lookup(track.Title, track.Artist, track.Album, region));
            var current = await session.TryGetMediaPropertiesAsync();
            if (current?.Title != track.Title || current.Artist != track.Artist || (current.AlbumTitle ?? "") != track.Album ||
                session.GetPlaybackInfo()?.PlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) {
                BreakTimeline();
                return null;
            }
        }
        var name = track.Album.Length == 0 && artwork ? album?.Name ?? "" : track.Album;
        var song = new AppleMusicInfo(track.Title, "", name, track.Artist) {
            IsPaused = false, CoverArtUrl = artwork ? album?.Art : null, SongUrl = artwork ? album?.Link : null
        };
        var length = duration > 0 ? duration : album?.Duration ?? 0;
        // An invalid foreground sample must not keep a previous seek or an ended track alive.
        if (player.Selected) {
            start = SampleStart(now, start, player.Position, length);
            seekWatermark = start.HasValue ? now : default;
        } else if (!player.Minimized && seekWatermark != default) {
            await CheckBackgroundSeek(session);
        }
        if (start.HasValue && length is > 0 and <= 86400 && start.Value.AddSeconds(length) > DateTime.UtcNow) {
            song.PlaybackStart = start;
            song.PlaybackEnd = start.Value.AddSeconds(length);
        }
        Status = (player.Selected ? "player" : player.Minimized ? "minimized" : "background") +
            (song.CoverArtUrl != null ? " / catalog" : " / icon") +
            (song.PlaybackEnd != null ? " / timeline" : "");
        return song;
    }
}
