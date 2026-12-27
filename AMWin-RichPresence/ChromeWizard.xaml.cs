using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace AMWin_RichPresence;

public partial class ChromeWizard : Window {
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    long baseline, since;
    bool closed, delayed;
    int step;
    internal static void Open(Window? owner) {
        var current = Application.Current.Windows.OfType<ChromeWizard>().FirstOrDefault();
        if (current == null) {
            current = new ChromeWizard { Owner = owner };
            current.Show();
        }
        current.WindowState = WindowState.Normal;
        current.Activate();
    }

    public ChromeWizard() {
        InitializeComponent();
        Location.Text = ChromeBridge.Folder;
        timer.Tick += (_, _) => Check();
        Closed += (_, _) => { closed = true; timer.Stop(); };
        Page(1, "連接 Chrome 與 YouTube Music",
            "精靈會驗證主程式簽章、設定本機連線，並開啟 Chrome 擴充功能頁和資料夾。請用平常播放音樂的 Chrome 設定檔。已有安裝時，修復會用內建版本覆蓋擴充功能檔案。",
            "開始設定");
        Feedback.Text = "這是選用功能。擴充功能只讀取 music.youtube.com 的播放器資訊。設定後會停用第三方縮圖上傳。稍後可從「一般」重新開啟精靈。";
    }
    void Page(int index, string title, string guide, string action) {
        step = index;
        Steps.Value = index;
        Heading.Text = $"{index} / 4   {title}";
        Guide.Text = guide;
        Next.Content = action;
        Tools.Visibility = index is 2 or 3 ? Visibility.Visible : Visibility.Collapsed;
    }
    void Cancel(object sender, RoutedEventArgs e) => Close();
    void CopyPath(object sender, RoutedEventArgs e) {
        try { Clipboard.SetText(Location.Text); Feedback.Text = "已複製。請在選擇資料夾視窗的網址列貼上路徑，按 Enter。"; }
        catch { Location.SelectAll(); Location.Focus(); Feedback.Text = "請按 Ctrl+C 複製路徑。"; }
    }
    void Folder(object sender, RoutedEventArgs e) {
        try { Process.Start(new ProcessStartInfo(ChromeBridge.Folder) { UseShellExecute = true }); }
        catch { Feedback.Text = "請複製上方路徑並貼到檔案總管。"; }
    }
    void Browser(object sender, RoutedEventArgs e) {
        try {
            var chrome = new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86,
                Environment.SpecialFolder.LocalApplicationData }
                .Select(f => Path.Combine(Environment.GetFolderPath(f), @"Google\Chrome\Application\chrome.exe"))
                .First(p => Path.IsPathFullyQualified(p) && File.Exists(p));
            Process.Start(new ProcessStartInfo(chrome) { UseShellExecute = false, ArgumentList = { "chrome://extensions/" } });
        } catch { Feedback.Text = "找不到 Chrome 或無法啟動。請在 Google Chrome 網址列輸入 chrome://extensions/。"; }
    }
    async void Continue(object sender, RoutedEventArgs e) {
        if (step == 4) { Close(); return; }
        if (step == 1) {
            Next.IsEnabled = false;
            Feedback.Text = "正在驗證簽章並準備檔案…";
            try {
                await Task.Run(Updates.VerifyRunning);
                if (closed) return;
                ChromeBridge.Install();
                baseline = ChromeBridge.Connections;
                ChromeBridge.Start();
            } catch (Exception ex) {
                Feedback.Text = $"無法完成設定（{ex.GetType().Name}）。請確認 GitHub 連線、官方版本及資料夾寫入權限，再重試。";
                Next.IsEnabled = true;
                return;
            }
            Page(2, "開啟開發人員模式",
                "在 Chrome 的 chrome://extensions/ 頁面，確認右上角「開發人員模式」已開啟。若已開啟，直接前往下一步。",
                "下一步");
            Later.Content = "關閉";
            Next.IsEnabled = true;
            Feedback.Text = "請只載入下方指定的 AMWin 資料夾。關閉精靈會保留已完成的設定。";
            Folder(sender, e);
            Browser(sender, e);
            Activate();
            since = Environment.TickCount64;
            timer.Start();
        } else {
            Page(3, "載入 AMWin 擴充功能",
                "在 Chrome 左上方按「載入未封裝項目」。複製下方路徑，貼到選擇視窗的網址列，按 Enter，再按「選擇資料夾」。已安裝請在 AMWin · YouTube Music 卡片按重新載入。",
                "再次檢查");
            Feedback.Text = "正在等待 Chrome 回報。載入後會自動確認，不用播放音樂。";
            delayed = false;
            since = Environment.TickCount64;
            Check();
        }
    }
    void Check() {
        if (ChromeBridge.ConnectedSince(baseline)) {
            timer.Stop();
            Page(4, "Chrome 已連線",
                $"已收到 AMWin · YouTube Music {ChromeBridge.Bundled} 的新回報。可開啟 YouTube Music 分頁或 PWA 播放歌曲。", "完成");
            Later.Visibility = Visibility.Collapsed;
            Feedback.Text = "已確認這台電腦的本機連線。若有多個 Chrome 設定檔，請確認播放用的設定檔也已啟用擴充功能。";
        } else if (!delayed && step == 3 && Environment.TickCount64 - since >= 30000) {
            delayed = true;
            Feedback.Text = "尚未收到回報，仍在檢查。請確認選到 Extension 資料夾、擴充功能已啟用，並按卡片上的重新載入。若有錯誤，請確認 Chrome 允許原生訊息。";
        }
    }
}
