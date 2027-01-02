using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace AMWin_RichPresence;

internal static class Entry {
    internal const string RestartArg = "--restart-after-exit";
    internal static EventWaitHandle? SettingsRequested { get; private set; }

    [STAThread]
    public static int Main(string[] args) {
        if (args.Length == 0 || args[0] == "--open-settings-window" || args[0] == RestartArg) {
            const string scope = "AMWin.MusicPresence";
            int result = DesktopInstance.Run(scope, Array.IndexOf(args, RestartArg) >= 0, signal => {
                SettingsRequested = signal;
                try { App.Main(); }
                finally { SettingsRequested = null; }
            });
            // The successor waits for this desktop mutex. Observe it only after release.
            Updates.FinishRestart(scope);
            return result;
        }
        // Diagnostics never initialise Discord. Only --art-probe with explicit opt-in can send artwork.
        try {
            if (args[0] == ChromeBridge.Origin) return ChromeBridge.Forward().GetAwaiter().GetResult();
            if (args[0] == "--install-bridge") { Updates.VerifyRunning().GetAwaiter().GetResult(); ChromeBridge.Install(); return 0; }
            if (args[0] == "--remove-bridge") { ChromeBridge.Unregister(); return 0; }
            if (args[0] == "--shutdown-test") {
                var test = new App(true);
                test.InitializeComponent();
                test.Dispatcher.BeginInvoke(new Action(async () => {
                    await Task.Run(async () => await test.Dispatcher.InvokeAsync(() => test.Shutdown(0)));
                }));
                return test.Run();
            }
            if (args[0] == "--wizard-wait-test") {
                var app = new App(true);
                app.InitializeComponent();
                app.Dispatcher.BeginInvoke(new Action(async () => {
                    int result = 13;
                    try {
                        var wizard = new ChromeWizard();
                        result = await wizard.TestWaiting() ? 0 : 19;
                        wizard.Close();
                    } catch (Exception) { result = 13; }
                    app.Shutdown(result);
                }));
                return app.Run();
            }
            if (args[0] == "--ui-test") {
                System.Globalization.CultureInfo.CurrentUICulture = new("zh-TW");
                if (Properties.Localisation.Taskbar_Exit_Title != "結束") return 15;
                var app = new App(true);
                app.InitializeComponent();
                var window = new SettingsWindow();
                if (!app.TestUpdateBinding(window)) return 20;
                foreach (var language in new[] { "en", "de", "es", "es-MX", "ja", "ko", "ru", "tr", "zh-TW" }) {
                    var culture = System.Globalization.CultureInfo.GetCultureInfo(language);
                    string? prompt = Properties.Localisation.ResourceManager.GetString("Message_AppUpdate", culture);
                    if (prompt == null || !string.Format(prompt, "v1.2.3").Contains("v1.2.3")) return 21;
                }
                var wizard = new ChromeWizard();
                wizard.Show();
                wizard.Close();
                return 0;
            }
            if (args[0] == "--cover-test") {
                using var icon = typeof(Entry).Assembly.GetManifestResourceStream("TestIcon")!;
                var host = new CoverHost();
                var data = CoverHost.Square(icon);
                if (host.Publish(data, () => false).GetAwaiter().GetResult() != null) return 16;
                var url = host.Publish(data, () => true).GetAwaiter().GetResult();
                return url != null && host.Publish(data, () => true).GetAwaiter().GetResult() == url ? 0 : 17;
            }
            if (args[0] == "--art-probe") {
                var song = Task.Run(() => YouTubeMusic.ReadAsync(() => Properties.Settings.Default.UploadCover &&
                    Properties.Settings.Default.EnableRPCoverImages && Properties.Settings.Default.YouTubeMusic &&
                    Properties.Settings.Default.EnableDiscordRP)).GetAwaiter().GetResult();
                if (song == null) return 10;
                return song.CoverArtUrl == null ? 18 : 0;
            }
            if (args[0] == "--tab-test") {
                // Read only. Observe up to four minutes of playback without sending artwork or Discord RPC.
                return Task.Run(async () => {
                    string? first = null;
                    for (int i = 0; i < 240; i++) {
                        var song = await YouTubeMusic.ReadAsync();
                        if (song != null && YouTubeMusic.Verified) {
                            first ??= song.SongName;
                            if (first != song.SongName) return 0;
                        }
                        await Task.Delay(1000);
                    }
                    return first == null ? 20 : 21;
                }).GetAwaiter().GetResult();
            }
            if (args[0] == "--mode-test") return Properties.Settings.Default.StrictYouTube ? 30 : 0;
            if (args[0] == "--apple-transition") {
                return Task.Run(async () => {
                    var reader = new AppleMusicBrowser();
                    var initial = await reader.ReadAsync(true, "tw");
                    if (initial == null || !reader.Status.StartsWith("player")) return 10;
                    for (int n = 0; n < 32; n++) {
                        await Task.Delay(1500);
                        var song = await reader.ReadAsync(true, "tw");
                        if (song == null || initial.SongName == song.SongName) continue;
                        if (!reader.Status.StartsWith("minimized")) return 11;
                        return (song.CoverArtUrl == null ? 1 : 0) + (song.PlaybackEnd == null ? 2 : 0);
                    }
                    return 12;
                }).GetAwaiter().GetResult();
            }
            if (args[0] == "--apple-probe") {
                var web = Task.Run(() => new AppleMusicBrowser().ReadAsync(true, "tw")).GetAwaiter().GetResult();
                if (web == null) return 10;
                return (web.CoverArtUrl == null ? 1 : 0) + (web.PlaybackEnd == null ? 2 : 0);
            }
            if (args[0] == "--probe") {
                var song = Task.Run(YouTubeMusic.ReadAsync).GetAwaiter().GetResult();
                if (song == null) return 10;
                return (song.SongUrl == null ? 1 : 0) + (song.PlaybackEnd == null ? 2 : 0);
            }
            if (args[0] == "--verify") {
                using var file = File.OpenRead(Environment.ProcessPath!);
                return Updates.Verify(args[1], file, File.ReadAllBytes(Environment.ProcessPath + ".sig")) ? 0 : 11;
            }
            if (args[0] == "--test") return Checks() ? 0 : 12;
        } catch { return 13; }
        return 14;
    }

    static bool CheckPwa() {
        const string good = "https://music.youtube.com/";
        var t = new YouTubeMusic.TabTrust();
        return !YouTubeMusic.AcceptPwa(t, "A", good, true, true, 1) &&
            YouTubeMusic.AcceptPwa(t, "A", good, true, false, 2) &&
            YouTubeMusic.AcceptPwa(t, "A", good, false, true, 3000) &&
            !YouTubeMusic.AcceptPwa(t, "B", good, false, true, 3100) &&
            YouTubeMusic.AcceptPwa(t, "A", good, true, false, 3200) &&
            !YouTubeMusic.AcceptPwa(t, "A", "https://music.youtube.com.example/", true, true, 3300) &&
            !YouTubeMusic.AcceptPwa(t, "A", good, false, true, 3400);
    }

    static bool CheckTrust() {
        var trust = new YouTubeMusic.TabTrust();
        return !trust.Match("A", false, 0) && trust.Match("A", true, 1) &&
            trust.Match("A", false, 4000) && trust.Match("A", false, 17500) &&
            !trust.Match("B", false, 18000) && !trust.Match("A", false, 19000) &&
            trust.Match("A", true, 20000) && !trust.Match("A", false, 35001) &&
            !trust.Match(null, false, 35002) &&
            YouTubeMusic.Origin("https://music.youtube.com/") &&
            !YouTubeMusic.Origin("http://music.youtube.com/") &&
            !YouTubeMusic.Origin("https://music.youtube.com.example/") &&
            !YouTubeMusic.Origin("https://music.youtube.com@fake.example/");
    }

    static bool CheckBalanced() {
        var playing = new YouTubeMusic.AudioTab("Song | YouTube Music - 音訊播放中", false, null);
        var silent = playing with { Caption = "Song | YouTube Music" };
        var other = playing with { Caption = "Song - YouTube - 音訊播放中" };
        var active = playing with { Selected = true, Url = "https://music.youtube.com/watch?v=0123456789A" };
        return YouTubeMusic.Unique(["Song"], [playing]) == (0, null) &&
            YouTubeMusic.Unique(["Track |  Title"], [playing with { Caption = "Track | Title | YouTube Music - 音訊播放中" }]) == (0, null) &&
            YouTubeMusic.Unique(["Track Title"], [playing with { Caption = "Track\u00a0 Title | YouTube Music - 音訊播放中" }]) == (0, null) &&
            YouTubeMusic.Unique(["TrackTitle"], [playing with { Caption = "Track Title | YouTube Music - 音訊播放中" }]) == null &&
            YouTubeMusic.Unique(["Song"], [playing with { Caption = playing.Caption + " - 高記憶體用量 - 811 MB" }]) == (0, null) &&
            YouTubeMusic.Unique(["Song"], [playing with { Caption = playing.Caption + " - High memory usage - 1.2 GB" }]) == (0, null) &&
            YouTubeMusic.Unique(["Song"], [playing with { Caption = playing.Caption + " - 高記憶體用量 - fake MB" }]) == null &&
            YouTubeMusic.Unique(["Song"], [silent with { Caption = silent.Caption + " - 高記憶體用量 - 811 MB" }]) == null &&
            YouTubeMusic.Unique(["Song"], [silent, other]) == null &&
            YouTubeMusic.Unique(["Song"], [playing with { Caption = "Other Song | YouTube Music - 音訊播放中" }]) == null &&
            YouTubeMusic.Unique(["Song"], [playing with { Caption = "Song | YouTube Music - 靜音" }]) == null &&
            YouTubeMusic.Unique(["Other", "Song"], [playing, other]) == (1, null) &&
            YouTubeMusic.Unique(["Song", "Song"], [playing]) == null &&
            YouTubeMusic.Unique(["Song"], [playing, active]) == null &&
            YouTubeMusic.Unique(["Song"], [active]) == (0, "0123456789A") &&
            YouTubeMusic.Unique(["Song"], [active with { Url = "https://music.youtube.com.evil/" }]) == null &&
            YouTubeMusic.Unique(["Song"], [playing with { Caption = "Song | YouTube Music - Google Chrome - 音訊播放中" }]) == null &&
            YouTubeMusic.Unique(["Song"], [playing with { Caption = "Song | YouTube Music - Audio playing" }]) == (0, null);
    }

    static async Task<bool> SnapshotTest() {
        int calls = 0;
        var result = await App.ReadChrome(() => ++calls == 1
            ? Task.FromException<int>(new System.Windows.Automation.ElementNotAvailableException())
            : Task.FromResult(2));
        if (calls != 2 || result != 2) return false;
        calls = 0;
        try {
            await App.ReadChrome(() => {
                calls++;
                return Task.FromException<int>(new System.Windows.Automation.ElementNotAvailableException());
            });
            return false;
        } catch (System.Windows.Automation.ElementNotAvailableException) { return calls == 2; }
    }

    static bool MidnightTest() {
        var root = Directory.CreateTempSubdirectory();
        try {
            var time = new DateTime(2026, 12, 31, 23, 59, 59);
            var log = new Logger(root.FullName, () => time);
            log.Log("heartbeat");
            log.Log("heartbeat");
            time = time.AddSeconds(1);
            log.Log("heartbeat");
            var old = File.ReadAllLines(Path.Combine(root.FullName, "2026-12-31.log"));
            var next = File.ReadAllLines(Path.Combine(root.FullName, "2027-01-01.log"));
            return old is ["[23:59:59] heartbeat", "[23:59:59] Previous message repeated 1 times"] &&
                next is ["[00:00:00] heartbeat"];
        } finally { root.Delete(true); }
    }

    static bool RollbackTest() {
        var root = Directory.CreateTempSubdirectory();
        try {
            string file = Path.Combine(root.FullName, "fixture");
            foreach (bool signed in new[] {false, true}) {
                File.WriteAllText(file, "old");
                if (signed) File.WriteAllBytes(file + ".sig", [1]);
                File.WriteAllText(file + ".next", "new");
                try {
                    Updates.ReplaceVerified(file, file + ".next", [2], () => throw new InvalidOperationException());
                    return false;
                } catch (InvalidOperationException) { }
                if (File.ReadAllText(file) != "old" || File.Exists(file + ".sig") != signed ||
                    signed && File.ReadAllBytes(file + ".sig") is not [1]) return false;
            }
            // Windows refuses to replace an open signature lacking delete sharing.
            File.WriteAllText(file + ".next", "new");
            using var locked = File.Open(file + ".sig", FileMode.Open, FileAccess.Read, FileShare.Read);
            bool launched = false;
            try {
                Updates.ReplaceVerified(file, file + ".next", [2], () => launched = true);
                return false;
            } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return !launched && !File.Exists(file + ".next") && File.ReadAllText(file) == "old" && File.ReadAllBytes(file + ".sig") is [1];
        } finally { root.Delete(true); }
    }

    // Discord may acknowledge a large image without returning a small image.
    // Exercise the actual library merge without opening an IPC connection.
    static bool AssetMergeTest() {
        var merge = typeof(DiscordRPC.Assets).GetMethod("Merge",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (merge == null) return false;
        foreach (var (large, small) in new (string?, string?)[] {
            ("album", null), (null, "platform"), (null, null), ("album", "platform")
        }) {
            var assets = new DiscordRPC.Assets { LargeImageKey = "old", SmallImageKey = "old" };
            merge.Invoke(assets, [new DiscordRPC.Assets { LargeImageKey = large, SmallImageKey = small }]);
            if ((assets.LargeImageKey ?? "") != (large ?? "") ||
                (assets.SmallImageKey ?? "") != (small ?? "")) return false;
        }
        return true;
    }

    static bool RegressionChecks() {
        var rp = new DiscordRPC.RichPresence { Details = "Track", State = "Artist",
            Assets = new DiscordRPC.Assets { LargeImageKey = "album", LargeImageText = "Album" } };
        var first = AppleMusicDiscordClient.AppleCard.From(rp);
        if (first != AppleMusicDiscordClient.AppleCard.From(rp)) return false;
        rp.Buttons = [new DiscordRPC.Button { Label = "Listen", Url = "https://music.apple.com/tw/song/123" }];
        var linked = AppleMusicDiscordClient.AppleCard.From(rp);
        if (linked == first) return false;
        rp.Buttons[0].Url = "https://music.apple.com/tw/song/124";
        if (linked == AppleMusicDiscordClient.AppleCard.From(rp)) return false;
        rp.Buttons[0].Url = linked.FirstUrl!;
        rp.Assets.LargeImageText = "New album";
        if (linked == AppleMusicDiscordClient.AppleCard.From(rp)) return false;
        var retry = new AppleMusicDiscordClient.LinkRefresh();
        var partial = new AppleMusicDiscordClient.SentTrack("Track", "Artist", "", null, null,
            1, 200, true, true, true, AppleMusicDiscordClient.RPStatusDisplayOptions.SongName);
        var full = partial with { Album = "Album", Artist = "Artist & Guest", Image = "cover", Link = "verified" };
        var corrected = full with { Album = "Final album", Start = 2 };
        if (retry.Record(null, full, 0) || retry.Due(8000) ||
            retry.Record(full, partial, 9000) || !retry.Record(partial, full, 10000) ||
            retry.Record(full, corrected, 11000) || retry.Due(15499) || !retry.Due(15500)) return false;
        retry.Record(corrected, corrected, 15500);
        if (retry.Due(22999) || !retry.Due(23000)) return false;
        retry.Record(corrected, corrected, 23000);
        if (retry.Due(40000)) return false;
        // A different verified video, an unverified track or a clear cancels pending work.
        foreach (var next in new[] { full with { Link = "other" }, partial }) {
            if (!retry.Record(partial, full, 0) || retry.Record(full, next, 1000) || retry.Due(9000)) return false;
        }
        retry.Reset(true, 0);
        if (retry.Due(5499) || !retry.Due(5500)) return false;
        retry.Advance(5500);
        if (retry.Due(12999) || !retry.Due(13000)) return false;
        retry.Advance(13000);
        if (retry.Due(40000)) return false;
        retry.Reset(true, 50000);
        retry.Reset(false, 51000);
        var sample = new string('a', 123) + "👩‍💻tail";
        return !retry.Due(60000) &&
            AppleMusicClientScraper.IsPaused("播放", null, 0.3) &&
            !AppleMusicClientScraper.IsPaused("暫停", null, 0.3) &&
            AppleMusicClientScraper.IsPaused(null, null, 0.3) &&
            AppleMusicClientScraper.IsPaused(null, 0.3, 0.3) &&
            !AppleMusicClientScraper.IsPaused(null, 0.3, 0.4) &&
            new AppleMusicInfo("Song", "", "Live", "A") != new AppleMusicInfo("Song", "", "Studio", "A") &&
            AppleMusicDiscordClient.TrimString("Q") == "Q" &&
            AppleMusicDiscordClient.TrimString(new string('a', 125) + "🎵z") == new string('a', 124) + "..." &&
            AppleMusicDiscordClient.TrimString(new string('a', 124) + "🎵zz") == new string('a', 124) + "..." &&
            AppleMusicDiscordClient.TrimString(sample) == new string('a', 123) + "..." &&
            new AppleMusicInfo("👩‍💻", "", "", "").SongName == "👩‍💻" &&
            AppleMusicClientScraper.DeduplicatedString("歌") == null &&
            AppleMusicClientScraper.DeduplicatedString("ABXAB") == null &&
            AppleMusicClientScraper.DeduplicatedString("星 星") == "星" &&
            AppleMusicClientScraper.ParseTimeString("1:99") == null &&
            AppleMusicClientScraper.ParseTimeString("-1:02:03") == 3723 &&
            AppleMusicClientScraper.ParseSongAlbumArtist("By Artist — Album", true).Item2 == "Album" &&
            AppleMusicClientScraper.ParseSongAlbumArtist("Artist — A — B", true).Item2 == "A — B";
    }

    static bool GapTest() {
        var gap = new App.TrackGap();
        if (gap.Hold(0, true, true)) return false;
        foreach (var source in new[] { App.BrowserSource.Apple, App.BrowserSource.YouTube }) {
            gap.Publish(source);
            if (!gap.Hold(100, true, true)) return false;
            long expiry = gap.Deadline;
            if (expiry != 100 + App.TrackGap.LimitMs || !gap.Hold(expiry - 1, true, true) ||
                gap.Hold(expiry, true, true) || gap.Hold(expiry + 500, true, true)) return false;
            gap.Publish(source);
            if (gap.Deadline != 0 || !gap.Hold(3000, true, true) || gap.Deadline == expiry ||
                gap.Hold(3010, source != App.BrowserSource.Apple, source != App.BrowserSource.YouTube)) return false;
            gap.Publish(App.BrowserSource.None);
            if (gap.Deadline != 0 || gap.Hold(3020, true, true)) return false;
        }
        return true;
    }

    static async Task<bool> CatalogTest() {
        object Row(string album, int id, object duration) => new {
            trackName = "Song", artistName = "Artist", collectionName = album, trackTimeMillis = duration,
            trackViewUrl = "https://music.apple.com/tw/album/song/500?uo=4&i=" + id,
            artworkUrl100 = "https://is1-ssl.mzstatic.com/image/thumb/" + id + "/100x100bb.jpg"
        };
        var live = Row("Live", 101, 182000);
        var studio = Row("Studio", 102, "");
        using var json = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(new {
            results = new[] { live, studio }
        }));
        AppleMusicBrowser.Album? Pick(string album) => AppleMusicBrowser.SelectAlbum(json, "Song", "Artist", album);
        if (Pick("") != null || Pick("Missing") != null ||
            Pick("Live") is not { Duration: 182, Link: "https://music.apple.com/tw/album/song/500?i=101" } ||
            Pick("Studio") is not { Duration: 0, Link: "https://music.apple.com/tw/album/song/500?i=102" }) return false;
        const long nowTicks = 60 * TimeSpan.TicksPerSecond;
        const long changed = nowTicks - TimeSpan.TicksPerSecond;
        if (AppleMusicClientScraper.TimelineDuration(272, 16, changed - 1, changed, nowTicks, 16d / 272) != null ||
            AppleMusicClientScraper.TimelineDuration(272, 16, changed, changed, nowTicks, 0) != null ||
            AppleMusicClientScraper.TimelineDuration(0, 0, changed, changed, nowTicks, 0) != null ||
            AppleMusicClientScraper.TimelineDuration(204, 0, changed, changed, nowTicks, 0) != 204 ||
            AppleMusicClientScraper.TimelineDuration(204, 3, nowTicks + 1, changed, nowTicks, 0) != null) return false;
        string? ArtistLink(string url) {
            var row = new { trackName = "Song", artistName = "Artist", collectionName = "Test", artistId = 19, artistViewUrl = url };
            using var fixture = System.Text.Json.JsonDocument.Parse(
                System.Text.Json.JsonSerializer.Serialize(new { results = new[] { row } }));
            return AppleMusicBrowser.DesktopAlbum(fixture, "Song", "Artist", "Test")?.ArtistLink;
        }
        if (ArtistLink("https://music.apple.com/tw/artist/band/19?uo=4") != "https://music.apple.com/tw/artist/band/19" ||
            ArtistLink("https://music.apple.com/tw/artist/band/20") != null ||
            ArtistLink("https://music.apple.com.example.com/tw/artist/band/19") != null) return false;
        using var editions = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(new {
            results = new[] { Row("Night Visions (Deluxe)", 1440860495, 177507),
                              Row("Night Visions", 1440830132, 177507),
                              Row("Night Visions (Super Deluxe)", 1641822171, 177507) }
        }));
        AppleMusicBrowser.Album? Edition(string name) => AppleMusicBrowser.DesktopAlbum(editions, "Song", "Artist", name);
        if (Edition("night visions") is not { Link: "https://music.apple.com/tw/album/song/500?i=1440830132",
            Art: "https://is1-ssl.mzstatic.com/image/thumb/1440830132/600x600bb.jpg" } ||
            Edition("Night Visions (Deluxe)")?.Link != "https://music.apple.com/tw/album/song/500?i=1440860495" ||
            Edition("Missing") != AppleMusicBrowser.Ambiguous || Edition("") != AppleMusicBrowser.Ambiguous ||
            AppleMusicBrowser.DesktopAlbum(editions, "Song", "Another", "Night Visions") != null) return false;
        var hint = new AppleMusicClientScraper.Hint(100, "tw", "Song", "Artist", "Night Visions",
            Task.FromResult(Edition("Night Visions")));
        if (!hint.Matches(300, "tw", "Song", "Artist", "Night Visions") ||
            hint.Matches(300, "us", "Song", "Artist", "Night Visions") ||
            hint.Matches(300, "tw", "Other", "Artist", "Night Visions") ||
            hint.Matches(300, "tw", "Song", "Guest", "Night Visions") ||
            hint.Matches(300, "tw", "Song", "Artist", "Night Visions (Deluxe)") ||
            hint.Matches(2601, "tw", "Song", "Artist", "Night Visions")) return false;
        var warm = AppleMusicBrowser.DesktopCatalog.FromAlbum;
        if (warm(editions, "500", "Song", "Artist", "Night Visions")?.Link != "https://music.apple.com/tw/album/song/500?i=1440830132" ||
            warm(editions, "501", "Song", "Artist", "Night Visions") != null ||
            warm(editions, "500", "Song", "Another", "Night Visions") != null ||
            warm(editions, "500", "Song", "Artist", "") != null ||
            warm(editions, "500", "Other", "Artist", "Night Visions") != null ||
            AppleMusicBrowser.DesktopCatalog.AlbumId("https://music.apple.com.example.org/tw/album/song/500?i=101") != null ||
            AppleMusicBrowser.DesktopCatalog.AlbumId("https://music.apple.com/tw/song/name/101") != null) return false;
        string? Link(string path) {
            var row = new { trackName = "Song", artistName = "Artist", trackId = 101, collectionId = 500,
                trackViewUrl = "https://music.apple.com" + path };
            using var data = System.Text.Json.JsonDocument.Parse(
                System.Text.Json.JsonSerializer.Serialize(new { results = new[] { row } }));
            return AppleMusicBrowser.SelectAlbum(data, "Song", "Artist", "")?.Link;
        }
        if (Link("/tw/song/name/101?uo=4") != "https://music.apple.com/tw/song/name/101" ||
            Link("/album/500?i=101") != "https://music.apple.com/album/500?i=101" ||
            Link("/tw/album/title/501?i=101") != null || Link("/album/501?i=101") != null ||
            Link("/tw/song/name/102") != null || Link("/tw/album/name/500?i=102") != null ||
            Link("/tw/song/name/") != null || Link("/tw/album/?i=101") != null ||
            Link("/album/500?i=101&i") != null || Link("/album/500?i&i=101") != null ||
            Link("/album/500??i=101") != null || Link("/album/500?i=101&%69=102") != null ||
            Link("/album/500?i=0") != null || Link("/album/500?i=101&i=102") != null) return false;
        var pending = new TaskCompletionSource<AppleMusicBrowser.Album?>();
        var catalog = new AppleMusicBrowser.CatalogRequest();
        var a = ("Song", "Artist", "Live", "tw");
        var b = ("Song", "Artist", "Studio", "tw");
        var now = DateTime.UtcNow;
        var first = catalog.Read(a, now, () => pending.Task);
        if (await Task.WhenAny(first, Task.Delay(2000)) != first || await first != null) return false;
        if (await catalog.Read(b, now, () => throw new Exception()) != null) return false;
        pending.SetResult(Pick("Live"));
        return await catalog.Read(b, now.AddSeconds(6), () => Task.FromResult(Pick("Studio"))) == Pick("Studio");
    }

    static bool BackgroundSeekTest() {
        var now = DateTime.UtcNow;
        var prior = now.AddSeconds(-40);
        DateTime? Seek(double pos, double age = 1, double end = 208, double length = 208,
            double? rate = 1, double watermarkAge = 10) =>
            AppleMusicBrowser.BackgroundSeek(now, prior, now.AddSeconds(-watermarkAge),
                now.AddSeconds(-age), pos, end, length, rate);
        if (Seek(104) != now.AddSeconds(-105) || Seek(5, 2) != now.AddSeconds(-7) ||
            Seek(104, 5, 209, rate: null) != now.AddSeconds(-109) ||
            Seek(0, 0) != now || Seek(42) != now.AddSeconds(-43)) return false;
        foreach (var pos in new[] { -1d, double.NaN, double.PositiveInfinity, 207, 208, 209, 37, 39, 41 })
            if (Seek(pos) != null) return false;
        foreach (var bad in new[] { -1d, 0, double.NaN, double.PositiveInfinity, 206, 210, 86401 })
            if (Seek(104, end: bad) != null || Seek(104, length: bad) != null) return false;
        return Seek(104, -1) == null && Seek(104, 5.01) == null &&
            Seek(104, watermarkAge: 1) == null && Seek(104, watermarkAge: 0) == null &&
            Seek(104, rate: 0) == null && Seek(104, rate: 1.5) == null &&
            AppleMusicBrowser.BackgroundSeek(now, null, prior, now, 104, 208, 208, 1) == now.AddSeconds(-104) &&
            AppleMusicBrowser.BackgroundSeek(now, null, now, now.AddSeconds(-1), 104, 208, 208, 1) == null &&
            AppleMusicBrowser.BackgroundSeek(now, null, default, now, 104, 208, 208, 1) == null &&
            AppleMusicBrowser.BackgroundSeek(now, prior, default, now, 104, 208, 208, 1) == null;
    }

    static bool TimelineTest() {
        if (!BackgroundSeekTest()) return false;
        var now = DateTime.UtcNow;
        var previous = now.AddSeconds(-199);
        foreach (var position in new[] { double.NaN, double.PositiveInfinity, -1, 90000, 200, 201 })
            if (AppleMusicBrowser.SampleStart(now, previous, position, 200) != null) return false;
        if (AppleMusicBrowser.SampleStart(now, previous, 198, 200) != previous ||
            AppleMusicBrowser.SampleStart(now, previous, 30, 200) != now.AddSeconds(-30) ||
            AppleMusicBrowser.SampleStart(now, now.AddSeconds(-200), 199, 200) != previous) return false;
        var web = new AppleMusicBrowser();
        if (web.ObservePlayback(now) || !web.ObservePlayback(now.AddSeconds(1))) return false;
        web.BreakTimeline();
        if (web.ObservePlayback(now.AddSeconds(2)) || web.ObservePlayback(now.AddSeconds(20)) ||
            web.ObservePlayback(now)) return false;
        var song = new AppleMusicInfo("test", "", "", "");
        var one = TimeSpan.FromSeconds(1);
        YouTubeMusic.ApplyTimeline(song, now, TimeSpan.Zero, TimeSpan.MaxValue, now);
        YouTubeMusic.ApplyTimeline(song, DateTime.MinValue, one, one + one, now);
        YouTubeMusic.ApplyTimeline(song, now, -one, one, now);
        YouTubeMusic.ApplyTimeline(song, now, one, one, now);
        YouTubeMusic.ApplyTimeline(song, now, TimeSpan.Zero, TimeSpan.Zero, now);
        YouTubeMusic.ApplyTimeline(song, now - one, TimeSpan.Zero, one, now);
        if (song.PlaybackStart != null || song.PlaybackEnd != null) return false;
        YouTubeMusic.ApplyTimeline(song, now, one, one + one, now);
        return song.PlaybackStart == now - one && song.PlaybackEnd == now + one;
    }

    static bool Checks() => TimelineTest() && CatalogTest().GetAwaiter().GetResult() && GapTest() && SnapshotTest().GetAwaiter().GetResult() && MidnightTest() && AssetMergeTest() && RollbackTest() && RegressionChecks() &&
        Properties.Settings.Default.Properties["RPDisplayChoice"].DefaultValue.ToString() == "2" &&
        CheckBalanced() &&
        YouTubeMusic.IsPlayerApp("Chrome._crx_cinhimbnkkghhklpknlkffjgod") &&
        !YouTubeMusic.IsPlayerApp("Chrome._crx_fake") &&
        !YouTubeMusic.IsPlayerApp("Chrome") &&
        ChromeBridge.Test() && typeof(ChromeBridge).Assembly.GetManifestResourceStream("Chrome.player.js") != null &&
        CheckTrust() && CheckPwa() &&
        YouTubeMusic.Matches("Toumeiya", "透明夜 - Toumeiya | YouTube Music - 音訊播放中") &&
        !YouTubeMusic.Matches("Toumeiya", "透明夜 - Toumeiya Live | YouTube Music - 音訊播放中") &&
        YouTubeMusic.WindowMatches("A&B", "AB | YouTube Music - Google Chrome") &&
        !YouTubeMusic.WindowMatches("A&B", "AB | YouTube - Google Chrome") &&
        !YouTubeMusic.Matches("A&B", "AB | YouTube Music") &&
        YouTubeMusic.Matches("Song", "Song | YouTube Music - Google Chrome") &&
        YouTubeMusic.Matches("Song", "Song | YouTube Music - 音訊播放中") &&
        !YouTubeMusic.Matches("Song", "Song - YouTube - Google Chrome") &&
        !YouTubeMusic.Matches("Song", "Other Song | YouTube Music") &&
        YouTubeMusic.VideoId("https://music.youtube.com/watch?v=0123456789A&list=test") == "0123456789A" &&
        YouTubeMusic.VideoId("https://music.youtube.com/watch?list=test&v=0123456789A#player") == "0123456789A" &&
        YouTubeMusic.VideoId("https://music.youtube.com/watch?v=0123456789A&v=0123456789B") == null &&
        YouTubeMusic.VideoId("https://music.youtube.com/watch?v=0123456789A&%76=0123456789B") == null &&
        YouTubeMusic.VideoId("https://music.youtube.com.example/watch?v=0123456789A") == null &&
        CoverHost.Direct("https://tmpfiles.org.evil/abcd1234/cover.png","") == null &&
        CoverHost.Direct("https://tmpfiles.org/abcd1234/cover.png","https://tmpfiles.org/dl/1234567890.12345678/other/cover.png") == null &&
        Properties.Settings.Default.Properties["EnableAppleWeb"] != null &&
        App.SelectApple(new("desktop", "", "", "") { IsPaused = false }, new("web", "", "", "") { IsPaused = false })?.SongName == "desktop" &&
        App.SelectApple(new("desktop", "", "", ""), new("web", "", "", "") { IsPaused = false })?.SongName == "web" &&
        AppleMusicBrowser.Origin("https://music.apple.com/tw/new") &&
        !AppleMusicBrowser.Origin("https://music.apple.com.evil.example/") &&
        !AppleMusicBrowser.Origin("https://music.apple.com@example.org/") &&
        AppleMusicBrowser.Artwork("https://is1-ssl.mzstatic.com/image/thumb/track/100x100bb.jpg") &&
        !AppleMusicBrowser.Artwork("https://is1-ssl.mzstatic.com.example.org/image/thumb/track/100x100bb.jpg") &&
        AppleMusicBrowser.AppleTab("\u200eApple Music - 網頁播放器") &&
        !AppleMusicBrowser.AppleTab("Other Apple Music") &&
        App.NormalizeLanguageCode("zh-TW") == "zh-TW" && App.UseChrome(true, false, false) && !App.UseChrome(true, true, false) &&
        App.UseChrome(true, true, true) && !App.UseChrome(false, false, true) &&
        Updates.Parse("v1.10.0") > Updates.Parse("v1.9.9") && Updates.Parse("v2.0.0/..") == null &&
        Properties.Settings.Default.Properties["YouTubeMusic"] != null &&
        Properties.Settings.Default.Properties["AutomaticInstall"] != null;
}
