using DiscordRPC.Logging;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;

namespace AMWin_RichPresence {
    internal class Logger : ILogger {

        readonly object gate = new();
        readonly string folder;
        readonly Func<DateTime> clock;
        string? lastMsg;
        DateTime lastTime;
        int msgRepeatCount;

        public Logger() : this(Constants.AppDataFolder, () => DateTime.Now) { }

        internal Logger(string folder, Func<DateTime> clock) {
            this.folder = folder;
            this.clock = clock;
            Directory.CreateDirectory(folder);
        }

        ~Logger() {
            FlushLog();
        }

        public void Log(string msg) {
            lock (gate) {
                var now = clock();
                bool newDay = now.Date != lastTime.Date;
                if (!newDay && msg == lastMsg) {
                    msgRepeatCount++;
                } else {
                    FlushLog();
                    lastMsg = msg;
                    WriteLog(now, msg);
                    if (newDay) TrimLogs(now);
                }
                lastTime = now;
            }
        }

        private void TrimLogs(DateTime now) {
            try {
                var oldest = Directory.GetFiles(folder, "????-??-??.log")
                    .Where(path => DateOnly.TryParseExact(Path.GetFileNameWithoutExtension(path), "yyyy-MM-dd",
                        System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out _))
                    .OrderDescending(StringComparer.Ordinal).Skip(Constants.MaxLogFiles).LastOrDefault();
                if (oldest != null && Path.GetFileName(oldest) != FormattableString.Invariant($"{now:yyyy-MM-dd}.log"))
                    File.Delete(oldest);
            } catch (Exception ex) {
                System.Diagnostics.Trace.WriteLine($"Could not trim logs: {ex}");
            }
        }

        private void WriteLog(DateTime time, string msg) {
            var name = time.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            var newMsg = FormattableString.Invariant($"[{time:HH:mm:ss}] {msg}");
#if DEBUG
            System.Diagnostics.Trace.WriteLine(newMsg);
#endif
            try {
                File.AppendAllText(Path.Combine(folder, name + ".log"), newMsg + "\n");
            } catch (Exception ex) {
                System.Diagnostics.Trace.WriteLine($"Could not write to log file: {ex}");
            }
        }

        private void FlushLog() {
            if (msgRepeatCount > 0) {
                WriteLog(lastTime, $"Previous message repeated {msgRepeatCount} times");
                msgRepeatCount = 0;
            }
        }

        public LogLevel Level { get { return LogLevel.Error; } set { } }


        public void Trace(string message, params object[] args) {
            //Log($"[RPC-TRACE] {string.Format(message, args)}");
        }

        public void Info(string message, params object[] args) {
            //Log($"[RPC-INFO] {string.Format(message, args)}");
        }

        public void Warning(string message, params object[] args) {
            //Log($"[RPC-WARN] {string.Format(message, args)}");
        }

        public void Error(string message, params object[] args) {
            Log($"[RPC-ERROR] {string.Format(message, args)}");
        }
    }
}
