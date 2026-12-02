using System;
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
    public sealed partial class BackupRestoreService
    {
        private readonly Func<SqlCommand, CancellationToken, Task> execute;
        public bool IsBusy { get { return ManagementOperationGate.IsBusy; } }
        public BackupRestoreService(Func<SqlCommand, CancellationToken, Task> executor = null)
        { execute = executor ?? (async (command, token) => { await command.ExecuteNonQueryAsync(token).ConfigureAwait(false); }); }
        private Task<BackupRestoreResult> Start(Func<Task<BackupRestoreResult>> operation)
        { var lease = ManagementOperationGate.Enter(); return Task.Run(async () => { using (lease) return await operation().ConfigureAwait(false); }); }

        private static void AttachMessages(SqlConnection connection, BackupRestoreResult result, IProgress<ManagementProgress> progress)
        {
            connection.InfoMessage += (sender, e) =>
            {
                foreach (SqlError message in e.Errors)
                {
                    lock (result) if ((result.Operation.Detail?.Length ?? 0) < 1048576) result.Operation.Detail += "\r\nSQL " + message.Number + ": " + message.Message;
                    progress?.Report(new ManagementProgress { Message = message.Message, PercentComplete = BackupSql.StatsPercentage(message.Number, message.Message) });
                }
            };
        }
        public Task<BackupRestoreResult> BackupAsync(ConnectionOptions options, BackupRequest request, IProgress<ManagementProgress> progress, CancellationToken token)
        {
            var frozen = new BackupRequest { Database = request.Database, Path = ServerFilePaths.Normalize(request.Path), CopyOnly = request.CopyOnly, Checksum = request.Checksum, Compression = request.Compression, VerifyAfter = request.VerifyAfter, AppendApproved = request.AppendApproved, UnknownFileStateApproved = request.UnknownFileStateApproved, Confirmed = request.Confirmed };
            return Start(async () =>
            {
                var watch = Stopwatch.StartNew(); var result = new BackupRestoreResult { Path = frozen.Path, Marker = "TpSqlManager full " + Guid.NewGuid().ToString("N") }; result.Operation.Database = frozen.Database;
                try
                {
                    if (!frozen.Confirmed) throw new InvalidOperationException("Yedekleme onayı verilmedi.");
                    string sql = BackupSql.Backup(frozen, result.Marker);
                    var info = await new SqlConnectionService().TestAsync(options, token).ConfigureAwait(false);
                    if (frozen.Compression && !BackupSql.CanCompress(info)) throw new NotSupportedException("Bu SQL Server sürümü/edisyonunda yedek sıkıştırma desteklenmiyor.");
                    var database = await new AttachDetachService().InspectAsync(options, frozen.Database, token).ConfigureAwait(false);
                    if (database == null || database.State != "ONLINE") throw new InvalidOperationException("Yedeklenecek veritabanı ONLINE değil veya görünmüyor.");
                    var presence = await ProbeFileAsync(options, info, frozen.Path, token).ConfigureAwait(false);
                    if (presence == FilePresence.Exists && !frozen.AppendApproved) throw new IOException("Hedef dosya mevcut. Yeni dosya adı seçin; mevcut medyaya set eklemek ayrı onay ister. INIT/FORMAT uygulanmadı.");
                    if (presence == FilePresence.Unknown && !frozen.UnknownFileStateApproved) throw new IOException("Dosyanın varlığı doğrulanamadı. Sunucu yolunu kontrol edin ve belirsiz dosya durumu için açık onay verin.");
                    if (presence == FilePresence.Missing && ServerFilePaths.CanInspectOnClient(info.IsLocal, frozen.Path))
                    {
                        using (var reservation = new FileStream(frozen.Path, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { }
                        result.Operation.Detail += "\r\nYeni hedef dosya CreateNew ile ayrıldı; mevcut dosya üzerine yazılmadı.";
                    }
                    using (var connection = await OpenAsync(options, token).ConfigureAwait(false))
                    using (var command = connection.CreateCommand())
                    {
                        AttachMessages(connection, result, progress); command.CommandText = sql; command.CommandTimeout = 0;
                        token.ThrowIfCancellationRequested(); progress?.Report(new ManagementProgress { Message = "SQL Server tam yedekleme işlemi…" }); result.Operation.Dispatched = true;
                        await execute(command, token).ConfigureAwait(false); result.BackupCompleted = true;
                    }
                    await VerifyBackupOutcomeAsync(options, result, frozen.VerifyAfter, progress, token).ConfigureAwait(false);
                }
                catch (Exception error)
                {
                    result.Operation.ErrorNumber = (error as SqlException)?.Number;
                    result.Operation.Detail += "\r\n" + AttachDetachService.DescribeError(error); result.CancelRequested = token.IsCancellationRequested;
                    result.Operation.UncertainCommandOutcome = IsUncertain(error) || token.IsCancellationRequested;
                    if (result.Operation.Dispatched) await VerifyBackupOutcomeAsync(options, result, true, progress).ConfigureAwait(false);
                    else result.Operation.Status = error is OperationCanceledException ? ManagementStatus.Cancelled : ManagementStatus.Failed;
                }
                result.CancelRequested |= token.IsCancellationRequested; result.Operation.Duration = watch.Elapsed;
                if (result.CancelRequested) result.Operation.Detail += "\r\nİptal talebi alındı; sonuç sunucuda görülen durumdan ayrı değerlendirilmiştir.";
                if (ServerFilePaths.CanInspectOnClient((await SafeLocalAsync(options).ConfigureAwait(false)), result.Path)) { try { result.FileSize = new FileInfo(result.Path).Length; } catch (Exception) { } }
                result.Operation.Detail += "\r\nBAK: " + result.Path + (result.FileSize.HasValue ? " • " + result.FileSize + " bayt" : " • istemciden boyut doğrulanamadı") + "\r\nOluşmuş/kısmi dosyalar otomatik silinmez. VERIFYONLY gerçek restore veya DBCC CHECKDB yerine geçmez.";
                result.Operation.Duration = watch.Elapsed;
                return result;
            });
        }
        private static async Task<bool> SafeLocalAsync(ConnectionOptions options)
        { try { return (await new SqlConnectionService().TestAsync(options, CancellationToken.None).ConfigureAwait(false)).IsLocal; } catch (Exception) { return false; } }

        public async Task<BackupRestoreResult> VerifyBackupOutcomeAsync(ConnectionOptions options, BackupRestoreResult result, bool verifyMedia, IProgress<ManagementProgress> progress = null, CancellationToken verificationToken = default(CancellationToken))
        {
            result.Operation.Verified = false;
            if (verifyMedia) result.VerificationStatus = null;
            try
            {
                var media = await ReadMediaAsync(options, result.Path, CancellationToken.None).ConfigureAwait(false);
                result.Set = media.Sets.SingleOrDefault(s => s.Name == result.Marker && s.Database == result.Operation.Database && s.Type == 1 && s.Finished.HasValue);
                if (result.Set == null) { result.Operation.Status = result.Operation.UncertainCommandOutcome ? ManagementStatus.Unknown : ManagementStatus.Failed; result.Operation.Detail += "\r\nBu işlem işaretine ait tamamlanmış backup set bulunamadı. Otomatik tekrar yok."; return result; }
                if (verifyMedia)
                {
                    try
                    {
                        progress?.Report(new ManagementProgress { Message = "Yedek medyası VERIFYONLY ile doğrulanıyor…" });
                        await VerifyOnlyAsync(options, result.Path, result.Set.Position, progress, verificationToken).ConfigureAwait(false); result.VerificationStatus = ManagementStatus.Succeeded;
                    }
                    catch (Exception error) { result.Operation.ErrorNumber = (error as SqlException)?.Number; result.VerificationStatus = IsUncertain(error) ? ManagementStatus.Unknown : ManagementStatus.Failed; result.Operation.Detail += "\r\nVERIFYONLY: " + AttachDetachService.DescribeError(error); }
                }
                if (!result.BackupCompleted && result.VerificationStatus != ManagementStatus.Succeeded) { result.Operation.Status = ManagementStatus.Unknown; result.Operation.Detail += "\r\nYedek seti görüldü fakat yanıt kaybı sonrası tam sonuç ispatlanamadı."; }
                else { result.Operation.Status = ManagementStatus.Succeeded; result.Operation.Verified = true; result.BackupCompleted = true; }
                result.Operation.Detail += "\r\nYedek sonucu: " + (result.BackupCompleted ? "Başarılı" : "Belirsiz") + "; VERIFYONLY: " + BackupSql.StatusLabel(result.VerificationStatus) + "; FILE = " + result.Set.Position;
            }
            catch (Exception error) { result.Operation.Status = ManagementStatus.Unknown; result.Operation.Verified = false; if (verifyMedia) result.VerificationStatus = ManagementStatus.Unknown; result.Operation.Detail += "\r\nYedek sonucu doğrulanamadı; BELİRSİZ, otomatik tekrar yok. " + AttachDetachService.DescribeError(error); }
            return result;
        }

        public async Task<DetachInfo> PreflightRestoreAsync(ConnectionOptions options, RestoreRequest request, bool requireNoConnections, CancellationToken token)
        {
            BackupSql.Restore(request);
            if (!request.Confirmed) throw new InvalidOperationException("Restore onayı verilmedi.");
            var server = await new SqlConnectionService().TestAsync(options, token).ConfigureAwait(false);
            var media = await ReadMediaAsync(options, request.Path, token).ConfigureAwait(false);
            var set = media.Sets.SingleOrDefault(s => s.Position == request.Set.Position);
            if (!BackupSql.SameSet(set, request.Set) || set.Type != 1 || set.Damaged) throw new IOException("Seçilen backup set değişti, eksik veya desteklenmiyor. Bilgileri yeniden okuyun.");
            if (!BackupSql.CanRestoreVersion(set, server)) throw new NotSupportedException("Kaynak SQL Server sürümü hedef sürümden yeni veya sürüm bilgisi okunamadı.");
            var files = await ReadFilesAsync(options, request.Path, set.Position, token).ConfigureAwait(false);
            if (request.Files.Any(f => SamePath(f.TargetPath, request.Path))) throw new IOException("Restore hedefi kaynak BAK dosyası olamaz.");
            if (files.Count != request.Files.Count || !files.All(f => request.Files.Any(m => m.LogicalName == f.LogicalName && m.Type == f.Type && m.FileId == f.FileId && m.Size == f.Size)) || files.Any(f => !f.Present || (f.Type != "D" && f.Type != "L"))) throw new IOException("Logical dosya eşleştirmeleri yedekle eşleşmiyor veya özel dosya türü var. Yeniden okuyun.");
            var existing = await new AttachDetachService().InspectAsync(options, request.Database, token).ConfigureAwait(false);
            if (existing != null)
            {
                if (!request.Overwrite) throw new InvalidOperationException("Aynı adlı veritabanı mevcut; yeni ad seçin veya ayrı üzerine restore onayını kullanın.");
                if (existing.DatabaseId <= 4) throw new InvalidOperationException("Sistem veritabanının üzerine restore engellendi.");
                if (existing.RecoveryModel != "SIMPLE") throw new NotSupportedException("FULL/BULK_LOGGED hedefte tail-log yedeği gerekebilir. Bu sürüm tail-log almaz veya gereksinimini atlamaz; üzerine restore engellendi. Yeni veritabanına restore edin veya DBA ile planlayın.");
                if (requireNoConnections && existing.Connections.Count > 0) throw new InvalidOperationException("Aktif bağlantılar var. Oturumlar zorla kapatılmadı; açık transaction'lara müdahale edilmedi.");
            }
            else if (request.Overwrite) throw new InvalidOperationException("Üzerine restore seçili fakat hedef veritabanı artık mevcut değil; bilgileri yenileyin.");
            using (var connection = await OpenAsync(options, token).ConfigureAwait(false))
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT database_id,physical_name FROM sys.master_files";
                var ownership = new System.Collections.Generic.List<System.Tuple<int, string>>();
                using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
                    while (await reader.ReadAsync(token).ConfigureAwait(false)) ownership.Add(Tuple.Create(reader.GetInt32(0), reader.GetString(1)));
                foreach (var file in request.Files)
                {
                    var owners = ownership.Where(o => SamePath(o.Item2, file.TargetPath)).ToList();
                    if (owners.Any(o => existing == null || o.Item1 != existing.DatabaseId)) throw new IOException("Hedef dosya başka bir bağlı veritabanına ait: " + file.TargetPath);
                    if (owners.Count == 0)
                    {
                        var presence = await ProbeFileAsync(options, server, file.TargetPath, token).ConfigureAwait(false);
                        if (presence == FilePresence.Exists) throw new IOException("Bağımsız mevcut hedef dosyanın üzerine yazılmaz: " + file.TargetPath);
                        if (presence == FilePresence.Unknown && !request.UnknownFileStateApproved) throw new IOException("Hedef dosyanın yokluğu doğrulanamadı. Hedefleri sunucuda bağımsız doğrulayın ve ayrı onay verin: " + file.TargetPath);
                    }
                }
            }
            if (server.IsLocal)
            {
                foreach (var group in request.Files.GroupBy(f => Path.GetPathRoot(f.TargetPath), StringComparer.OrdinalIgnoreCase))
                {
                    long required = group.Sum(f => f.Size); string folder = Path.GetDirectoryName(group.First().TargetPath);
                    if (group.Any(f => !Directory.Exists(Path.GetDirectoryName(f.TargetPath)))) throw new IOException("Yerel hedef klasörler önceden oluşturulmalı ve erişilebilir olmalıdır.");
                    if (required < 0 || FileCopyService.AvailableBytes(folder) < (ulong)required) throw new IOException("Yerel hedefte yeterli boş disk alanı yok.");
                }
            }
            return existing;
        }
        public Task<BackupRestoreResult> RestoreAsync(ConnectionOptions options, RestoreRequest request, IProgress<ManagementProgress> progress, CancellationToken token)
        {
            var frozen = new RestoreRequest { Database = request.Database, Path = request.Path, Set = request.Set, Overwrite = request.Overwrite, TypedDatabaseName = request.TypedDatabaseName, DataLossApproved = request.DataLossApproved, Confirmed = request.Confirmed, UnknownFileStateApproved = request.UnknownFileStateApproved, Files = request.Files.Select(f => new RestoreFileMap { LogicalName = f.LogicalName, OriginalPath = f.OriginalPath, Type = f.Type, FileId = f.FileId, Size = f.Size, Present = f.Present, TargetPath = f.TargetPath }).ToList() };
            return Start(async () =>
            {
                var watch = Stopwatch.StartNew(); var result = new BackupRestoreResult { Path = frozen.Path, Set = frozen.Set }; result.Operation.Database = frozen.Database;
                result.Operation.EffectiveFiles = frozen.Files.Select(f => new DatabaseFile { Path = f.TargetPath, Kind = f.Type == "L" ? DatabaseFileKind.LDF : f.FileId == 1 ? DatabaseFileKind.MDF : DatabaseFileKind.NDF }).ToList();
                try
                {
                    await PreflightRestoreAsync(options, frozen, true, token).ConfigureAwait(false);
                    result.HistoryBefore = await HistoryIdAsync(options, frozen.Database, token).ConfigureAwait(false);
                    using (var connection = await OpenAsync(options, token).ConfigureAwait(false))
                    using (var command = connection.CreateCommand())
                    {
                        AttachMessages(connection, result, progress); command.CommandText = BackupSql.Restore(frozen); command.CommandTimeout = 0;
                        token.ThrowIfCancellationRequested(); progress?.Report(new ManagementProgress { Message = "SQL Server restore işlemi…" }); result.Operation.Dispatched = true;
                        await execute(command, token).ConfigureAwait(false);
                        result.RestoreCommandCompleted = true;
                    }
                    await VerifyRestoreOutcomeAsync(options, result).ConfigureAwait(false);
                }
                catch (Exception error)
                {
                    result.Operation.ErrorNumber = (error as SqlException)?.Number;
                    result.Operation.Detail += "\r\n" + AttachDetachService.DescribeError(error); result.CancelRequested = token.IsCancellationRequested; result.Operation.UncertainCommandOutcome = IsUncertain(error) || token.IsCancellationRequested;
                    if (result.Operation.Dispatched) await VerifyRestoreOutcomeAsync(options, result).ConfigureAwait(false);
                    else result.Operation.Status = error is OperationCanceledException ? ManagementStatus.Cancelled : ManagementStatus.Failed;
                }
                result.CancelRequested |= token.IsCancellationRequested; result.Operation.Duration = watch.Elapsed;
                result.Operation.Detail += "\r\nErişim modu değiştirilmedi. Veritabanı ve dosyalar başarısızlıkta otomatik silinmez. Compatibility Level otomatik değiştirilmez.";
                return result;
            });
        }
        public async Task<BackupRestoreResult> VerifyRestoreOutcomeAsync(ConnectionOptions options, BackupRestoreResult result)
        {
            try
            {
                result.DatabaseInfo = await new AttachDetachService().InspectAsync(options, result.Operation.Database, CancellationToken.None).ConfigureAwait(false);
                bool history;
                using (var connection = await OpenAsync(options, CancellationToken.None).ConfigureAwait(false))
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"SELECT COUNT(*) FROM msdb.dbo.restorehistory r JOIN msdb.dbo.backupset b ON b.backup_set_id=r.backup_set_id WHERE r.destination_database_name=@name AND r.restore_history_id>@before AND r.restore_history_id=(SELECT MAX(restore_history_id) FROM msdb.dbo.restorehistory WHERE destination_database_name=@name) AND r.restore_type='D' AND b.position=@position AND ((@guid IS NOT NULL AND b.backup_set_uuid=@guid) OR (@guid IS NULL AND b.database_name=@source AND b.backup_start_date=@started AND b.backup_finish_date=@finished))";
                    command.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = result.Operation.Database; command.Parameters.Add("@before", SqlDbType.BigInt).Value = result.HistoryBefore;
                    command.Parameters.Add("@position", SqlDbType.Int).Value = result.Set.Position; command.Parameters.Add("@guid", SqlDbType.UniqueIdentifier).Value = (object)result.Set.Guid ?? DBNull.Value;
                    command.Parameters.Add("@source", SqlDbType.NVarChar, 128).Value = result.Set.Database; command.Parameters.Add("@started", SqlDbType.DateTime).Value = (object)result.Set.Started ?? DBNull.Value; command.Parameters.Add("@finished", SqlDbType.DateTime).Value = (object)result.Set.Finished ?? DBNull.Value;
                    history = Convert.ToInt32(await command.ExecuteScalarAsync().ConfigureAwait(false)) > 0;
                }
                var db = result.DatabaseInfo;
                bool filesMatch = db != null && db.Files.Count == result.Operation.EffectiveFiles.Count && db.Files.All(f => result.Operation.EffectiveFiles.Any(e => SamePath(f.Path, e.Path)));
                if (db != null && db.State == "ONLINE" && history && filesMatch && (result.RestoreCommandCompleted || result.Operation.UncertainCommandOutcome))
                {
                    result.Operation.Status = ManagementStatus.Succeeded; result.Operation.Verified = true;
                    result.Operation.Database = db.Database;
                    result.Operation.Detail += "\r\nRestore doğrulandı: ONLINE, yeni restore geçmişi ve hedef dosyalar eşleşiyor. Compatibility Level: " + db.CompatibilityLevel + ". İsteğe bağlı DBCC CHECKDB önerilir.";
                }
                else
                {
                    result.Operation.Status = result.Operation.UncertainCommandOutcome ? ManagementStatus.Unknown : ManagementStatus.Failed; result.Operation.Verified = false;
                    result.Operation.Detail += "\r\nKullanıma hazır olarak doğrulanamadı. Durum: " + (db?.State ?? "Veritabanı yok") + ", yeni restore kaydı: " + history + ", dosyalar eşleşiyor: " + filesMatch + ". Otomatik tekrar yok.";
                }
            }
            catch (Exception error) { result.Operation.Status = ManagementStatus.Unknown; result.Operation.Verified = false; result.Operation.Detail += "\r\nRestore sonucu BELİRSİZ; doğrulama başarısız. Otomatik tekrar yok. " + AttachDetachService.DescribeError(error); }
            return result;
        }
    }
}
