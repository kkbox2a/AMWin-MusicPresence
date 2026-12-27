using System;
using System.IO;
using System.Threading.Tasks;

namespace AMWin_RichPresence;

internal static class Entry {
    [STAThread]
    public static int Main(string[] args) {
        if (args.Length == 0 || args[0] == "--open-settings-window") {
            App.Main();
            return 0;
        }
        // Diagnostics never initialise Discord or output media metadata.
        try {
            if (args[0] == "--ui-test") {
                var app = new App(true);
                app.InitializeComponent();
                _ = new SettingsWindow();
                return 0;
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

    static bool Checks() =>
        YouTubeMusic.Matches("Song", "Song | YouTube Music - Google Chrome") &&
        YouTubeMusic.Matches("Song", "Song | YouTube Music - 音訊播放中") &&
        !YouTubeMusic.Matches("Song", "Song - YouTube - Google Chrome") &&
        !YouTubeMusic.Matches("Song", "Other Song | YouTube Music") &&
        YouTubeMusic.VideoId("https://music.youtube.com/watch?v=0123456789A&list=test") == "0123456789A" &&
        YouTubeMusic.VideoId("https://music.youtube.com.example/watch?v=0123456789A") == null &&
        App.UseChrome(true, false, false) && !App.UseChrome(true, true, false) &&
        App.UseChrome(true, true, true) && !App.UseChrome(false, false, true) &&
        Updates.Parse("v1.10.0") > Updates.Parse("v1.9.9") && Updates.Parse("v2.0.0/..") == null &&
        Properties.Settings.Default.Properties["YouTubeMusic"] != null &&
        Properties.Settings.Default.Properties["AutomaticInstall"] != null;
}
