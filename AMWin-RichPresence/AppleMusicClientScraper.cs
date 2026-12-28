using FlaUI.Core.AutomationElements;
using FlaUI.UIA3;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Timers;

namespace AMWin_RichPresence {

    internal class AppleMusicInfo: IEquatable<AppleMusicInfo> {
        // the following fields are only valid if HasSong is true.
        // DateTimes are in UTC.
        public string SongName;
        public string SongSubTitle;
        public string SongAlbum;
        public string SongArtist;
        public bool IsPaused = true;
        public DateTime? PlaybackStart;
        public DateTime? PlaybackEnd;
        public int? SongDuration = null;
        public List<string>? ArtistList = null;
        public string? CoverArtUrl = null;
        public string? SongUrl = null;
        public string? ArtistUrl = null;
        public int? CurrentTime = null;
        public List<LyricLine>? SyncedLyrics = null;
        public bool LyricsSearched = false;

        public AppleMusicInfo(string songName, string songSubTitle, string songAlbum, string songArtist) {
            this.SongName = Sanitize(songName);
            this.SongSubTitle = Sanitize(songSubTitle);
            this.SongAlbum = Sanitize(songAlbum);
            this.SongArtist = Sanitize(songArtist);
        }

        private static string Sanitize(string s) {
            if (string.IsNullOrEmpty(s)) return s;
            // Remove common invisible/formatting characters used by Apple Music
            return Regex.Replace(s, @"[\u200B\u200E\u200F\u202A-\u202E]", "").Trim();
        }

        public override string ToString() {
            var str = $"[AppleMusicInfo] {SongName} by {SongArtist} on {SongAlbum}";
            if (SongDuration != null) {
                str += $"\n| Duration:  {SongDuration} sec";
            }
            if (CoverArtUrl != null) {
                str += $"\n| Album art: {CoverArtUrl}";
            }
            return str;
        }
        public void Print() {
            Trace.WriteLine(ToString());
        }

        public bool Equals(AppleMusicInfo? other) {
            return other is not null && other!.SongName == SongName && other!.SongArtist == SongArtist && other.SongSubTitle == SongSubTitle && other.SongAlbum == SongAlbum;
        }
        public override bool Equals(object? obj) => Equals(obj as AppleMusicInfo);
        public static bool operator == (AppleMusicInfo? a1, AppleMusicInfo? a2) {
            if (a1 is null && a2 is null) {
                return true;
            } else if (a1 is null || a2 is null) {
                return false;
            } else {
                return a1.Equals(a2);
            }
        }
        public static bool operator != (AppleMusicInfo? a1, AppleMusicInfo? a2) {
            return !(a1 == a2);
        }

        public override int GetHashCode() {
            return HashCode.Combine(SongName, SongArtist, SongSubTitle, SongAlbum);
        }
    }

    internal class AppleMusicClientScraper {
        sealed class WebReqFailCounters {
            public int MaxFails = Constants.NumFailedSearchesBeforeAbandon;

            public int SongDuration = 0;
            public int AlbumArt = 0;
            public int ArtistList = 0;
            public int SongUrl = 0;
            public int ArtistUrl = 0;

            public WebReqFailCounters() { }
        };


        public delegate void RefreshHandler(AppleMusicInfo? newInfo);
        string? lastFmApiKey;
        Timer timer;
        RefreshHandler refreshHandler;
        AppleMusicInfo? currentSong;
        public bool composerAsArtist; // for classical music, treat composer (not performer) as artist
        Logger? logger;
        double? previousSongProgress;
        string appleMusicRegion;
        WebReqFailCounters webReqFails = new();
        LRCLibClient lrclibClient;

        public AppleMusicClientScraper(string? lastFmApiKey, int refreshPeriodInSec, bool composerAsArtist, string appleMusicRegion, RefreshHandler refreshHandler, Logger? logger = null) {
            this.refreshHandler = refreshHandler;
            this.logger = logger;
            this.lastFmApiKey = lastFmApiKey;
            this.composerAsArtist = composerAsArtist;
            this.appleMusicRegion = appleMusicRegion;
            this.lrclibClient = new LRCLibClient(logger);

            timer = new Timer(refreshPeriodInSec * 1000);
            timer.Elapsed += Refresh;
            Refresh(this, null);
            timer.Start();
        }

        ~AppleMusicClientScraper() {
            timer.Elapsed -= Refresh;
        }

        public void ChangeRegion(string region) {
            this.appleMusicRegion = region;
            Refresh(this, null);
        }

        public async void Refresh(object? source, ElapsedEventArgs? e) {
            try {
                await GetAppleMusicInfo();
            } catch (Exception ex) {
                logger?.Log($"Something went wrong while scraping: {ex}");
            }
            refreshHandler(currentSong);
        }

        public async Task GetAppleMusicInfo() {
            var amProcesses = Process.GetProcessesByName("AppleMusic");
            var processIds = amProcesses.Select(p => p.Id).ToList();
            foreach (var p in amProcesses) {
                p.Dispose();
            }
            if (processIds.Count == 0) {
                logger?.Log("Could not find an AppleMusic.exe process");
                currentSong = null;
                return;
            }

            // reads throw COMException 0x80040201 once Apple Music rebuilds its UI tree
            using var automation = new UIA3Automation();

            // find apple music windows
            var windows = new List<AutomationElement>();
            foreach (var processId in processIds) {
                windows.AddRange(Try(() => automation.GetDesktop().FindAllChildren(cf => cf.ByProcessId(processId))) ?? []);
            }

            // a display change (docking, undocking, sleep/wake) can drop the windows out of the UIA desktop tree 
            if (windows.Count == 0) {
                logger?.Log("No windows found on desktop, enumerating top-level windows instead");
                foreach (var hWnd in Win32.GetTopLevelWindows(processIds)) {
                    var window = Try(() => automation.FromHandle(hWnd));
                    if (window != null) {
                        windows.Add(window);
                    }
                }
            }

            // find an apple music window that we can extract information from
            AutomationElement? amSongPanel = null;
            var isMiniPlayer = false;
            foreach (var window in windows) {
                // TODO: can localisation change the window name of the Mini Player?
                if (Try(() => window.Name)?.Replace(" ", "") == "MiniPlayer") {
                    // preference the mini player because it always has timestamps visible
                    var miniPanel = Try(() => window.FindFirstDescendant(cf => cf.ByClassName("InputSiteWindowClass")));
                    if (miniPanel != null) {
                        (amSongPanel, isMiniPlayer) = (miniPanel, true);
                        break;
                    }
                } else {
                    amSongPanel ??= Try(() => window.FindFirstDescendant(cf => cf.ByAutomationId("TransportBar")));
                }
            }

            if (isMiniPlayer) {
                logger?.Log("Using Mini Player");
            }

            if (amSongPanel == null) {
                logger?.Log("Apple Music song panel is not initialised or missing");
                currentSong = null;
                return;
            }

            // ================================================
            //  Get song fields
            // ------------------------------------------------

            var songFieldsPanel = isMiniPlayer ? amSongPanel : amSongPanel.FindFirstChild("LCD");
            var songFields = songFieldsPanel?.FindAllChildren(cf => cf.ByAutomationId("myScrollViewer")) ?? [];

            // ================================================
            //  Check if there is a song playing
            // ------------------------------------------------

            // an active mini player must have a song 
            if (songFields.Length < 2 || (!isMiniPlayer && songFields.Length != 2)) {
                currentSong = null;
                return;
            }

            // ================================================
            //  Get song, artist and album names
            // ------------------------------------------------

            var songNameElement = songFields[0];
            var songAlbumArtistElement = songFields[1];


            // the upper rectangle is the song name; the bottom rectangle is the author/album
            // lower .Bottom = higher up on the screen (?)
            if (songNameElement.BoundingRectangle.Bottom > songAlbumArtistElement.BoundingRectangle.Bottom) {
                songNameElement = songFields[1];
                songAlbumArtistElement = songFields[0];
            }

            var songName = songNameElement.Name;
            var songAlbumArtist = songAlbumArtistElement.Name;

            // the mini player duplicates the album/artist string by a power of two (when hovered over) to mimic an infinite scroll effect
            if (isMiniPlayer) {
                songName = DeduplicatedString(songName) ?? songName;
                songAlbumArtist = DeduplicatedString(songAlbumArtist) ?? songAlbumArtist;
            }

            string songArtist = "";
            string songAlbum = "";
            string? songPerformer = null;

            // parse song string into album and artist
            try {
                var songInfo = ParseSongAlbumArtist(songAlbumArtist, composerAsArtist);
                songArtist = songInfo.Item1;
                songAlbum = songInfo.Item2;
                songPerformer = songInfo.Item3;
            } catch (Exception ex) {
                logger?.Log($"Could not parse '{songAlbumArtist}' into artist and album: {ex}");
            }

            // ================================================
            //  Initialise basic song data and web scraper
            // ------------------------------------------------

            var newSong = new AppleMusicInfo(songName, songAlbumArtist, songAlbum, songArtist);

            // only clear out the current song if song is new
            if (currentSong != newSong) {
                // keep the same album art if it's another song in the same album
                if (!string.IsNullOrWhiteSpace(newSong.SongAlbum) && !string.IsNullOrWhiteSpace(newSong.SongArtist) &&
                    newSong.SongAlbum == currentSong?.SongAlbum && newSong.SongArtist == currentSong?.SongArtist) {
                    newSong.CoverArtUrl = currentSong.CoverArtUrl;
                }
                currentSong = newSong;
                webReqFails = new();
                previousSongProgress = null;
            }

            // when searching for song info, use the performer as the artist instead of composer
            var webScraper = new AppleMusicWebScraper(songName, songAlbum, songPerformer ?? songArtist, appleMusicRegion, logger, lastFmApiKey);

            // ================================================
            //  Get song playback status
            // ------------------------------------------------

            // check if the song is paused or not
            var playPauseButton = amSongPanel.FindFirstChild("TransportControl_PlayPauseStop");
            var songProgressSlider = (isMiniPlayer ? amSongPanel.FindFirstChild("Scrubber") : amSongPanel.FindFirstChild("LCD")?.FindFirstChild("LCDScrubber"))?.Patterns.RangeValue.Pattern;
            double maximum = songProgressSlider == null ? 0 : songProgressSlider.Maximum.Value;
            var fraction = maximum > 0 ? songProgressSlider!.Value.Value / maximum : double.NaN;
            double? progress = double.IsFinite(fraction) ? Math.Clamp(fraction, 0, 1) : null;
            currentSong.IsPaused = IsPaused(playPauseButton?.Name, previousSongProgress, progress);
            previousSongProgress = progress;

            // ================================================
            //  Get song timestamps
            // ------------------------------------------------

            int? currentTime = null;
            int? remainingDuration = null;
                
            var currentTimeElement = songFieldsPanel?.FindFirstChild(cf => cf.ByAutomationId("CurrentTime"));
            var remainingDurationElement = songFieldsPanel?.FindFirstChild(cf => cf.ByAutomationId("Duration"));

            // use the Apple Music timestamps, if visible
            if (currentTimeElement != null && remainingDurationElement != null) {
                currentTime = ParseTimeString(currentTimeElement!.Name);
                remainingDuration = ParseTimeString(remainingDurationElement!.Name);

                currentSong.PlaybackStart = DateTime.UtcNow - new TimeSpan(0, 0, currentTime ?? 0);
                currentSong.PlaybackEnd = DateTime.UtcNow + new TimeSpan(0, 0, remainingDuration ?? 0);
            }

            // potentially slow HTTP request
            // wait up to 2s for the req to finish
            var work = DoWebScrapes(webScraper, progress, currentSong, webReqFails);
            if (await Task.WhenAny(work, Task.Delay(2000)) == work) await work;
            else _ = ObserveLateRequest(work);
        }


        internal static bool IsPaused(string? action, double? previous, double? current) =>
            action?.Trim() switch {
                "Play" or "播放" or "繼續播放" or "继续播放" => true,
                "Pause" or "暫停" or "暂停" => false,
                // A first sample alone cannot establish that a paused player is active.
                _ => previous == null || current == null || previous == current
            };

        private async Task ObserveLateRequest(Task work) {
            try { await work; }
            catch (Exception ex) { logger?.Log("Apple metadata lookup failed: " + ex.GetType().Name); }
        }

        // A request can finish after the two-second UI budget. Keep all writes
        // scoped to the track and retry counters that started this lookup.
        private async Task DoWebScrapes(AppleMusicWebScraper webScraper, double? progress,
            AppleMusicInfo song, WebReqFailCounters failures) {

            // web query for song duration if we don't have it
            if (song.SongDuration == null && failures.SongDuration < failures.MaxFails) {
                var result = await webScraper.GetSongDuration();
                if (!ReferenceEquals(song, currentSong)) return;
                if (result == null) {
                    failures.SongDuration++;
                    if (failures.SongDuration == failures.MaxFails) {
                        logger?.Log("Reached max fails for GetSongDuration.");
                    }
                } else {
                    failures.SongDuration = 0;
                }
                song.SongDuration = ParseTimeString(result);
            }

            if (song.SongDuration != null && progress is double songProgressPercent) {
                int currentTime = (int)(songProgressPercent * song.SongDuration);
                int remainingDuration = (int)((1 - songProgressPercent) * song.SongDuration);

                song.CurrentTime = currentTime;
                song.PlaybackStart = DateTime.UtcNow - new TimeSpan(0, 0, (int)currentTime);
                song.PlaybackEnd = DateTime.UtcNow + new TimeSpan(0, 0, (int)remainingDuration);
            }

            // ================================================
            //  Get song cover art  
            // ------------------------------------------------

            if (song.CoverArtUrl == null && failures.AlbumArt<failures.MaxFails) {
                var result = await webScraper.GetAlbumArtUrl();
                if (!ReferenceEquals(song, currentSong)) return;
                if (result == null) {
                    failures.AlbumArt++;
                    if (failures.AlbumArt == failures.MaxFails) {
                        logger?.Log("Reached max fails for GetAlbumArt.");
                    }
                } else {
                    failures.AlbumArt = 0;
                }
                song.CoverArtUrl = result;
            }

            // ================================================
            //  Get song artists, as a list
            // ------------------------------------------------

            if (song.ArtistList == null && failures.ArtistList < failures.MaxFails) {
                var result = await webScraper.GetArtistList();
                if (!ReferenceEquals(song, currentSong)) return;
                if (result.Count == 0) {
                    failures.ArtistList++;
                    if (failures.ArtistList == failures.MaxFails) {
                        logger?.Log("Reached max fails for GetArtistList.");
                    }
                } else {
                    failures.ArtistList = 0;
                }
                song.ArtistList = result;
                if (song.ArtistList.Count == 0) {
                    song.ArtistList = null;
                }

            }

            // ================================================
            // Get music url
            // ------------------------------------------------

            if (song.SongUrl == null && failures.SongUrl < failures.MaxFails) {
                var result = await webScraper.GetSongUrl();
                if (!ReferenceEquals(song, currentSong)) return;
                if (result == null) {
                    failures.SongUrl++;
                    if (failures.SongUrl == failures.MaxFails) {
                        logger?.Log("Reached max fails for GetSongUrl.");
                    }
                } else {
                    failures.SongUrl = 0;
                }
                song.SongUrl = result;
            }

            // ================================================
            // Get artist url
            // ------------------------------------------------

            if (song.ArtistUrl == null && failures.ArtistUrl < failures.MaxFails) {
                var result = await webScraper.GetArtistUrl();
                if (!ReferenceEquals(song, currentSong)) return;
                if (result == null) {
                    failures.ArtistUrl++;
                    if (failures.ArtistUrl == failures.MaxFails) {
                        logger?.Log("Reached max fails for GetArtistUrl.");
                    }
                } else {
                    failures.ArtistUrl = 0;
                }
                song.ArtistUrl = result;
            }

            // ================================================
            // Get lyrics
            // ------------------------------------------------

            if (!song.LyricsSearched && AMWin_RichPresence.Properties.Settings.Default.EnableSyncLyrics) {
                song.LyricsSearched = true;
                var result = await lrclibClient.GetSyncedLyrics(song.SongName, song.SongArtist, song.SongDuration);
                if (!ReferenceEquals(song, currentSong)) return;
                if (result != null) {
                    song.SyncedLyrics = result.Lyrics;
                }
            }
        }

        // one stale window shouldn't abort the whole scrape
        private T? Try<T>(Func<T?> f) where T : class {
            try {
                return f();
            } catch (Exception ex) {
                logger?.Log($"Could not read Apple Music UI: {ex.Message}");
                return null;
            }
        }

        // e.g. parse "-1:30" to 90 seconds
        internal static int? ParseTimeString(string? time) {
            if (time == null || !Regex.IsMatch(time, @"\A-?[0-9]{1,3}:(?:[0-5][0-9]:)?[0-5][0-9]\z"))
                return null;
            int total = 0;
            foreach (string part in time.TrimStart('-').Split(':')) total = total * 60 + int.Parse(part);
            return total;
        }

        internal static Tuple<string, string, string?> ParseSongAlbumArtist(string label, bool composerAsArtist) {
            var parts = label.Split(" — ", 3, StringSplitOptions.None);
            if (parts.Length == 3 && parts[0].StartsWith("By ", StringComparison.Ordinal) && parts[0].Length > 3)
                return new(composerAsArtist ? parts[0][3..] : parts[1], parts[2], parts[1]);
            int split = label.IndexOf(" — ", StringComparison.Ordinal);
            return split < 0 ? new(label, label, null) : new(label[..split], label[(split + 3)..], null);
        }

        internal static string? DeduplicatedString(string s) {
            int mid = s.Length / 2;
            if (mid == 0 || s.Length % 2 == 0 || !char.IsWhiteSpace(s[mid]) ||
                !s.AsSpan(0, mid).SequenceEqual(s.AsSpan(mid + 1))) return null;
            var half = s[..mid];
            return DeduplicatedString(half) ?? half;
        }
    }

    internal static class Win32 {
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        // includes windows that got cloaked or parked off-screen by a display change
        public static List<IntPtr> GetTopLevelWindows(ICollection<int> processIds) {
            var hWnds = new List<IntPtr>();
            EnumWindows((hWnd, _) => {
                GetWindowThreadProcessId(hWnd, out var processId);
                // cloaked windows still report as visible, so this only drops helper windows
                if (processIds.Contains((int)processId) && IsWindowVisible(hWnd)) {
                    hWnds.Add(hWnd);
                }
                return true;
            }, IntPtr.Zero);
            return hWnds;
        }
    }
}
