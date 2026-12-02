using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TpSqlManager.Models;

namespace TpSqlManager.Helpers
{
    public static class ServerFilePaths
    {
        public static bool IsUnc(string path) { return path != null && Regex.IsMatch(path, @"^\\\\[^\\]+\\[^\\]+(?:\\|$)") && !path.StartsWith(@"\\?\") && !path.StartsWith(@"\\.\"); }
        public static string Normalize(string path)
        {
            if (String.IsNullOrWhiteSpace(path) || path.IndexOfAny(new[] { '\0', '\r', '\n' }) >= 0) throw new ArgumentException("Dosya yolu boş veya geçersiz.");
            string value = path.Trim().Replace('/', '\\');
            if (!IsUnc(value) && !Regex.IsMatch(value, @"^[A-Za-z]:\\")) throw new ArgumentException("Tam sunucu yolu girin: C:\\Veri\\Dosya.mdf veya \\\\sunucu\\paylaşım\\Dosya.mdf.");
            string full = System.IO.Path.GetFullPath(value);
            return full.Length == System.IO.Path.GetPathRoot(full).Length ? full : full.TrimEnd('\\');
        }
        public static void ValidateDatabaseName(string database)
        {
            SqlNames.Quote(database);
            if (database.Trim() != database || new[] { "master", "model", "msdb", "tempdb", "mssqlsystemresource" }.Contains(database, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException("Sistem veritabanı veya başında/sonunda boşluk olan ad kullanılamaz.");
        }
        public static bool CanInspectOnClient(bool localServer, string path) { return localServer || IsUnc(path); }
        public static bool CanCopy(bool localServer, AttachRequest request)
        { return localServer || (IsUnc(request.TargetDirectory) && request.Files.All(f => IsUnc(f.Path))); }
        public static string Literal(string value) { return "N'" + value.Replace("'", "''") + "'"; }
        public static DatabaseFileKind KindFromPath(string path)
        {
            switch (System.IO.Path.GetExtension(path).ToLowerInvariant())
            { case ".mdf": return DatabaseFileKind.MDF; case ".ndf": return DatabaseFileKind.NDF; case ".ldf": return DatabaseFileKind.LDF; default: throw new ArgumentException("Yalnızca MDF, NDF ve LDF dosyaları desteklenir."); }
        }
    }
}
