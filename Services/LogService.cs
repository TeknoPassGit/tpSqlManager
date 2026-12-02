using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
namespace TpSqlManager.Services
{
    public enum LogOperation { Startup, Shutdown, Connection, Query, Attach, Detach, Backup, Restore, Health, AppError, Csv, Verify }
    public enum LogOutcome { Success, Failure, Cancelled, Unknown, IntegrityErrors }
    public sealed class LogService : IDisposable
    {
        private readonly object sync = new object(); private Task tail = Task.CompletedTask;
        public string DirectoryPath { get; }
        public int RetentionDays { get; set; } = 30;
        public bool WriteFailed { get; private set; }
        public LogService(string directory = null) { DirectoryPath = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TeknoPass", "TpSqlManager", "Logs"); }
        public static string Identity(string value)
        {
            if (String.IsNullOrWhiteSpace(value)) return "—";
            if (value.Length > 256 || value.IndexOfAny(new[] { ';', '\r', '\n', '\t', '=' }) >= 0 || Regex.IsMatch(value, "password|pwd|user id|initial catalog", RegexOptions.IgnoreCase)) return "[Gizlendi]";
            return value;
        }
        public static string SafeError(int? number)
        { return !number.HasValue ? "Ayrıntılar yalnızca işlem ekranında gösterilir." : number == 18456 ? "Kimlik doğrulanamadı." : number == -2 ? "SQL zaman aşımı." : new[] { 229, 262, 297, 2571, 916, 7983 }.Contains(number.Value) ? "SQL yetkisi yetersiz." : "SQL işlemi tamamlanamadı; özgün açıklama loglanmadı."; }
        public void Write(LogOperation operation, string server, string database, TimeSpan duration, LogOutcome outcome, int? error = null)
        {
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz") + "\t" + operation + "\t" + Identity(server) + "\t" + Identity(database) + "\t" + duration.TotalMilliseconds.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " ms\t" + outcome + "\t" + (error?.ToString() ?? "—") + "\t" + SafeError(error);
            lock (sync) tail = tail.ContinueWith(previous => { try { Directory.CreateDirectory(DirectoryPath); File.AppendAllText(Path.Combine(DirectoryPath, "tpsql-" + DateTime.Now.ToString("yyyyMMdd") + ".log"), line + Environment.NewLine, new UTF8Encoding(true)); Prune(DateTime.Now); } catch (Exception) { WriteFailed = true; } }, TaskScheduler.Default);
        }
        public void Prune(DateTime now)
        {
            try
            {
                foreach (string path in Directory.GetFiles(DirectoryPath, "tpsql-????????.log"))
                {
                    DateTime day; string name = Path.GetFileName(path);
                    if (Regex.IsMatch(name, @"^tpsql-\d{8}\.log$") && DateTime.TryParseExact(name.Substring(6, 8), "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out day) && day.Date < now.Date.AddDays(-Math.Max(1, Math.Min(3650, RetentionDays)) + 1)) File.Delete(path);
                }
            }
            catch (Exception) { WriteFailed = true; }
        }
        public Task FlushAsync() { lock (sync) return tail; }
        public string[] Files() { try { return Directory.GetFiles(DirectoryPath, "tpsql-????????.log").OrderByDescending(p => p).Take(3650).ToArray(); } catch (Exception) { return new string[0]; } }
        public Task<string> ReadAsync(string path)
        {
            return Task.Run(() => { try { if (!Files().Contains(path)) return "Log dosyası seçin."; using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (var reader = new StreamReader(stream, Encoding.UTF8, true)) { var buffer = new char[1048576]; int read = reader.ReadBlock(buffer, 0, buffer.Length); return new string(buffer, 0, read) + (reader.EndOfStream ? "" : "\r\n[Görüntüleme 1 Mi karakterle sınırlandı.]"); } } catch (Exception) { return "Log okunamadı. Klasör/dosya erişimini kontrol edin."; } });
        }
        public void Dispose() { try { FlushAsync().Wait(TimeSpan.FromSeconds(2)); } catch (Exception) { } }
        public static LogOutcome Outcome(Models.ManagementStatus status) { return status == Models.ManagementStatus.Succeeded ? LogOutcome.Success : status == Models.ManagementStatus.Failed ? LogOutcome.Failure : status == Models.ManagementStatus.Cancelled ? LogOutcome.Cancelled : LogOutcome.Unknown; }
    }
}
