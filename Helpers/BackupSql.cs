using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TpSqlManager.Models;
namespace TpSqlManager.Helpers
{
    public static class BackupSql
    {
        public static bool CanRestoreVersion(BackupSetInfo set, ServerInfo server)
        { Version version; return set != null && set.VersionMajor > 0 && Version.TryParse(server.Version, out version) && (set.VersionMajor < version.Major || (set.VersionMajor == version.Major && set.VersionMinor <= version.Minor)); }
        public static string StatusLabel(ManagementStatus? status)
        { return status == null ? "İstenmedi" : status == ManagementStatus.Succeeded ? "Başarılı" : status == ManagementStatus.Failed ? "Başarısız" : status == ManagementStatus.Cancelled ? "İptal edildi" : "Belirsiz"; }
        public static bool CanCompress(ServerInfo info)
        {
            Version version; if (!Version.TryParse(info.Version, out version)) return false;
            string edition = (info.Edition ?? "").ToUpperInvariant();
            if (edition.Contains("EXPRESS") || edition.Contains("WEB")) return false;
            if (edition.Contains("ENTERPRISE") || edition.Contains("DEVELOPER") || edition.Contains("EVALUATION") || edition.Contains("DATACENTER")) return version.Major >= 10;
            return edition.Contains("STANDARD") && (version.Major > 10 || (version.Major == 10 && version.Minor >= 50));
        }
        public static string SuggestedFileName(string database, DateTime now)
        {
            string safe = new string(database.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray()).Trim(' ', '.');
            if (safe.Length > 100) safe = safe.Substring(0, 100);
            return (safe.Length == 0 ? "Veritabani" : safe) + "_" + now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".bak";
        }
        public static double? StatsPercentage(int number, string message)
        {
            if (number != 3211) return null;
            var match = Regex.Match(message, @"\d+(?:[.,]\d+)?"); double value;
            return match.Success && Double.TryParse(match.Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) && value >= 0 && value <= 100 ? (double?)value : null;
        }
        public static string Backup(BackupRequest request, string marker)
        {
            SqlNames.Quote(request.Database); ServerFilePaths.Normalize(request.Path);
            if (new[] { "tempdb", "mssqlsystemresource" }.Contains(request.Database, StringComparer.OrdinalIgnoreCase)) throw new ArgumentException("Bu sistem veritabanı yedeklenemez.");
            return "BACKUP DATABASE " + SqlNames.Quote(request.Database) + " TO DISK = " + ServerFilePaths.Literal(request.Path) + "\r\nWITH NOINIT, NOFORMAT, STATS = 5, NAME = " + ServerFilePaths.Literal(marker) + (request.CopyOnly ? ", COPY_ONLY" : "") + (request.Checksum ? ", CHECKSUM" : "") + (request.Compression ? ", COMPRESSION" : "") + ";";
        }
        public static string Restore(RestoreRequest request)
        {
            ServerFilePaths.ValidateDatabaseName(request.Database); ServerFilePaths.Normalize(request.Path);
            if (request.Set == null || request.Set.Position < 1 || request.Set.Type != 1 || request.Set.Damaged) throw new ArgumentException("Yalnızca hasarlı işareti bulunmayan tam veritabanı yedekleri desteklenir.");
            if (request.Files.Count == 0 || request.Files.Count > 128) throw new ArgumentException("Restore dosya eşleştirmeleri eksik veya 128 dosya sınırı aşıldı.");
            foreach (var file in request.Files) if ((file.Type != "D" && file.Type != "L") || !file.Present || String.IsNullOrEmpty(file.LogicalName)) throw new ArgumentException("Desteklenmeyen/eksik özel dosya türü. Yalnızca mevcut D/L dosyaları desteklenir.");
            if (request.Files.Select(f => ServerFilePaths.Normalize(f.TargetPath)).Distinct(StringComparer.OrdinalIgnoreCase).Count() != request.Files.Count) throw new ArgumentException("Aynı hedef dosya yolu iki kez kullanılamaz.");
            if (request.Files.Select(f => f.LogicalName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != request.Files.Count) throw new ArgumentException("Logical dosya adları tekil olmalıdır.");
            if (request.Overwrite && (!request.DataLossApproved || request.TypedDatabaseName != request.Database)) throw new ArgumentException("Üzerine restore için veri kaybı onayı ve hedef adının birebir yazılması gerekir.");
            return "RESTORE DATABASE " + SqlNames.Quote(request.Database) + " FROM DISK = " + ServerFilePaths.Literal(request.Path) + "\r\nWITH FILE = " + request.Set.Position + ", RECOVERY, STATS = 5,\r\n" + String.Join(",\r\n", request.Files.Select(f => "MOVE " + ServerFilePaths.Literal(f.LogicalName) + " TO " + ServerFilePaths.Literal(ServerFilePaths.Normalize(f.TargetPath)))) + (request.Overwrite ? ",\r\nREPLACE" : "") + ";";
        }
        public static List<RestoreFileMap> MapFiles(IEnumerable<RestoreFileMap> files, string database, ServerDirectories directories, string folder = null)
        {
            string safe = Path.GetFileNameWithoutExtension(SuggestedFileName(database, new DateTime(2000, 1, 1))); safe = safe.Substring(0, safe.Length - "_20000101_000000".Length);
            return files.Select(f => new RestoreFileMap { LogicalName = f.LogicalName, OriginalPath = f.OriginalPath, Type = f.Type, Size = f.Size, FileId = f.FileId, Present = f.Present, TargetPath = String.IsNullOrWhiteSpace(folder ?? (f.Type == "L" ? directories.Log : directories.Data)) ? "" : Path.Combine(folder ?? (f.Type == "L" ? directories.Log : directories.Data), safe + "_" + f.FileId + (f.Type == "L" ? ".ldf" : f.FileId == 1 ? ".mdf" : ".ndf")) }).ToList();
        }
        public static bool SameSet(BackupSetInfo a, BackupSetInfo b)
        { return a != null && b != null && a.Position == b.Position && (a.Guid.HasValue && b.Guid.HasValue ? a.Guid == b.Guid : a.Database == b.Database && a.Started == b.Started && a.Finished == b.Finished && a.Size == b.Size && a.Type == b.Type); }
        public static object Value(DataRow row, string column, object fallback = null)
        { var col = row.Table.Columns.Cast<DataColumn>().FirstOrDefault(c => String.Equals(c.ColumnName, column, StringComparison.OrdinalIgnoreCase)); return col == null || row.IsNull(col) ? fallback : row[col]; }
        public static BackupSetInfo ReadHeader(DataRow row)
        {
            int type = Convert.ToInt32(Value(row, "BackupType", 0)); object guid = Value(row, "BackupSetGUID");
            return new BackupSetInfo { Position = Convert.ToInt32(Value(row, "Position", 0)), Name = Convert.ToString(Value(row, "BackupName", "")), Database = Convert.ToString(Value(row, "DatabaseName", "")), Type = type, TypeDescription = type == 1 ? "Tam veritabanı" : type == 2 ? "Transaction log (desteklenmiyor)" : type == 5 ? "Differential (desteklenmiyor)" : "Tür " + type + " (desteklenmiyor)", Started = (DateTime?)Value(row, "BackupStartDate"), Finished = (DateTime?)Value(row, "BackupFinishDate"), Size = Convert.ToInt64(Value(row, "BackupSize", 0L)), VersionMajor = Convert.ToInt32(Value(row, "SoftwareVersionMajor", 0)), VersionMinor = Convert.ToInt32(Value(row, "SoftwareVersionMinor", 0)), VersionBuild = Convert.ToInt32(Value(row, "SoftwareVersionBuild", 0)), Guid = guid == null ? (Guid?)null : System.Guid.Parse(guid.ToString()), CopyOnly = Convert.ToBoolean(Value(row, "IsCopyOnly", false)), Checksums = Convert.ToBoolean(Value(row, "HasBackupChecksums", false)), Damaged = Convert.ToBoolean(Value(row, "IsDamaged", false)) };
        }
    }
}
