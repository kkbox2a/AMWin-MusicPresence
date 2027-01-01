﻿using Hardcodet.Wpf.TaskbarNotification;
using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Prefs = AMWin_RichPresence.Properties.Settings;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Localisation = AMWin_RichPresence.Properties.Localisation;
using MessageBox = Wpf.Ui.Controls.MessageBox;
using MessageBoxResult = Wpf.Ui.Controls.MessageBoxResult;

namespace AMWin_RichPresence {
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application {
        private static readonly CultureInfo InitialUICulture = CultureInfo.CurrentUICulture;
        private const string OpenSettingsWindowArg = "--open-settings-window";

        private RegisteredWaitHandle? settingsWait;
        private TaskbarIcon? taskbarIcon;
        private AppleMusicClientScraper amScraper;
        private AppleMusicDiscordClient discordClient;
        private AppleMusicLastFmScrobbler lastFmScrobblerClient;
        private AppleMusicListenBrainzScrobbler listenBrainzScrobblerClient;
        private Logger? logger;

        internal static string NormalizeLanguageCode(string? languageCode) {
            return languageCode?.Trim().ToLowerInvariant() switch {
                "en" => "en",
                "de" => "de",
                "tr" => "tr",
                "ko" => "ko",
                "ja" => "ja",
                "ru" => "ru",
                "es" => "es",
                "es-mx" => "es-MX",
                "zh-hant" or "zh-hk" or "zh-mo" or "zh-tw" => "zh-TW",
                _ => ""
            };
        }

        internal static void ApplyLanguagePreference() {
            var languageCode = NormalizeLanguageCode(AMWin_RichPresence.Properties.Settings.Default.Language);
            var culture = languageCode == ""
                ? (NormalizeLanguageCode(InitialUICulture.Name) == "zh-TW" ? CultureInfo.GetCultureInfo("zh-TW") : InitialUICulture)
                : CultureInfo.GetCultureInfo(languageCode);

            Thread.CurrentThread.CurrentUICulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
            Localisation.Culture = culture;
        }

        internal static void RestartApplication(bool openSettingsWindow = false) {
            var exePath = Constants.ExePath;
            if (!string.IsNullOrWhiteSpace(exePath)) {
                Process.Start(new ProcessStartInfo {
                    FileName = exePath,
                    Arguments = Entry.RestartArg + (openSettingsWindow ? " " + OpenSettingsWindowArg : ""),
                    UseShellExecute = true
                });
            }
            Application.Current.Shutdown();
        }

        public LastFmCredentials lastFmCredentials {
            get {
                var creds = new LastFmCredentials();
                creds.apiKey = AMWin_RichPresence.Properties.Settings.Default.LastfmAPIKey;
                creds.apiSecret = AMWin_RichPresence.Properties.Settings.Default.LastfmSecret;
                creds.username = AMWin_RichPresence.Properties.Settings.Default.LastfmUsername;
                creds.password = SettingsWindow.GetLastFMPassword();
                return creds;
            }
        }

        public ListenBrainzCredentials listenBrainzCredentials {
            get {
                var creds = new ListenBrainzCredentials();
                creds.userToken = AMWin_RichPresence.Properties.Settings.Default.ListenBrainzUserToken;
                return creds;
            }
        }

        public App() : this(false) { }

        internal bool Diagnostic { get; }
        internal App(bool diagnostic) {
            Diagnostic = diagnostic;
            if (diagnostic) {
                amScraper = null!;
                discordClient = new(Constants.DiscordClientID, false);
                youtube = new(Constants.YouTubeId, false);
                lastFmScrobblerClient = null!;
                listenBrainzScrobblerClient = null!;
                return;
            }
            ApplyLanguagePreference();

            // make logger
            try {
                logger = new Logger();
                logger.Log("Application started");
                logger.Log($"{Environment.OSVersion}");
                logger.Log($"Using UI language: {CultureInfo.CurrentUICulture.Name}");
            } catch {
                logger = null;
            }

            // OTA replaces only the EXE. A legacy .dll.config may still default
            // to Artist even when the compiled default is SongName.
            var settings = Prefs.Default;
            if (!settings.SongStatusMigrated) {
                settings.RPDisplayChoice = (int)AppleMusicDiscordClient.RPStatusDisplayOptions.SongName;
                settings.SongStatusMigrated = true;
                try {
                    settings.Save();
                    logger?.Log("Song status migration saved");
                } catch (Exception ex) {
                    logger?.Log("Song status migration save failed: " + ex.GetType().Name);
                }
            }

            // try to auto detect region
            if (AMWin_RichPresence.Properties.Settings.Default.AppleMusicRegion == "") {
                var region = RegionInfo.CurrentRegion.Name.ToLower();
                if (Constants.ValidAppleMusicRegions.Contains(region)) {
                    AMWin_RichPresence.Properties.Settings.Default.AppleMusicRegion = region;
                } else {
                    AMWin_RichPresence.Properties.Settings.Default.AppleMusicRegion = Constants.DefaultAppleMusicRegion;
                }
                AMWin_RichPresence.Properties.Settings.Default.Save();
            }
            logger?.Log($"Using region {AMWin_RichPresence.Properties.Settings.Default.AppleMusicRegion}");

            // start Discord RPC
            var statusDisplayOptions = (AppleMusicDiscordClient.RPStatusDisplayOptions)AMWin_RichPresence.Properties.Settings.Default.RPDisplayChoice;
            var classicalComposerAsArtist = AMWin_RichPresence.Properties.Settings.Default.ClassicalComposerAsArtist;
            var preferredDiscordClient = (DiscordClientType)AMWin_RichPresence.Properties.Settings.Default.DiscordClientPreference;
            discordClient = new(Constants.DiscordClientID, enabled: false, statusDisplayOptions: statusDisplayOptions, logger: logger, preferredClient: preferredDiscordClient);

            youtube = new(Constants.YouTubeId, false, statusDisplayOptions, logger: logger, preferredClient: preferredDiscordClient);
            try { ChromeBridge.Start(); } catch (Exception e) { logger?.Log("Chrome bridge: " + e.GetType().Name); }
            _ = Task.Run(WatchMusic);
            _ = Task.Run(WatchAppleWeb);

            // start Last.FM scrobbler
            var amRegion = AMWin_RichPresence.Properties.Settings.Default.AppleMusicRegion;
            lastFmScrobblerClient = new AppleMusicLastFmScrobbler(region: amRegion, logger: logger);
            _ = lastFmScrobblerClient.init(lastFmCredentials);

            var lastFMApiKey = AMWin_RichPresence.Properties.Settings.Default.LastfmAPIKey;
            if (lastFMApiKey == null || lastFMApiKey == "") {
                logger?.Log("No Last.FM API key found");
            }

            // start ListenBrainz scrobbler
            listenBrainzScrobblerClient = new AppleMusicListenBrainzScrobbler(region: amRegion, logger: logger);
            _ = listenBrainzScrobblerClient.init(listenBrainzCredentials);

            // start Apple Music scraper
            amScraper = new(lastFMApiKey, Constants.RefreshPeriod, classicalComposerAsArtist, AMWin_RichPresence.Properties.Settings.Default.AppleMusicRegion, (newInfo) => {

                lock (gate) {
                    apple = newInfo;
                    RefreshPresence();
                }
                if (newInfo != null && (Prefs.Default.ShowRPWhenMusicPaused || !newInfo.IsPaused)) {
                    // Last.FM scrobble update
                    if (AMWin_RichPresence.Properties.Settings.Default.LastfmEnable) {
                        lastFmScrobblerClient.Scrobbleit(newInfo);
                    }

                    // ListenBrainz scrobble update
                    if (AMWin_RichPresence.Properties.Settings.Default.ListenBrainzEnable) {
                        listenBrainzScrobblerClient.Scrobbleit(newInfo);
                    }
                }
            }, logger);
        }

        protected override void OnStartup(StartupEventArgs e) {
            base.OnStartup(e);
            if (Diagnostic) return;
            // Start after WPF has installed its dispatcher synchronization context.
            Prefs.Default.PropertyChanged += UpdatePreferenceChanged;
            schedule.SetEnabled(Prefs.Default.CheckForUpdatesOnStartup, ScheduledCheck);
            _ = Task.Run(() => {
                try { Updates.RefreshChecksum(Environment.ProcessPath!); }
                catch (Exception ex) { logger?.Log($"Checksum refresh failed: {ex.GetType().Name}"); }
            });
            taskbarIcon = (TaskbarIcon)FindResource("TaskbarIcon");
            if (!ChromeBridge.Enabled && Prefs.Default.YouTubeMusic && !Prefs.Default.ChromeIntroSeen) {
                Current.Dispatcher.BeginInvoke(new Action(() => {
                    ChromeWizard.Open(null);
                    Prefs.Default.ChromeIntroSeen = true;
                    try { Prefs.Default.Save(); } catch (Exception ex) { logger?.Log(ex.GetType().Name); }
                }));
            }
            if (Entry.SettingsRequested is { } signal) {
                settingsWait = ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => {
                    if (!Dispatcher.HasShutdownStarted)
                        Dispatcher.BeginInvoke(new Action(Taskbar.ShowWindow));
                }, null, Timeout.Infinite, false);
            }
            if (e.Args.Contains(OpenSettingsWindowArg, StringComparer.OrdinalIgnoreCase))
                Dispatcher.BeginInvoke(new Action(Taskbar.ShowWindow));
        }

        private void Application_Exit(object sender, ExitEventArgs e) {
            if (Diagnostic) return;
            Prefs.Default.PropertyChanged -= UpdatePreferenceChanged;
            schedule.SetEnabled(false, ScheduledCheck);
            settingsWait?.Unregister(null);
            taskbarIcon?.Dispose();
            lock (gate) { closed = true; discordClient.Disable(); youtube.Disable(); }
            logger?.Log("Application finished");
        }

        internal void UpdateRPStatusDisplay(AppleMusicDiscordClient.RPStatusDisplayOptions newVal) {
            lock (gate) youtube.statusDisplayOptions = discordClient.statusDisplayOptions = newVal;
        }

        internal void UpdateDiscordClientPreference(DiscordClientType newClient) {
            lock (gate) { discordClient.SetPreferredClient(newClient); youtube.SetPreferredClient(newClient); }
        }

        internal async Task<bool> UpdateLastfmCreds() {
            return await lastFmScrobblerClient.UpdateCredsAsync(lastFmCredentials);
        }

        internal async Task<bool> UpdateListenBrainzCreds() {
            return await listenBrainzScrobblerClient.UpdateCredsAsync(listenBrainzCredentials);
        }

        internal void UpdateRegion() {
            var region = AMWin_RichPresence.Properties.Settings.Default.AppleMusicRegion;
            logger?.Log($"Changed region to {region}");
            amScraper.ChangeRegion(region);
        }

        internal void UpdateScraperPreferences(bool composerAsArtist) {
            amScraper.composerAsArtist = composerAsArtist;
        }

        private readonly object gate = new();
        private readonly AppleMusicDiscordClient youtube;
        private AppleMusicInfo? apple, chrome, webApple;
        private volatile bool closed;

        private bool AllowCover() {
            lock (gate) {
                var cfg = Prefs.Default;
                return !ChromeBridge.Enabled && !closed && cfg.EnableDiscordRP && cfg.YouTubeMusic && cfg.EnableRPCoverImages &&
                    cfg.UploadCover && UseChrome(true, ActiveApple?.IsPaused == false, cfg.PreferYouTube);
            }
        }

        internal static AppleMusicInfo? SelectApple(AppleMusicInfo? desktop, AppleMusicInfo? browser) =>
            desktop?.IsPaused == false ? desktop : browser ?? desktop;

        private AppleMusicInfo? ActiveApple => SelectApple(apple, Prefs.Default.EnableAppleWeb ? webApple : null);

        // Chrome may recreate a tab's accessibility elements while minimizing or
        // switching tracks. Re-read the complete snapshot once, including origin
        // and ambiguity checks. Never reuse a partial result or the previous song.
        internal static async Task<T> ReadChrome<T>(Func<Task<T>> read) {
            try { return await read(); }
            catch (System.Windows.Automation.ElementNotAvailableException) {
                await Task.Delay(120);
                return await read();
            }
        }

        // Only defer clearing an already published browser activity. No cached
        // song is ever passed back into arbitration or sent during this interval.
        internal enum BrowserSource { None, Apple, YouTube }
        internal sealed class TrackGap {
            internal const int LimitMs = 2200;
            internal BrowserSource Published { get; private set; }
            internal long Deadline { get; private set; }
            internal void Publish(BrowserSource source) {
                Published = source;
                Deadline = 0;
            }
            internal bool Hold(long now, bool appleEnabled, bool youtubeEnabled) {
                bool enabled = Published switch {
                    BrowserSource.Apple => appleEnabled,
                    BrowserSource.YouTube => youtubeEnabled,
                    _ => false
                };
                if (!enabled) return false;
                if (Deadline == 0) Deadline = now + LimitMs;
                return now < Deadline;
            }
        }
        private readonly TrackGap gap = new();

        private int PollDelay(BrowserSource source, int normal) {
            lock (gate) return gap.Published == source && gap.Deadline != 0 ? 180 : normal;
        }

        // A slow catalog request must not extend the deadline. Re-evaluate
        // under the same lock so a late timeout cannot clear a newer track.
        private async Task ExpireGap(long deadline) {
            while (true) {
                long remaining = deadline - Environment.TickCount64;
                if (remaining <= 0) break;
                await Task.Delay((int)remaining).ConfigureAwait(false);
            }
            lock (gate) {
                if (!closed && gap.Deadline == deadline) RefreshPresence();
            }
        }

        private async Task WatchAppleWeb() {
            var browser = new AppleMusicBrowser();
            string? previous = null;
            while (!closed) {
                var cfg = Prefs.Default;
                AppleMusicInfo? next = null;
                try {
                    if (cfg.EnableDiscordRP && cfg.EnableAppleWeb)
                        next = await ReadChrome(() => browser.ReadAsync(cfg.EnableRPCoverImages, cfg.AppleMusicRegion));
                    else browser.Reset();
                } catch (Exception ex) {
                    browser.Reset();
                    logger?.Log("Apple Music web unavailable: " + ex.GetType().Name);
                }
                if (previous != browser.Status) {
                    previous = browser.Status;
                    logger?.Log("Apple Music web: " + previous);
                }
                lock (gate) {
                    var changed = webApple != null || next != null;
                    webApple = next;
                    if (changed) RefreshPresence();
                }
                await Task.Delay(PollDelay(BrowserSource.Apple, next == null ? 2500 : 1500));
            }
        }

        private long keepYoutubeUntil;
        private async Task WatchMusic() {
            string? lastCover = null;
            while (!closed) {
                AppleMusicInfo? next = null;
                try {
                    if (Prefs.Default.YouTubeMusic && Prefs.Default.EnableDiscordRP)
                        next = await ReadChrome(() => YouTubeMusic.ReadAsync(AllowCover));
                    else YouTubeMusic.ForgetTab();
                } catch (Exception e) { logger?.Log($"Chrome playback unavailable: {e.GetType().Name}"); }
                var status = YouTubeMusic.Source + " / " + YouTubeMusic.CoverStatus;
                if (lastCover != status) {
                    lastCover = status;
                    logger?.Log("YouTube Music artwork: " + lastCover);
                }
                lock (gate) {
                    if (next != null) keepYoutubeUntil = Environment.TickCount64 + 12000;
                    chrome = next;
                    RefreshPresence();
                }
                await Task.Delay(PollDelay(BrowserSource.YouTube, next != null || Environment.TickCount64 < keepYoutubeUntil ? 800 : 2200));
            }
        }

        internal static bool UseChrome(bool playing, bool applePlaying, bool prefer) =>
            playing && (!applePlaying || prefer);

        private void RefreshPresence() {
            if (closed) return;
            var cfg = Prefs.Default;
            var useChrome = UseChrome(chrome != null && cfg.YouTubeMusic, ActiveApple?.IsPaused == false, cfg.PreferYouTube);
            var song = useChrome ? chrome : ActiveApple;
            var winner = useChrome ? youtube : discordClient;
            try {
                bool visible = cfg.EnableDiscordRP && song != null && (!song.IsPaused || cfg.ShowRPWhenMusicPaused);
                long now = Environment.TickCount64;
                bool pending = gap.Deadline != 0;
                if (!visible && cfg.EnableDiscordRP && gap.Hold(now, cfg.EnableAppleWeb, cfg.YouTubeMusic)) {
                    if (!pending) {
                        _ = ExpireGap(gap.Deadline);
                        logger?.Log($"Track gap: {gap.Published} waiting");
                    }
                    return;
                }
                if (pending) {
                    var result = visible ? "replaced" : "cleared";
                    logger?.Log($"Track gap: {gap.Published} {result} after {now - gap.Deadline + TrackGap.LimitMs} ms");
                }
                gap.Publish(!visible ? BrowserSource.None : useChrome ? BrowserSource.YouTube :
                    song == webApple ? BrowserSource.Apple : BrowserSource.None);
                if (useChrome) discordClient.Disable();
                else if (cfg.EnableDiscordRP && cfg.YouTubeMusic && (song == null || (song.IsPaused && !cfg.ShowRPWhenMusicPaused)) && Environment.TickCount64 < keepYoutubeUntil)
                    youtube.ClearDuringTransition();
                else youtube.Disable();
                if (!visible || song == null) {
                    winner.Disable();
                    return;
                }
                winner.Enable();
                winner.SetPresence(song, cfg.ShowAppleMusicIcon, cfg.EnableRPCoverImages, cfg.ShowAlbumTitle);
            } catch (Exception e) { logger?.Log($"Discord unavailable: {e.GetType().Name}"); }
        }

        private readonly UpdateSchedule schedule = new();
        private async Task ScheduledCheck(CancellationToken token) {
            // An earlier download can still be winding down after a quick off/on.
            while (checking) await Task.Delay(1000, token);
            await CheckForUpdates(false, token);
        }

        internal bool TestUpdateBinding(SettingsWindow window) {
            if (!Diagnostic) return false;
            var settings = Prefs.Default;
            var original = settings.CheckForUpdatesOnStartup;
            settings.PropertyChanged += UpdatePreferenceChanged;
            try {
                var box = window.CheckBox_CheckForUpdatesOnStartup;
                foreach (bool enabled in new[] { false, true, false, true }) {
                    box.SetCurrentValue(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, enabled);
                    if (settings.CheckForUpdatesOnStartup != enabled || schedule.Enabled != enabled) return false;
                }
                return true;
            } finally {
                settings.PropertyChanged -= UpdatePreferenceChanged;
                schedule.SetEnabled(false, ScheduledCheck);
                settings.CheckForUpdatesOnStartup = original;
            }
        }
        private void UpdatePreferenceChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) {
            if (e.PropertyName != nameof(Prefs.CheckForUpdatesOnStartup)) return;
            if (Dispatcher.CheckAccess()) Apply();
            else Dispatcher.BeginInvoke((Action)Apply);

            void Apply() => schedule.SetEnabled(!closed && Prefs.Default.CheckForUpdatesOnStartup, ScheduledCheck);
        }

        private bool checking;
        internal async Task CheckForUpdates(bool manual, CancellationToken token = default) {
            bool Active() => !closed && !token.IsCancellationRequested && (manual || Prefs.Default.CheckForUpdatesOnStartup);
            if (checking || !Active()) return;
            checking = true;
            try {
                var tag = await Updates.Next();
                if (!Active()) return;
                if (tag == null) {
                    if (manual) System.Windows.MessageBox.Show(Localisation.Message_UpToDate);
                    return;
                }
                if (!manual && Updates.IsPaused(Environment.ProcessPath!, tag)) {
                    logger?.Log($"Automatic update paused after failed launch: {tag}");
                    return;
                }
                if ((manual || !Prefs.Default.AutomaticInstall) &&
                    System.Windows.MessageBox.Show(string.Format(Localisation.Message_AppUpdate, tag),
                     Localisation.Message_AppUpdate_Title, MessageBoxButton.YesNo) != System.Windows.MessageBoxResult.Yes) return;
                if (!Active()) return;
                await Updates.Install(tag, Active);
                await Dispatcher.InvokeAsync(() => Shutdown());
            } catch (OperationCanceledException) when (!Active()) {
                // The app closed or this automatic check was disabled before replacement.
            } catch (Exception ex) {
                logger?.Log($"Update failed: {ex.GetType().Name}");
                if (manual) System.Windows.MessageBox.Show(Localisation.Message_UpdateFailed);
            } finally { checking = false; }
        }
    }
}
