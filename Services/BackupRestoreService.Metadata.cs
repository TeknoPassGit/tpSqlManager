using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TpSqlManager.Helpers;
using TpSqlManager.Models;

namespace TpSqlManager.Services
{
    public sealed partial class BackupRestoreService
    {
        private static async Task<SqlConnection> OpenAsync(ConnectionOptions options, CancellationToken token)
        {
            var connection = new SqlConnection(options.BuildConnectionString("master"));
            try
            {
                await connection.OpenAsync(token).ConfigureAwait(false);
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT ISNULL(IS_SRVROLEMEMBER('sysadmin'),0)"; command.CommandTimeout = options.Timeout;
                    if (Convert.ToInt32(await command.ExecuteScalarAsync(token).ConfigureAwait(false)) != 1) throw new InvalidOperationException("Backup/Restore güvenlik denetimleri için bu sürüm sysadmin gerektirir. Uygulama yetki vermez.");
                }
                return connection;
            }
            catch { connection.Dispose(); throw; }
        }
        private static async Task<DataTable> ReadTableAsync(SqlConnection connection, string sql, string path, int position, CancellationToken token)
        {
            using (var command = connection.CreateCommand())
            {
                command.CommandText = sql; command.CommandTimeout = 30;
                if (path != null) command.Parameters.Add("@path", SqlDbType.NVarChar, 4000).Value = ServerFilePaths.Normalize(path);
                if (position > 0) command.Parameters.Add("@position", SqlDbType.Int).Value = position;
                using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
                {
                    var table = new DataTable();
                    for (int i = 0; i < reader.FieldCount; i++) table.Columns.Add(reader.GetName(i), reader.GetFieldType(i));
                    while (await reader.ReadAsync(token).ConfigureAwait(false))
                    {
                        if (table.Rows.Count >= 5000) throw new IOException("Medya metadata sınırı (5000 satır) aşıldı.");
                        var values = new object[reader.FieldCount]; reader.GetValues(values); table.Rows.Add(values);
                    }
                    return table;
                }
            }
        }
        public async Task<BackupMedia> ReadMediaAsync(ConnectionOptions options, string path, CancellationToken token)
        {
            using (var connection = await OpenAsync(options, token).ConfigureAwait(false))
            {
                var label = await ReadTableAsync(connection, "RESTORE LABELONLY FROM DISK=@path", path, 0, token).ConfigureAwait(false);
                if (label.Rows.Count != 1 || BackupSql.Value(label.Rows[0], "FamilyCount") == null) throw new IOException("Medya aile sayısı güvenilir okunamadı.");
                int families = Convert.ToInt32(BackupSql.Value(label.Rows[0], "FamilyCount"));
                if (families != 1) throw new NotSupportedException("Bu yedek " + families + " medya ailesine bölünmüş. Çok dosyalı/striped medya bu sürümde desteklenmiyor; tüm medyayı SQL Server araçlarıyla yönetin.");
                var table = await ReadTableAsync(connection, "RESTORE HEADERONLY FROM DISK=@path", path, 0, token).ConfigureAwait(false);
                foreach (string name in new[] { "Position", "DatabaseName", "BackupType" }) if (!table.Columns.Contains(name)) throw new IOException("Gerekli HEADERONLY kolonu yok: " + name);
                var result = new BackupMedia { Families = families };
                foreach (DataRow row in table.Rows) result.Sets.Add(BackupSql.ReadHeader(row));
                if (result.Sets.Count == 0) throw new IOException("Yedek dosyasında backup set bulunamadı.");
                return result;
            }
        }
        public async Task<List<RestoreFileMap>> ReadFilesAsync(ConnectionOptions options, string path, int position, CancellationToken token)
        {
            if (position < 1) throw new ArgumentException("Geçersiz backup set pozisyonu.");
            using (var connection = await OpenAsync(options, token).ConfigureAwait(false))
            {
                var table = await ReadTableAsync(connection, "RESTORE FILELISTONLY FROM DISK=@path WITH FILE=@position", path, position, token).ConfigureAwait(false);
                foreach (string column in new[] { "LogicalName", "PhysicalName", "Type", "Size", "FileId" }) if (!table.Columns.Contains(column)) throw new IOException("Gerekli FILELISTONLY kolonu yok: " + column);
                return table.Rows.Cast<DataRow>().Select(row => new RestoreFileMap { LogicalName = Convert.ToString(BackupSql.Value(row, "LogicalName")), OriginalPath = Convert.ToString(BackupSql.Value(row, "PhysicalName")), Type = Convert.ToString(BackupSql.Value(row, "Type")), Size = Convert.ToInt64(BackupSql.Value(row, "Size", 0L)), FileId = Convert.ToInt64(BackupSql.Value(row, "FileId", 0L)), Present = Convert.ToBoolean(BackupSql.Value(row, "IsPresent", true)) }).ToList();
            }
        }
        public async Task<ServerDirectories> GetDirectoriesAsync(ConnectionOptions options, CancellationToken token)
        {
            using (var connection = await OpenAsync(options, token).ConfigureAwait(false))
            using (var command = connection.CreateCommand())
            {
                // Unknown SERVERPROPERTY names return NULL on older SQL Server versions.
                command.CommandText = "SELECT CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultDataPath')),CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultLogPath')); SELECT type,physical_name FROM sys.master_files WHERE database_id=1 AND type IN(0,1)";
                using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
                {
                    await reader.ReadAsync(token).ConfigureAwait(false);
                    var result = new ServerDirectories { Data = reader.IsDBNull(0) ? null : reader.GetString(0), Log = reader.IsDBNull(1) ? null : reader.GetString(1), Source = "SQL Server varsayılan klasörleri" };
                    await reader.NextResultAsync(token).ConfigureAwait(false);
                    while (await reader.ReadAsync(token).ConfigureAwait(false))
                    {
                        if (reader.GetByte(0) == 0 && String.IsNullOrEmpty(result.Data)) { result.Data = Path.GetDirectoryName(reader.GetString(1)); result.Source = "master dosyalarından klasör önerisi; doğrulayın"; }
                        if (reader.GetByte(0) == 1 && String.IsNullOrEmpty(result.Log)) { result.Log = Path.GetDirectoryName(reader.GetString(1)); result.Source = "master dosyalarından klasör önerisi; doğrulayın"; }
                    }
                    return result;
                }
            }
        }
        public async Task<FilePresence> ProbeFileAsync(ConnectionOptions options, ServerInfo server, string path, CancellationToken token)
        {
            path = ServerFilePaths.Normalize(path);
            FilePresence client = FilePresence.Unknown;
            if (ServerFilePaths.CanInspectOnClient(server.IsLocal, path))
            {
                try { File.GetAttributes(path); client = FilePresence.Exists; }
                catch (FileNotFoundException) { try { if (Directory.Exists(Path.GetDirectoryName(path))) client = FilePresence.Missing; } catch (IOException) { } }
                catch (DirectoryNotFoundException) { }
                catch (UnauthorizedAccessException) { }
                catch (IOException) { }
            }
            using (var connection = await OpenAsync(options, token).ConfigureAwait(false))
            {
                var table = await ReadTableAsync(connection, "EXEC master.dbo.xp_fileexist @path", path, 0, token).ConfigureAwait(false);
                if (table.Rows.Count > 0 && table.Columns.Count > 0 && Convert.ToInt32(table.Rows[0][0]) == 1) return FilePresence.Exists;
            }
            // A remote xp_fileexist=0 may mean access denied, not absence.
            return client;
        }
        public async Task VerifyOnlyAsync(ConnectionOptions options, string path, int position, IProgress<ManagementProgress> progress, CancellationToken token)
        {
            using (var connection = await OpenAsync(options, token).ConfigureAwait(false))
            using (var command = connection.CreateCommand())
            {
                connection.InfoMessage += (sender, message) => { foreach (SqlError item in message.Errors) progress?.Report(new ManagementProgress { Message = item.Message, PercentComplete = BackupSql.StatsPercentage(item.Number, item.Message) }); };
                command.CommandText = "RESTORE VERIFYONLY FROM DISK=@path WITH FILE=@position"; command.CommandTimeout = 0;
                command.Parameters.Add("@path", SqlDbType.NVarChar, 4000).Value = ServerFilePaths.Normalize(path); command.Parameters.Add("@position", SqlDbType.Int).Value = position;
                await execute(command, token).ConfigureAwait(false);
            }
        }
        private static bool SamePath(string a, string b) { return String.Equals(ServerFilePaths.Normalize(a), ServerFilePaths.Normalize(b), StringComparison.OrdinalIgnoreCase); }
        public static bool IsUncertain(Exception error)
        { var sql = error as SqlException; return error is OperationCanceledException || error is TimeoutException || (sql != null && (sql.Class >= 20 || new[] { -2, 0, 64, 233, 10053, 10054, 10060 }.Contains(sql.Number))); }
        private static async Task<long> HistoryIdAsync(ConnectionOptions options, string database, CancellationToken token)
        {
            using (var connection = await OpenAsync(options, token).ConfigureAwait(false))
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT ISNULL(MAX(restore_history_id),0) FROM msdb.dbo.restorehistory WHERE destination_database_name=@name";
                command.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = database;
                return Convert.ToInt64(await command.ExecuteScalarAsync(token).ConfigureAwait(false));
            }
        }
    }
}
