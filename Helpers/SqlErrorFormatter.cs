using System;
using System.Data.SqlClient;
namespace TpSqlManager.Helpers
{
    public static class SqlErrorFormatter
    {
        public static string Format(Exception error)
        {
            var sql = error as SqlException;
            if (sql == null) return error.Message;
            string hint;
            switch (sql.Number)
            {
                case 18456: hint = "Kimlik doğrulanamadı. Kullanıcı adı, parola ve sunucunun kimlik doğrulama modunu kontrol edin."; break;
                case 4060: case 916: hint = "Veritabanına erişilemiyor. Kullanıcı yetkilerini ve veritabanı durumunu kontrol edin."; break;
                case -2: hint = "İşlem zaman aşımına uğradı. Sunucu erişimini ve zaman aşımı ayarını kontrol edin."; break;
                case 53: case 26: case 40: case 2: hint = "Sunucuya ulaşılamadı. Sunucu/örnek adı, port, SQL Server hizmeti ve ağ ayarlarını kontrol edin."; break;
                default: hint = "SQL Server işlemi tamamlanamadı. Ağ, sertifika ve erişim yetkilerini kontrol edin."; break;
            }
            return hint + Environment.NewLine + Environment.NewLine + "SQL Server hata numarası: " + sql.Number + Environment.NewLine + "Orijinal hata: " + sql.Message;
        }
    }
}
