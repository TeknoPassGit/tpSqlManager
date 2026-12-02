using System;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using TpSqlManager.Models;
namespace TpSqlManager.Services
{
    public sealed class DatabasePropertiesService
    {
        private const string Unknown = "Bilgi alınamadı / yetki veya görünürlük yetersiz";
        public async Task<DatabaseProperties> ReadAsync(ConnectionOptions options, string database, CancellationToken token)
        {
            var result = new DatabaseProperties(); result.Values.Columns.Add("Özellik"); result.Values.Columns.Add("Değer");
            foreach (string column in new[] { "Logical Name", "Tür", "Fiziksel yol", "Boyut MiB", "Maksimum", "Otomatik büyüme" }) result.Files.Columns.Add(column);
            Action<string, object> add = (key, value) => result.Values.Rows.Add(key, value == null || value == DBNull.Value ? Unknown : value is bool ? ((bool)value ? "Evet" : "Hayır") : Convert.ToString(value, CultureInfo.GetCultureInfo("tr-TR")));
            add("Veritabanı", database); add("SQL Server adresi", options.Server);
            using (var connection = new SqlConnection(options.BuildConnectionString()))
            {
                await connection.OpenAsync(token).ConfigureAwait(false);
                using (var cmd = connection.CreateCommand())
                {
                    cmd.CommandTimeout = 30;
                    cmd.CommandText = "SELECT SERVERPROPERTY('ProductVersion'), SERVERPROPERTY('Edition'); SELECT name,create_date,state_desc,compatibility_level,recovery_model_desc,collation_name,SUSER_SNAME(owner_sid),is_read_only,user_access_desc FROM sys.databases WHERE name=@db;";
                    cmd.Parameters.Add("@db", SqlDbType.NVarChar, 128).Value = database;
                    using (token.Register(() => { try { cmd.Cancel(); } catch (Exception) { } }))
                    using (var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false))
                    {
                        if (await reader.ReadAsync(token).ConfigureAwait(false)) { add("Sürüm", reader[0]); add("Edisyon", reader[1]); }
                        await reader.NextResultAsync(token).ConfigureAwait(false);
                        string[] names = { "Veritabanı adı (sunucu)", "Oluşturulma tarihi", "Durum", "Compatibility Level", "Recovery Model", "Collation", "Sahip", "Read Only", "Erişim modu" };
                        if (await reader.ReadAsync(token).ConfigureAwait(false)) for (int i = 0; i < names.Length; i++) add(names[i], reader[i]);
                        else foreach (string name in names) add(name, null);
                    }
                }
                // AUTO_CLOSE databases can expose a NULL collation in master while closed.
                // Opening a read-only metadata session makes it available without ALTER DATABASE.
                foreach (DataRow row in result.Values.Rows)
                    if ((string)row[0] == "Collation" && (string)row[1] == Unknown)
                    {
                        try
                        {
                            using (var metadata = new SqlConnection(options.BuildConnectionString(database)))
                            {
                                await metadata.OpenAsync(token).ConfigureAwait(false);
                                using (var cmd = metadata.CreateCommand()) { cmd.CommandText = "SELECT CONVERT(nvarchar(128),DATABASEPROPERTYEX(DB_NAME(),'Collation'))"; var value = await cmd.ExecuteScalarAsync(token).ConfigureAwait(false); if (value != null && value != DBNull.Value) row[1] = value; }
                            }
                        }
                        catch (SqlException error) { result.Notices.Add("Collation okunamadı (SQL " + error.Number + ")."); }
                    }
                bool complete = false; long data = 0, log = 0; int count = 0;
                try
                {
                    using (var cmd = connection.CreateCommand())
                    {
                        cmd.CommandText = "SELECT CASE WHEN IS_SRVROLEMEMBER('sysadmin')=1 OR HAS_PERMS_BY_NAME(@db,'DATABASE','VIEW DEFINITION')=1 THEN 1 ELSE 0 END; SELECT name,type_desc,physical_name,CONVERT(bigint,size),max_size,growth,is_percent_growth,type FROM sys.master_files WHERE database_id=DB_ID(@db) ORDER BY file_id;";
                        cmd.Parameters.Add("@db", SqlDbType.NVarChar, 128).Value = database;
                        using (var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false))
                        {
                            if (await reader.ReadAsync(token).ConfigureAwait(false)) complete = Convert.ToInt32(reader[0]) == 1;
                            await reader.NextResultAsync(token).ConfigureAwait(false);
                            while (await reader.ReadAsync(token).ConfigureAwait(false))
                            {
                                count++; long pages = reader.GetInt64(3); int type = Convert.ToInt32(reader[7]);
                                if (type == 0) data += pages; else if (type == 1) log += pages; else complete = false;
                                int max = reader.GetInt32(4), growth = reader.GetInt32(5);
                                result.Files.Rows.Add(reader[0], reader[1], reader.IsDBNull(2) || String.IsNullOrEmpty(reader.GetString(2)) ? Unknown : reader[2], (pages / 128m).ToString("0.###"), max == -1 ? "Sınırsız (motor sınırına kadar)" : max == 0 ? "Büyüme yok" : (max / 128m).ToString("0.###") + " MiB", growth == 0 ? "Kapalı" : reader.GetBoolean(6) ? growth + "%" : (growth / 128m).ToString("0.###") + " MiB");
                            }
                        }
                    }
                }
                catch (SqlException error) { result.Notices.Add("Dosya bilgileri alınamadı (SQL " + error.Number + ")."); complete = false; }
                add("Veri boyutu MiB", complete && count > 0 ? (object)(data / 128m) : null); add("Log boyutu MiB", complete && count > 0 ? (object)(log / 128m) : null); add("Toplam boyut MiB", complete && count > 0 ? (object)((data + log) / 128m) : null);
                object[] backups = { null, null, null };
                try
                {
                    using (var cmd = connection.CreateCommand())
                    {
                        cmd.CommandText = "SELECT type,MAX(backup_finish_date) FROM msdb.dbo.backupset WHERE database_name=@db AND type IN ('D','I','L') GROUP BY type"; cmd.Parameters.Add("@db", SqlDbType.NVarChar, 128).Value = database;
                        using (var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false))
                            while (await reader.ReadAsync(token).ConfigureAwait(false)) { int i = reader.GetString(0) == "D" ? 0 : reader.GetString(0) == "I" ? 1 : 2; backups[i] = reader[1]; }
                        for (int i = 0; i < 3; i++) if (backups[i] == null) backups[i] = "Kayıt bulunamadı; geçmiş silinmiş olabilir";
                    }
                }
                catch (SqlException error) { result.Notices.Add("Yedek geçmişi alınamadı (SQL " + error.Number + ")."); }
                add("Son tam yedek", backups[0]); add("Son differential yedek", backups[1]); add("Son transaction log yedeği", backups[2]);
            }
            token.ThrowIfCancellationRequested(); return result;
        }
    }
}
