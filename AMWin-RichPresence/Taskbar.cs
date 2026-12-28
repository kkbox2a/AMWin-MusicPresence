using System;
using System.Windows;

namespace AMWin_RichPresence {
    public partial class Taskbar {

        internal static void ShowWindow() {
            var app = Application.Current;
            if (app == null || app.Dispatcher.HasShutdownStarted) return;
            foreach (Window window in app.Windows) {
                if (window is not SettingsWindow settings) continue;
                if (!settings.IsVisible) settings.Show();
                if (settings.WindowState == WindowState.Minimized) settings.WindowState = WindowState.Normal;
                settings.Activate();
                return;
            }
            new SettingsWindow().Show();
        }

        internal void TaskbarIcon_DoubleClick(object sender, RoutedEventArgs e) {
            ShowWindow();
        }

        internal void MenuItemSettings_Click(object sender, RoutedEventArgs e) {
            ShowWindow();
        }

        internal void MenuItemExit_Click(object sender, RoutedEventArgs e) {
            Application.Current.Shutdown();
        }
    }
}
