using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

namespace BandiRec
{
    // =========================================================================
    // Basit, thread-safe log yazıcı.
    // Konum: %LOCALAPPDATA%\BandiRec\logs\bandirec.log (1 MB'ı geçince .old'a döner)
    // Aynı yerden gelen aynı hata 10 sn içinde tekrar yazılmaz (60 FPS döngülerde dosya şişmesin).
    // =========================================================================
    public static class AppLog
    {
        private static readonly object _lock = new object();
        private static readonly Dictionary<string, DateTime> _lastSeen = new Dictionary<string, DateTime>();
        private static readonly Dictionary<string, int> _suppressed = new Dictionary<string, int>();
        private const long MaxBytes = 1024 * 1024;
        private static readonly TimeSpan DedupeWindow = TimeSpan.FromSeconds(10);

        public static readonly string LogDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BandiRec", "logs");
        public static readonly string LogPath = Path.Combine(LogDirectory, "bandirec.log");

        public static void Info(string message)
        {
            Write("INFO ", message, null);
        }

        public static void Error(Exception ex,
            [CallerMemberName] string member = "",
            [CallerFilePath] string file = "",
            [CallerLineNumber] int line = 0)
        {
            Error(null, ex, member, file, line);
        }

        public static void Error(string context, Exception ex,
            [CallerMemberName] string member = "",
            [CallerFilePath] string file = "",
            [CallerLineNumber] int line = 0)
        {
            string where = Path.GetFileName(file) + ":" + line + " " + member;
            string msg = (context != null ? context + " | " : "") + where +
                         (ex != null ? " | " + ex.GetType().Name + ": " + ex.Message : "");
            Write("ERROR", msg, ex != null ? where + "|" + ex.GetType().Name : where);
        }

        private static void Write(string level, string message, string dedupeKey)
        {
            try
            {
                lock (_lock)
                {
                    DateTime now = DateTime.Now;
                    string suffix = "";
                    if (dedupeKey != null)
                    {
                        DateTime last;
                        if (_lastSeen.TryGetValue(dedupeKey, out last) && now - last < DedupeWindow)
                        {
                            int n;
                            _suppressed.TryGetValue(dedupeKey, out n);
                            _suppressed[dedupeKey] = n + 1;
                            return;
                        }
                        _lastSeen[dedupeKey] = now;
                        int skipped;
                        if (_suppressed.TryGetValue(dedupeKey, out skipped) && skipped > 0)
                        {
                            suffix = " (+" + skipped + " tekrar bastırıldı)";
                            _suppressed[dedupeKey] = 0;
                        }
                    }

                    Directory.CreateDirectory(LogDirectory);
                    FileInfo fi = new FileInfo(LogPath);
                    if (fi.Exists && fi.Length > MaxBytes)
                    {
                        string old = LogPath + ".old";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(LogPath, old);
                    }

                    File.AppendAllText(LogPath,
                        now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [" + level + "] " + message + suffix + Environment.NewLine,
                        Encoding.UTF8);
                }
            }
            catch
            {
                // Log yazılamıyorsa yapacak bir şey yok; uygulamayı asla düşürme.
            }
        }
    }
}
