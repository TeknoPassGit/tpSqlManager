using System;
using System.Collections.Generic;
using System.Data;
namespace TpSqlManager.Models
{
    public sealed class DatabaseProperties
    {
        public DataTable Values { get; } = new DataTable();
        public DataTable Files { get; } = new DataTable();
        public List<string> Notices { get; } = new List<string>();
    }
    public enum HealthStatus { NoErrorsDetected, IntegrityErrors, Incomplete, PermissionDenied, Cancelled, Unknown }
    public sealed class HealthEvidence
    {
        public int Number { get; set; }
        public int Severity { get; set; }
        public string Message { get; set; }
    }
    public sealed class HealthResult
    {
        public HealthStatus Status { get; set; }
        public bool Completed { get; set; }
        public TimeSpan Duration { get; set; }
        public string Sql { get; set; }
        public List<HealthEvidence> Messages { get; } = new List<HealthEvidence>();
        public string Report(string server, string database)
        { return "Sunucu: " + server + "\r\nVeritabanı: " + database + "\r\n" + Sql + "\r\n" + Label(Status) + " • " + Duration.TotalSeconds.ToString("0.00") + " sn • Tamamlandı: " + Completed + "\r\nBu sonuç seçilen kontrolün kapsamındadır; tüm veri ve uygulama doğruluğunu garanti etmez.\r\n" + String.Join("\r\n", Messages.ConvertAll(m => "SQL " + m.Number + " / önem " + m.Severity + ": " + m.Message)); }
        public static string Label(HealthStatus status)
        { switch (status) { case HealthStatus.NoErrorsDetected: return "Bütünlük hatası tespit edilmedi"; case HealthStatus.IntegrityErrors: return "Bütünlük hatası tespit edildi"; case HealthStatus.Incomplete: return "Kontrol tamamlanamadı"; case HealthStatus.PermissionDenied: return "Yetki yetersiz"; case HealthStatus.Cancelled: return "Kullanıcı tarafından iptal edildi"; default: return "Sonuç belirsiz"; } }
    }
}
