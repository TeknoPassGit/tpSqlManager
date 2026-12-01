using System;
using System.Data.SqlClient;

namespace TpSqlManager.Models
{
    public sealed class ConnectionOptions
    {
        public string Server { get; set; }
        public bool WindowsAuthentication { get; set; } = true;
        public string UserName { get; set; }
        public string Password { get; set; }
        public int Timeout { get; set; } = 15;
        public bool Encrypt { get; set; }
        public bool TrustServerCertificate { get; set; }

        public string BuildConnectionString(string database = "master")
        {
            if (String.IsNullOrWhiteSpace(Server)) throw new ArgumentException("Sunucu adresi giriniz.");
            if (Timeout < 1 || Timeout > 120) throw new ArgumentException("Zaman aşımı 1–120 saniye olmalıdır.");
            if (!WindowsAuthentication && String.IsNullOrWhiteSpace(UserName)) throw new ArgumentException("SQL kullanıcı adı giriniz.");
            var builder = new SqlConnectionStringBuilder
            {
                DataSource = Server.Trim(), InitialCatalog = database,
                IntegratedSecurity = WindowsAuthentication, ConnectTimeout = Timeout,
                Encrypt = Encrypt, TrustServerCertificate = TrustServerCertificate,
                ApplicationName = "TpSqlManager", PersistSecurityInfo = false,
                Pooling = false
            };
            if (!WindowsAuthentication) { builder.UserID = UserName; builder.Password = Password ?? ""; }
            return builder.ConnectionString;
        }
    }
}
