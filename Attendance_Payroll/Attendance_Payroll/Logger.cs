using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;

namespace Attendance_Payroll
{
    /// <summary>
    /// Minimal file logger. Writes to %LOCALAPPDATA%\AttendancePayroll\logs\yyyy-MM-dd.log.
    /// Logging never throws: a logging failure must not take the application down.
    /// </summary>
    public static class Logger
    {
        private static readonly object FileLock = new object();
        private static readonly Dictionary<string, DateTime> LastShown = new Dictionary<string, DateTime>();
        private static readonly TimeSpan ShowThrottle = TimeSpan.FromSeconds(30);

        public static string LogDirectory
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "AttendancePayroll", "logs");
            }
        }

        public static string CurrentLogFile
        {
            get { return Path.Combine(LogDirectory, DateTime.Now.ToString("yyyy-MM-dd") + ".log"); }
        }

        public static void Info(string message)
        {
            Write("INFO", message, null);
        }

        /// <summary>A recoverable problem the user does not need to be told about.</summary>
        public static void Warn(string context, Exception ex = null)
        {
            Write("WARN", context, ex);
        }

        /// <summary>A failure; logged only.</summary>
        public static void Error(string context, Exception ex = null)
        {
            Write("ERROR", context, ex);
        }

        /// <summary>
        /// A failure that affects the user (saving, loading, scanning): logged, then shown
        /// in a message box. The same message is shown at most once every 30 seconds so a
        /// repeating failure (timer, retry loop) cannot bury the user in dialogs.
        /// Safe to call from any thread.
        /// </summary>
        public static void ErrorAndShow(string userMessage, string context, Exception ex)
        {
            Write("ERROR", context, ex);

            try
            {
                lock (LastShown)
                {
                    DateTime last;
                    if (LastShown.TryGetValue(userMessage, out last) && DateTime.UtcNow - last < ShowThrottle)
                        return;
                    LastShown[userMessage] = DateTime.UtcNow;
                }

                string text = userMessage;
                if (ex != null && !string.IsNullOrWhiteSpace(ex.Message))
                    text += "\n\nDetails: " + ex.Message;
                text += "\n\nFull details were saved to:\n" + CurrentLogFile;

                var app = Application.Current;
                if (app == null) return;

                // BeginInvoke: never block a background thread (or deadlock) waiting on the UI.
                app.Dispatcher.BeginInvoke(new Action(() =>
                    MessageBox.Show(text, "Attendance & Payroll", MessageBoxButton.OK, MessageBoxImage.Error)));
            }
            catch (Exception uiEx)
            {
                Write("WARN", "Could not show error message to the user", uiEx);
            }
        }

        private static void Write(string level, string message, Exception ex)
        {
            try
            {
                var sb = new StringBuilder();
                sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"))
                  .Append(" [").Append(level).Append("] ")
                  .Append(message);
                if (ex != null)
                    sb.AppendLine().Append(ex.ToString());   // type, message, stack trace, inner exceptions
                sb.AppendLine();

                lock (FileLock)
                {
                    Directory.CreateDirectory(LogDirectory);
                    File.AppendAllText(CurrentLogFile, sb.ToString(), Encoding.UTF8);
                }
            }
            catch
            {
                // Intentionally ignored: logging must never throw (disk full, no permission,
                // file locked). There is nowhere else left to report a logging failure.
            }
        }
    }
}
