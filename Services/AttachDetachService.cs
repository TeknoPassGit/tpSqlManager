using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TpSqlManager.Helpers;
using TpSqlManager.Models;

namespace TpSqlManager.Services
{
    public sealed class AttachDetachService
    {
        private readonly Func<SqlCommand, CancellationToken, Task> execute;
        public bool IsBusy { get { return ManagementOperationGate.IsBusy; } }
        public AttachDetachService(Func<SqlCommand, CancellationToken, Task> commandExecutor = null)
        { execute = commandExecutor ?? (async (command, token) => { await command.ExecuteNonQueryAsync(token).ConfigureAwait(false); }); }

        public static void Validate(AttachRequest request)
        {
            ServerFilePaths.ValidateDatabaseName(request.Database);
            if (request.Files.Count == 0 || request.Files.Count > 128 || request.Files.Count(f => f.Kind == DatabaseFileKind.MDF) != 1) throw new ArgumentException("Tam bir MDF ve en çok 128 dosya seçin.");
            foreach (var file in request.Files) if (ServerFilePaths.KindFromPath(ServerFilePaths.Normalize(file.Path)) != file.Kind) throw new ArgumentException("Dosya uzantısı/türü eşleşmiyor.");
            if (request.Files.Select(f => ServerFilePaths.Normalize(f.Path)).Distinct(StringComparer.OrdinalIgnoreCase).Count() != request.Files.Count) throw new ArgumentException("Aynı dosya birden fazla eklenemez.");
            if (request.RebuildLog && request.Files.Any(f => f.Kind == DatabaseFileKind.LDF)) throw new ArgumentException("Log rebuild için LDF eklemeyin; mevcut loglar varsa standart attach kullanın.");
            if (!request.RebuildLog && !request.Files.Any(f => f.Kind == DatabaseFileKind.LDF)) throw new ArgumentException("Standart attach için tüm LDF dosyalarını ekleyin. Eksik log için ayrı ve onaylı rebuild seçeneği gerekir.");
            if (request.UseCopies) ServerFilePaths.Normalize(request.TargetDirectory);
        }
        public static string AttachSql(AttachRequest request, bool effectivePaths = false)
        {
            Validate(request);
            return "CREATE DATABASE " + SqlNames.Quote(request.Database) + " ON\r\n" + String.Join(",\r\n", request.Files.OrderBy(f => f.Kind).Select(f => "(FILENAME = " + ServerFilePaths.Literal(request.UseCopies && !effectivePaths ? Path.Combine(ServerFilePaths.Normalize(request.TargetDirectory), Path.GetFileName(f.Path)) : ServerFilePaths.Normalize(f.Path)) + ")")) + (request.RebuildLog ? "\r\nFOR ATTACH_REBUILD_LOG;" : "\r\nFOR ATTACH;");
        }
        public static string DetachSql(string database)
        { ServerFilePaths.ValidateDatabaseName(database); return "EXEC master.dbo.sp_detach_db @dbname = " + ServerFilePaths.Literal(database) + ", @skipchecks = N'true';"; }

        private Task<ManagementResult> Start(Func<Task<ManagementResult>> operation)
        {
            var lease = ManagementOperationGate.Enter();
            return Task.Run(async () => { using (lease) return await operation().ConfigureAwait(false); });
        }
        public Task<ManagementResult> AttachAsync(ConnectionOptions options, AttachRequest request, IProgress<ManagementProgress> progress, CancellationToken token)
        {
            // Snapshot the editable UI request before yielding.
            var frozen = new AttachRequest { Database = request.Database, UseCopies = request.UseCopies, TargetDirectory = request.TargetDirectory, OriginalFilesApproved = request.OriginalFilesApproved, RebuildLog = request.RebuildLog, RebuildApproved = request.RebuildApproved, Confirmed = request.Confirmed, Files = request.Files.Select(f => new DatabaseFile { Kind = f.Kind, Path = f.Path }).ToList() };
            return Start(async () =>
            {
                var watch = Stopwatch.StartNew(); var result = new ManagementResult { Database = frozen.Database, RebuildLog = frozen.RebuildLog };
                try
                {
                    Validate(frozen);
                    if (!frozen.Confirmed || (!frozen.UseCopies && !frozen.OriginalFilesApproved) || (frozen.RebuildLog && !frozen.RebuildApproved)) throw new InvalidOperationException("Gerekli kullanıcı onayları alınmadı; işlem başlatılmadı.");
                    token.ThrowIfCancellationRequested();
                    var info = await new SqlConnectionService().TestAsync(options, token).ConfigureAwait(false);
                    if (frozen.UseCopies && !ServerFilePaths.CanCopy(info.IsLocal, frozen)) throw new IOException("Uzak sunucuda kopyalama için kaynak ve hedeflerin tamamı erişilebilir UNC yolları olmalıdır. Yerel sürücü yolları uzak sunucuya aktarılmaz.");
                    foreach (var file in frozen.Files)
                    {
                        file.Path = ServerFilePaths.Normalize(file.Path);
                        if (ServerFilePaths.CanInspectOnClient(info.IsLocal, file.Path) && !File.Exists(file.Path)) throw new FileNotFoundException("İstemciden erişilebilir dosya bulunamadı; izinleri de kontrol edin.", file.Path);
                    }
                    progress?.Report(new ManagementProgress { Message = "Sunucu dosya ve veritabanı kontrolleri…" });
                    using (var connection = new SqlConnection(options.BuildConnectionString("master")))
                    {
                        connection.InfoMessage += (sender, message) => { lock (result) if ((result.Detail?.Length ?? 0) < 1048576) result.Detail += "\r\n" + message.Message; };
                        await connection.OpenAsync(token).ConfigureAwait(false);
                        await CheckNameAndOwnershipAsync(connection, frozen.Database, frozen.Files, token).ConfigureAwait(false);
                        var manifest = await ReadManifestAsync(connection, frozen.Files.Single(f => f.Kind == DatabaseFileKind.MDF).Path, token).ConfigureAwait(false);
                        ValidateManifest(frozen, manifest);
                        // Even omitted original paths must not belong to a mounted database.
                        await CheckOwnershipAsync(connection, manifest, token).ConfigureAwait(false);
                        if (frozen.RebuildLog)
                            foreach (var log in manifest.Where(f => f.Kind == DatabaseFileKind.LDF))
                                if (await ServerFileExistsAsync(connection, log.Path, token).ConfigureAwait(false)) throw new IOException("MDF içindeki özgün log yolu sunucuda mevcut: " + log.Path + ". SQL Server bu logu kullanabilir. Dosyaya dokunulmadı; standart attach için tüm logları ekleyin.");
                        if (frozen.UseCopies)
                            result.EffectiveFiles = await new FileCopyService().CopyAsync(frozen, result, progress, token).ConfigureAwait(false);
                        else result.EffectiveFiles = frozen.Files;
                        await CheckNameAndOwnershipAsync(connection, frozen.Database, result.EffectiveFiles, token).ConfigureAwait(false);
                        token.ThrowIfCancellationRequested();
                        var effective = new AttachRequest { Database = frozen.Database, Files = result.EffectiveFiles, UseCopies = false, RebuildLog = frozen.RebuildLog };
                        using (var command = connection.CreateCommand())
                        {
                            command.CommandTimeout = 120; command.CommandText = AttachSql(effective, true);
                            progress?.Report(new ManagementProgress { Message = "SQL Server attach işlemi sürüyor; gerçek yüzde bilgisi sağlanmıyor…" });
                            result.Dispatched = true;
                            await execute(command, token).ConfigureAwait(false);
                        }
                    }
                    result = await VerifyAsync(options, result, true).ConfigureAwait(false);
                }
                catch (Exception error)
                {
                    result.ErrorNumber = (error as SqlException)?.Number;
                    result.Detail += "\r\n" + DescribeError(error);
                    result.UncertainCommandOutcome = IsUncertain(error);
                    if (result.Dispatched) result = await VerifyAsync(options, result, true).ConfigureAwait(false);
                    else result.Status = error is OperationCanceledException ? ManagementStatus.Cancelled : ManagementStatus.Failed;
                }
                result.Duration = watch.Elapsed;
                if (result.CreatedCopies.Count > 0) result.Detail += "\r\nOluşturulan kopyalar (kısmi dosyalar dahil, otomatik silinmedi):\r\n" + String.Join("\r\n", result.CreatedCopies);
                return result;
            });
        }

        public Task<ManagementResult> DetachAsync(ConnectionOptions options, string database, bool confirmed, IProgress<ManagementProgress> progress, CancellationToken token)
        {
            return Start(async () =>
            {
                var watch = Stopwatch.StartNew(); var result = new ManagementResult { Database = database };
                try
                {
                    ServerFilePaths.ValidateDatabaseName(database);
                    if (!confirmed) throw new InvalidOperationException("Detach onayı verilmedi.");
                    var snapshot = await InspectAsync(options, database, token).ConfigureAwait(false);
                    if (snapshot == null) throw new InvalidOperationException("Veritabanı bulunamadı.");
                    if (snapshot.DatabaseId <= 4) throw new InvalidOperationException("Sistem veritabanı ayrılamaz.");
                    result.EffectiveFiles = snapshot.Files;
                    if (snapshot.Connections.Count > 0) throw new InvalidOperationException("Aktif bağlantılar var. Hiçbiri zorla kapatılmadı. Uygulama içi oturumlar için ayrı onay verin; dış oturumları sahipleri kapatmalıdır.");
                    token.ThrowIfCancellationRequested();
                    using (var connection = new SqlConnection(options.BuildConnectionString("master")))
                    {
                        connection.InfoMessage += (sender, message) => { lock (result) if ((result.Detail?.Length ?? 0) < 1048576) result.Detail += "\r\n" + message.Message; };
                        await connection.OpenAsync(token).ConfigureAwait(false);
                        using (var command = connection.CreateCommand())
                        {
                            command.CommandTimeout = 120; command.CommandText = "EXEC master.dbo.sp_detach_db @dbname=@name, @skipchecks=N'true'";
                            command.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = database;
                            progress?.Report(new ManagementProgress { Message = "SQL Server detach işlemi sürüyor; yüzde bilgisi sağlanmıyor…" });
                            result.Dispatched = true;
                            await execute(command, token).ConfigureAwait(false);
                        }
                    }
                    result = await VerifyAsync(options, result, false).ConfigureAwait(false);
                }
                catch (Exception error)
                {
                    result.ErrorNumber = (error as SqlException)?.Number;
                    result.Detail += "\r\n" + DescribeError(error);
                    result.UncertainCommandOutcome = IsUncertain(error);
                    if (result.Dispatched) result = await VerifyAsync(options, result, false).ConfigureAwait(false);
                    else result.Status = error is OperationCanceledException ? ManagementStatus.Cancelled : ManagementStatus.Failed;
                }
                result.Duration = watch.Elapsed; return result;
            });
        }

        public async Task<DetachInfo> InspectAsync(ConnectionOptions options, string database, CancellationToken token)
        {
            using (var connection = new SqlConnection(options.BuildConnectionString("master")))
            {
                await connection.OpenAsync(token).ConfigureAwait(false);
                using (var command = connection.CreateCommand())
                {
                    command.CommandTimeout = options.Timeout;
                    command.CommandText = @"IF ISNULL(IS_SRVROLEMEMBER('sysadmin'),0)<>1 RAISERROR(N'Attach/Detach görünürlüğü için sysadmin gerekir; yetkiler değiştirilmedi.',16,1);
SELECT database_id,state_desc,user_access_desc,recovery_model_desc,compatibility_level,name FROM sys.databases WHERE name=@name;
SELECT type,physical_name,CONVERT(bigint,size)*8192,name,file_id FROM sys.master_files WHERE database_id=DB_ID(@name) ORDER BY file_id;
SELECT DISTINCT spid,RTRIM(loginame),RTRIM(hostname),RTRIM(program_name),RTRIM(status),CONVERT(int,open_tran) FROM sys.sysprocesses WHERE dbid=DB_ID(@name) AND spid<>@@SPID;";
                    command.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = database;
                    using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
                    {
                        if (!await reader.ReadAsync(token).ConfigureAwait(false)) return null;
                        var result = new DetachInfo { Database = reader.GetString(5), DatabaseId = reader.GetInt32(0), State = reader.GetString(1), AccessMode = reader.GetString(2), RecoveryModel = reader.GetString(3), CompatibilityLevel = reader.GetByte(4) };
                        await reader.NextResultAsync(token).ConfigureAwait(false);
                        while (await reader.ReadAsync(token).ConfigureAwait(false)) result.Files.Add(new DatabaseFile { Kind = reader.GetByte(0) == 1 ? DatabaseFileKind.LDF : (reader.GetInt32(4) == 1 ? DatabaseFileKind.MDF : DatabaseFileKind.NDF), Path = reader.GetString(1), Size = reader.GetInt64(2), LogicalName = reader.GetString(3) });
                        await reader.NextResultAsync(token).ConfigureAwait(false);
                        while (await reader.ReadAsync(token).ConfigureAwait(false)) result.Connections.Add(new DatabaseConnectionInfo { SessionId = reader.GetInt16(0), Login = reader.GetString(1), Host = reader.GetString(2), Program = reader.GetString(3), State = reader.GetString(4), OpenTransactions = reader.GetInt32(5) });
                        return result;
                    }
                }
            }
        }

        public async Task<ManagementResult> VerifyAsync(ConnectionOptions options, ManagementResult result, bool attaching)
        {
            try
            {
                var snapshot = await InspectAsync(options, result.Database, CancellationToken.None).ConfigureAwait(false);
                if (attaching)
                {
                    if (snapshot == null) { result.Status = result.UncertainCommandOutcome ? ManagementStatus.Unknown : ManagementStatus.Failed; result.Verified = !result.UncertainCommandOutcome; result.Detail += "\r\nDoğrulama anında veritabanı sunucuda bağlı değil."; }
                    else if (snapshot.State == "ONLINE" && result.EffectiveFiles.Count > 0 && result.EffectiveFiles.All(f => snapshot.Files.Any(s => SamePath(s.Path, f.Path))) && snapshot.Files.All(s => result.EffectiveFiles.Any(f => SamePath(s.Path, f.Path)) || (result.RebuildLog && s.Kind == DatabaseFileKind.LDF)))
                    { result.Status = ManagementStatus.Succeeded; result.Verified = true; result.EffectiveFiles = snapshot.Files; result.Detail += "\r\nDoğrulama: ONLINE veritabanı ve hedef dosya yolları sunucuda eşleşiyor."; }
                    else { result.Status = ManagementStatus.Unknown; result.Detail += "\r\nBelirsiz: veritabanı mevcut; durum veya dosyalar beklenenle eşleşmiyor (" + snapshot.State + ")."; }
                }
                else
                {
                    result.Verified = snapshot == null || !result.UncertainCommandOutcome; result.Status = snapshot == null ? ManagementStatus.Succeeded : (result.UncertainCommandOutcome ? ManagementStatus.Unknown : ManagementStatus.Failed);
                    result.Detail += snapshot == null ? "\r\nDoğrulama: veritabanı sunucudan ayrıldı. Fiziksel dosyalar silinmedi." : "\r\nDoğrulama: veritabanı hâlâ sunucuya bağlı (" + snapshot.State + "). Erişim modu değiştirilmedi.";
                }
            }
            catch (Exception error) { result.Status = ManagementStatus.Unknown; result.Verified = false; result.Detail += "\r\nSonuç BELİRSİZ. Sunucu durumu doğrulanamadı. İşlem otomatik tekrarlanmayacak.\r\n" + DescribeError(error); }
            return result;
        }
        private static async Task CheckNameAndOwnershipAsync(SqlConnection connection, string database, IList<DatabaseFile> files, CancellationToken token)
        {
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT COUNT(*) FROM sys.databases WHERE name=@name";
                command.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = database;
                if (Convert.ToInt32(await command.ExecuteScalarAsync(token).ConfigureAwait(false)) != 0) throw new InvalidOperationException("Aynı isimde veritabanı zaten mevcut. Attach engellendi.");
            }
            await CheckOwnershipAsync(connection, files, token).ConfigureAwait(false);
        }
        private static async Task CheckOwnershipAsync(SqlConnection connection, IList<DatabaseFile> files, CancellationToken token)
        {
            using (var command = connection.CreateCommand())
            {
                // Full catalog visibility is required to avoid an unsafe false negative.
                command.CommandText = "SELECT IS_SRVROLEMEMBER('sysadmin'); SELECT physical_name FROM sys.master_files";
                using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
                {
                    await reader.ReadAsync(token).ConfigureAwait(false);
                    if (reader.IsDBNull(0) || reader.GetInt32(0) != 1) throw new InvalidOperationException("Bu sürümde güvenilir dosya sahipliği ve bağlantı görünürlüğü için Attach/Detach sysadmin hesabı gerektirir; yetki artırımı yapılmaz.");
                    await reader.NextResultAsync(token).ConfigureAwait(false);
                    while (await reader.ReadAsync(token).ConfigureAwait(false))
                    {
                        string occupied = reader.GetString(0);
                        if (files.Any(f => String.Equals(ServerFilePaths.Normalize(f.Path), ServerFilePaths.Normalize(occupied), StringComparison.OrdinalIgnoreCase))) throw new IOException("Dosya bağlı bir veritabanı tarafından kullanılıyor: " + occupied);
                    }
                }
            }
        }
        private static async Task<List<DatabaseFile>> ReadManifestAsync(SqlConnection connection, string mdf, CancellationToken token)
        {
            using (var command = connection.CreateCommand())
            {
                // Read-only metadata probe; fail closed if the server does not support it.
                command.CommandText = "DBCC CHECKPRIMARYFILE (@file,3) WITH NO_INFOMSGS";
                command.Parameters.Add("@file", SqlDbType.NVarChar, 4000).Value = mdf;
                var result = new List<DatabaseFile>();
                using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
                    while (await reader.ReadAsync(token).ConfigureAwait(false))
                        result.Add(new DatabaseFile { Path = reader.GetString(3).TrimEnd(), LogicalName = reader.GetString(2).TrimEnd(), Kind = (reader.GetInt32(0) & 64) != 0 ? DatabaseFileKind.LDF : (Convert.ToInt32(reader.GetValue(1)) == 1 ? DatabaseFileKind.MDF : DatabaseFileKind.NDF) });
                if (result.Count == 0) throw new IOException("MDF dosya listesi okunamadı; eksik dosyayla attach denenmedi.");
                return result;
            }
        }
        private static void ValidateManifest(AttachRequest request, IList<DatabaseFile> manifest)
        {
            var expected = manifest.Where(f => !request.RebuildLog || f.Kind != DatabaseFileKind.LDF).ToList();
            if (expected.Where(f => f.Kind != DatabaseFileKind.MDF).GroupBy(f => f.Kind + ":" + Path.GetFileName(f.Path), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1)) throw new IOException("Aynı adlı ikincil/log dosyaları güvenilir eşleştirilemiyor; bu dosya düzeni desteklenmiyor.");
            if (expected.Count != request.Files.Count) throw new IOException("MDF içindeki dosya sayısı seçilenlerle eşleşmiyor. Tüm NDF ve (standart attach için) tüm LDF dosyalarını ekleyin. Eksik dosyaların özgün yerden açılması engellendi.");
            foreach (var file in expected)
            {
                if (file.Kind == DatabaseFileKind.MDF) continue;
                if (request.Files.Count(f => f.Kind == file.Kind && String.Equals(Path.GetFileName(f.Path), Path.GetFileName(file.Path), StringComparison.OrdinalIgnoreCase)) != 1)
                    throw new IOException("MDF içindeki dosya eşleştirilemedi: " + file.Path + ". İkincil/log dosyalarının özgün dosya adlarını kullanın.");
            }
        }
        private static async Task<bool> ServerFileExistsAsync(SqlConnection connection, string path, CancellationToken token)
        {
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "EXEC master.dbo.xp_fileexist @path"; command.Parameters.Add("@path", SqlDbType.NVarChar, 4000).Value = path;
                using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false)) { return await reader.ReadAsync(token).ConfigureAwait(false) && Convert.ToInt32(reader.GetValue(0)) != 0; }
            }
        }
        public static string DescribeError(Exception error)
        {
            var sql = error as SqlException;
            if (sql == null) return error.Message;
            return "SQL Server hizmet hesabının ve Windows Authentication kullanılıyorsa bağlanan Windows hesabının dosya erişimini, dosya bütünlüğünü ve sürüm uyumluluğunu kontrol edin. İzinler otomatik değiştirilmedi.\r\n" + String.Join("\r\n", sql.Errors.Cast<SqlError>().Select(e => "SQL hata " + e.Number + " (durum " + e.State + ", satır " + e.LineNumber + "): " + e.Message));
        }
        private static bool IsUncertain(Exception error)
        {
            var sql = error as SqlException;
            return error is OperationCanceledException || error is TimeoutException || (sql != null && (sql.Class >= 20 || new[] { -2, 0, 64, 233, 10053, 10054, 10060 }.Contains(sql.Number)));
        }
        private static bool SamePath(string a, string b) { return String.Equals(ServerFilePaths.Normalize(a), ServerFilePaths.Normalize(b), StringComparison.OrdinalIgnoreCase); }
    }
}
