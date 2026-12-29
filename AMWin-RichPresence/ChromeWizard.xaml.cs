using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Automation;
using System.Runtime.InteropServices;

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
        MaxHeight = SystemParameters.WorkArea.Height;
        Location.Text = ChromeBridge.Folder;
        timer.Tick += (_, _) => Check();
        Closed += (_, _) => { closed = stopped = true; timer.Stop(); };
        Page(1, "連接 Chrome 與 YouTube Music",
            "精靈會驗證主程式簽章、設定本機連線，並開啟 Chrome 擴充功能頁和資料夾。請用平常播放音樂的 Chrome 設定檔。已有安裝時，修復會用內建版本覆蓋擴充功能檔案。",
            "開始設定");
        Feedback.Text = "這是選用功能。擴充功能只讀取 music.youtube.com 的播放器資訊。設定後會停用第三方縮圖上傳。稍後可從「一般」重新開啟精靈。";
    }
    void Page(int index, string title, string guide, string action) {
        if (step != index) Instructions.ScrollToTop();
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
        FolderNotice.Visibility = Visibility.Collapsed;
        var error = OpenDirectory(ChromeBridge.Folder, ShellOpen, OpenById);
        if (error == null) return;
        FolderNotice.Text = error;
        FolderNotice.Visibility = Visibility.Visible;
        Location.SelectAll();
        Location.BringIntoView();
    }
    static void ShellOpen(string path) {
        using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int SHParseDisplayName(string name, IntPtr bind, out IntPtr id, uint mask, out uint attributes);
    [DllImport("shell32.dll", ExactSpelling = true)]
    static extern int SHOpenFolderAndSelectItems(IntPtr folder, uint count, IntPtr children, uint flags);
    // With zero children the shell selects the supplied item in its parent.
    // Select the manifest so Explorer opens Extension, not ChromeBridge.
    static int OpenById(string path) {
        var manifest = Path.Combine(path, "manifest.json");
        if (!File.Exists(manifest)) return unchecked((int)0x80070002);
        int hr = SHParseDisplayName(manifest, IntPtr.Zero, out var id, 0, out _);
        if (hr < 0) return hr;
        if (id == IntPtr.Zero) return unchecked((int)0x80004005);
        try { return SHOpenFolderAndSelectItems(id, 0, IntPtr.Zero, 0); }
        finally { Marshal.FreeCoTaskMem(id); }
    }
    internal static string? OpenDirectory(string path, Action<string> open, Func<string, int> retry) {
        if (!Path.IsPathFullyQualified(path) || !Directory.Exists(path))
            return "找不到擴充功能資料夾或沒有讀取權限，請重新執行設定。";
        try { open(path); return null; }
        catch (Exception ex) when (ex is not OutOfMemoryException) {
            int first = ex is System.ComponentModel.Win32Exception win ? win.NativeErrorCode : ex.HResult;
            int hr;
            try { hr = retry(path); }
            catch (Exception second) when (second is not OutOfMemoryException) { hr = second.HResult; }
            if (hr >= 0) return null;
            var code = $"{ex.GetType().Name} 0x{first:X8} / 0x{hr:X8}";
            // A secondary logon can read its own directory even if it cannot ask
            // the desktop owner's Explorer to open it. Show only our bundle names.
            string[] files = ["manifest.json", "player.js", "worker.js"];
            if (!files.All(name => File.Exists(Path.Combine(path, name))))
                return $"無法確認擴充功能檔案，請檢查權限或重新執行設定。（{code}）";
            return $"檔案總管無法開啟。已在此列出資料夾內的擴充功能檔案：{string.Join("、", files)}。\n" +
                $"請按「複製路徑」，在 Chrome 按「載入未封裝項目」，將路徑貼到選擇視窗的網址列。（{code}）";
        }
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumCallback callback, IntPtr data);
    delegate bool EnumCallback(IntPtr hwnd, IntPtr data);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr key, IntPtr flags);
    const string ExtensionsUrl = "chrome://extensions/";
    volatile bool stopped;
    bool opening;

    // Some Chrome builds ignore internal command-line URLs. Only address the new
    // foreground Chrome window and its empty, focused native omnibox.
    async Task<bool> Navigate(string chrome) {
        var existing = new System.Collections.Generic.HashSet<IntPtr>();
        EnumWindows((handle, _) => { existing.Add(handle); return true; }, IntPtr.Zero);
        Process.Start(new ProcessStartInfo(chrome) { UseShellExecute = false,
            ArgumentList = { "--new-window", ExtensionsUrl } });
        bool submitted = false;
        for (int i = 0; i < 30 && !stopped; i++) {
            await Task.Delay(300);
            var hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero || existing.Contains(hwnd)) continue;
            var win = AutomationElement.FromHandle(hwnd);
            if (win.Current.ClassName != "Chrome_WidgetWin_1") continue;
            using var process = Process.GetProcessById(win.Current.ProcessId);
            if (!string.Equals(process.MainModule?.FileName, chrome, StringComparison.OrdinalIgnoreCase)) continue;
            var title = win.Current.Name;
            if (title is "擴充功能 - Google Chrome" or "Extensions - Google Chrome") return true;
            if (submitted || title is not ("新分頁 - Google Chrome" or "New Tab - Google Chrome")) continue;
            var bar = win.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, "view_1012"));
            if (bar == null || bar.Current.ProcessId != process.Id ||
                bar.Current.ControlType != ControlType.Edit || !bar.TryGetCurrentPattern(ValuePattern.Pattern, out var raw)) continue;
            if (!bar.Current.HasKeyboardFocus) continue;
            var field = (ValuePattern)raw;
            if (field.Current.Value != "" || stopped || GetForegroundWindow() != hwnd) continue;
            field.SetValue(ExtensionsUrl);
            await Task.Delay(180);
            if (stopped || GetForegroundWindow() != hwnd || !bar.Current.HasKeyboardFocus ||
                field.Current.Value.TrimEnd('/') != ExtensionsUrl.TrimEnd('/')) return false;
            PostMessage(hwnd, 0x100, 13, 0x1c0001);
            PostMessage(hwnd, 0x101, 13, unchecked((int)0xc01c0001));
            submitted = true;
        }
        return false;
    }

    async void Browser(object sender, RoutedEventArgs e) {
        if (opening) return;
        opening = true;
        try {
            var chrome = new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86,
                Environment.SpecialFolder.LocalApplicationData }
                .Select(f => Path.Combine(Environment.GetFolderPath(f), @"Google\Chrome\Application\chrome.exe"))
                .First(p => Path.IsPathFullyQualified(p) && File.Exists(p));
            if (!await Task.Run(() => Navigate(chrome)) && !closed && step == 2)
                Feedback.Text = "未確認擴充功能頁。請在 Chrome 網址列輸入 chrome://extensions/。";
        } catch { if (step == 2) Feedback.Text = "請在 Google Chrome 網址列輸入 chrome://extensions/。"; }
        finally {
            opening = false;
            if (!closed && step is 2 or 3) {
                if (ReferenceEquals(sender, Next)) { Folder(sender, e); await Task.Delay(600); }
                if (!closed) Activate();
            }
        }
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
            Browser(sender, e);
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
    // Exercise both shell results without opening real windows during diagnostics.
    static bool TestFolder() {
        var path = Path.Combine(Path.GetTempPath(), "AMWin 測試 " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        try {
            int calls = 0;
            void Deny(string _) => throw new System.ComponentModel.Win32Exception(5, "private");
            if (OpenDirectory(path, _ => { }, _ => ++calls) != null || calls != 0) return false;
            if (OpenDirectory(path, Deny, _ => { calls++; return 0; }) != null || calls != 1) return false;
            if (OpenDirectory(path, Deny, _ => throw new IOException())?.Contains("無法確認") != true)
                return false;
            foreach (var file in new[] { "manifest.json", "worker.js", "player.js", "private" })
                File.WriteAllText(Path.Combine(path, file), "");
            var message = OpenDirectory(path, Deny, _ => unchecked((int)0x80070005));
            return message != null && message.Contains("manifest.json") && message.Contains("80070005")
                && !message.Contains("private") && !message.Contains(path)
                && OpenDirectory(Path.Combine(path, "missing"), _ => calls++, _ => ++calls) != null
                && calls == 1;
        } finally { Directory.Delete(path, true); }
    }

    // Diagnostics exercise the actual waiting page and DispatcherTimer.
    // No install, registration, browser launch or version message is performed.
    internal async Task<bool> TestWaiting() {
        if (Application.Current is not App { Diagnostic: true } || !TestFolder()) return false;
        baseline = ChromeBridge.Connections;
        step = 2;
        Continue(Next, new RoutedEventArgs());
        timer.Start();
        try {
            await Task.Delay(31500);
            return step == 3 && delayed && Feedback.Text.Contains("尚未收到回報") &&
                Next.IsEnabled && timer.IsEnabled && ChromeBridge.Connections == baseline;
        } finally { timer.Stop(); }
    }

    void Check() {
        if (ChromeBridge.ConnectedSince(baseline)) {
            timer.Stop();
            FolderNotice.Visibility = Visibility.Collapsed;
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
