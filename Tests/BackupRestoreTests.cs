using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TpSqlManager.Forms;
using TpSqlManager.Helpers;
using TpSqlManager.Models;
using TpSqlManager.Services;

internal static class BackupRestoreTests
{
    private static int passed, failed;
    private static string root;
    private static ConnectionOptions options;
    private static readonly HashSet<string> databases = new HashSet<string>(StringComparer.OrdinalIgnoreCase), files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static void Assert(bool condition, string message = "Doğrulama başarısız") { if (!condition) throw new Exception(message); }
    private static void Check(string label, Action test) { try { test(); passed++; Console.WriteLine("PASS TASK04 " + label); } catch (Exception error) { failed++; Console.WriteLine("FAIL TASK04 " + label + ": " + error); } }
    private static T Wait<T>(Task<T> task) { return task.GetAwaiter().GetResult(); }
    private static void Wait(Task task) { task.GetAwaiter().GetResult(); }
    private static string Name(string label) { string value = "TpSqlManager_Test_" + label + "_" + Guid.NewGuid().ToString("N"); databases.Add(value); File.AppendAllLines(Path.Combine(root, "owned-databases.txt"), new[] { value }); return value; }
    private static string FilePath(string label) { string path = Path.Combine(root, label); Track(path); return path; }
    private static void Track(string path) { path = Path.GetFullPath(path); Assert(path.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)); if (files.Add(path)) File.AppendAllLines(Path.Combine(root, "owned-files.txt"), new[] { path }); }
    private static void Sql(string database, string text)
    { using (var connection = new SqlConnection(options.BuildConnectionString(database))) { connection.Open(); using (var command = connection.CreateCommand()) { command.CommandText = text; command.CommandTimeout = 30; command.ExecuteNonQuery(); } } }
    private static object Scalar(string database, string text)
    { using (var connection = new SqlConnection(options.BuildConnectionString(database))) { connection.Open(); using (var command = connection.CreateCommand()) { command.CommandText = text; return command.ExecuteScalar(); } } }
    private static string Hash(string path) { using (var input = File.OpenRead(path)) using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(input)); }
    private static string Create(string label, bool multiple = false, bool simple = true)
    {
        string database = Name(label), directory = Path.Combine(root, label + " Türkçe boş ' " + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(directory);
        var data = new List<string>(); var log = new List<string>();
        for (int i = 0; i < (multiple ? 2 : 1); i++)
        {
            string mdf = Path.Combine(directory, "veri " + i + (i == 0 ? ".mdf" : ".ndf")), ldf = Path.Combine(directory, "log " + i + ".ldf"); Track(mdf); Track(ldf);
            data.Add("(NAME=N'data" + i + "',FILENAME=" + ServerFilePaths.Literal(mdf) + ",SIZE=8MB)"); log.Add("(NAME=N'log" + i + "',FILENAME=" + ServerFilePaths.Literal(ldf) + ",SIZE=8MB)");
        }
        Sql("master", "CREATE DATABASE " + SqlNames.Quote(database) + " ON PRIMARY " + String.Join(",", data) + " LOG ON " + String.Join(",", log));
        Sql("master", "ALTER DATABASE " + SqlNames.Quote(database) + " SET RECOVERY " + (simple ? "SIMPLE" : "FULL"));
        Sql(database, "CREATE TABLE dbo.Probe(Id int PRIMARY KEY,Note nvarchar(100)); INSERT dbo.Probe VALUES(1,N'Birinci İıŞşĞğÜüÖöÇç');"); return database;
    }
    private static BackupRequest BackupRequest(string db, string path) { return new BackupRequest { Database = db, Path = path, Confirmed = true }; }
    private static RestoreRequest RestoreRequest(BackupRestoreService service, string path, BackupSetInfo set, string database, string label)
    {
        string directory = Path.Combine(root, label); Directory.CreateDirectory(directory);
        var maps = BackupSql.MapFiles(Wait(service.ReadFilesAsync(options, path, set.Position, CancellationToken.None)), database, new ServerDirectories(), directory); foreach (var map in maps) Track(map.TargetPath);
        return new RestoreRequest { Path = path, Database = database, Set = set, Files = maps, Confirmed = true };
    }
    private static void Success(BackupRestoreResult result) { Assert(result.Operation.Status == ManagementStatus.Succeeded && result.Operation.Verified, result.Operation.Status + ": " + result.Operation.Detail); }
    private static void Rejected(BackupRestoreResult result) { Assert(result.Operation.Status == ManagementStatus.Failed && !result.Operation.Dispatched, result.Operation.Status + ": " + result.Operation.Detail); }
    private sealed class InlineProgress : IProgress<ManagementProgress> { internal Action<ManagementProgress> Callback; public void Report(ManagementProgress value) { Callback?.Invoke(value); } }

    internal static bool Run(string server)
    {
        Check("27 güvenli SQL, varsayılanlar ve 35 sıkıştırma sürüm/edisyon matrisi", () =>
        {
            Assert(!BackupSql.CanCompress(new ServerInfo { Version = "15.0.2000.5", Edition = "Express Edition" }));
            Assert(BackupSql.CanCompress(new ServerInfo { Version = "10.50.0.0", Edition = "Standard Edition" }));
            Assert(!BackupSql.CanCompress(new ServerInfo { Version = "10.0.0.0", Edition = "Standard Edition" }));
            Assert(BackupSql.CanCompress(new ServerInfo { Version = "16.0.0.0", Edition = "Developer Edition" }));
            Assert(!BackupSql.CanCompress(new ServerInfo { Version = "15.0.0.0", Edition = "Web Edition" }));
            var request = new BackupRequest { Database = "TpSqlManager_Test_Özel ]; DROP DATABASE t;--", Path = @"C:\Türkçe ' klasör\x.bak" };
            string sql = BackupSql.Backup(request, "safe' marker"); Assert(sql.Contains("[TpSqlManager_Test_Özel ]]; DROP DATABASE t;--]") && sql.Contains("Türkçe '' klasör") && sql.Contains("COPY_ONLY") && sql.Contains("CHECKSUM") && sql.Contains("NOINIT") && sql.Contains("NOFORMAT") && !sql.Contains(", COMPRESSION"));
            Assert(BackupSql.SuggestedFileName("Db", new DateTime(2026,12,2,12,34,56)) == "Db_20261202_123456.bak");
            Assert(!BackupSql.CanRestoreVersion(new BackupSetInfo{VersionMajor=16},new ServerInfo{Version="15.0.2000.5"}));Assert(BackupSql.CanRestoreVersion(new BackupSetInfo{VersionMajor=10,VersionMinor=50},new ServerInfo{Version="15.0.2000.5"}));
        });
        Check("HEADERONLY kolon adları, eksik opsiyonel kolonlar, backup türleri", () =>
        {
            var table = new DataTable(); table.Columns.Add("DatabaseName"); table.Columns.Add("Position", typeof(short)); table.Columns.Add("ExtraFutureColumn"); table.Columns.Add("BackupType", typeof(int));
            var row = table.Rows.Add("test", (short)3, "extra", 5); var header = BackupSql.ReadHeader(row); Assert(header.Position == 3 && header.Type == 5 && header.TypeDescription.Contains("Differential") && !header.Guid.HasValue);
            row["BackupType"] = 2; Assert(BackupSql.ReadHeader(row).TypeDescription.Contains("Transaction log"));
        });
        Check("28 gerçek mesaj numarasıyla yüzde çözümleme; 34 uzak yollar", () =>
        {
            Assert(BackupSql.StatsPercentage(3211, "5 percent processed.") == 5 && BackupSql.StatsPercentage(3211, "Yüzde 25 işlendi.") == 25 && BackupSql.StatsPercentage(4035, "100 pages") == null);
            Assert(ServerFilePaths.Normalize(@"C:\") == @"C:\" && !ServerFilePaths.CanInspectOnClient(false, @"C:\sql\x.bak") && ServerFilePaths.CanInspectOnClient(false, @"\\server\share\x.bak"));
        });
        if (server == null) { Console.WriteLine("SKIP TASK04 Gerçek SQL: sunucu yok."); return failed == 0; }
        options = new ConnectionOptions { Server = server, Timeout = 5 }; SynchronizationContext.SetSynchronizationContext(null);
        root = Path.GetFullPath(Path.Combine("TestResults", "SqlAccess03", "task04-" + Guid.NewGuid().ToString("N"))); Directory.CreateDirectory(root);
        try
        {
            var service = new BackupRestoreService(); string source = Create("BackupSource", true); string bak = FilePath("Tam yedek ' Türkçe.bak"); BackupRestoreResult first = null;
            var progressValues = new List<ManagementProgress>(); var progress = new InlineProgress { Callback = p => progressValues.Add(p) };
            Check("01-06 tam/COPY_ONLY/CHECKSUM/VERIFYONLY/HEADERONLY/FILELISTONLY", () =>
            {
                first = Wait(service.BackupAsync(options, BackupRequest(source, bak), progress, CancellationToken.None)); Success(first); Assert(first.BackupCompleted && first.VerificationStatus == ManagementStatus.Succeeded && File.Exists(bak));
                var media = Wait(service.ReadMediaAsync(options, bak, CancellationToken.None)); Assert(media.Sets.Count == 1 && media.Sets[0].Position == 1 && media.Sets[0].CopyOnly && media.Sets[0].Checksums);
                var list = Wait(service.ReadFilesAsync(options, bak, 1, CancellationToken.None)); Assert(list.Count == 4 && list.Count(f => f.Type == "L") == 2 && list.All(f => f.Size > 0));
            });
            if (first == null || !first.BackupCompleted) throw new Exception("Temel yedek fixture kurulamadı.");
            Check("07-11 yeni ad/farklı klasör WITH MOVE; çoklu veri/log ve veri eşliği", () =>
            {
                string name = Name("Restored"); var request = RestoreRequest(service, bak, first.Set, name, "Farklı hedef Türkçe ' klasör"); var r = Wait(service.RestoreAsync(options, request, progress, CancellationToken.None)); Success(r);
                Assert(r.DatabaseInfo.State == "ONLINE" && r.DatabaseInfo.Files.Count == 4 && r.DatabaseInfo.CompatibilityLevel > 0 && (string)Scalar(name, "SELECT Note FROM dbo.Probe WHERE Id=1") == (string)Scalar(source, "SELECT Note FROM dbo.Probe WHERE Id=1"));
                Assert(r.DatabaseInfo.Files.All(f => request.Files.Any(m => ServerFilePaths.Normalize(f.Path) == ServerFilePaths.Normalize(m.TargetPath))));
            });
            BackupRestoreResult second = null;
            Check("12 çoklu backup set: FILE 1 ve FILE 2 doğru seçilir", () =>
            {
                Sql(source, "UPDATE dbo.Probe SET Note=N'İkinci sürüm' WHERE Id=1;"); var request = BackupRequest(source, bak); request.AppendApproved = true;
                second = Wait(service.BackupAsync(options, request, null, CancellationToken.None)); Success(second); Assert(second.Set.Position == 2);
                var media = Wait(service.ReadMediaAsync(options, bak, CancellationToken.None)); Assert(media.Sets.Count == 2);
                foreach (var set in media.Sets)
                {
                    string name = Name("Set" + set.Position); var restore = RestoreRequest(service, bak, set, name, "set" + set.Position); Success(Wait(service.RestoreAsync(options, restore, null, CancellationToken.None)));
                    Assert((string)Scalar(name, "SELECT Note FROM dbo.Probe WHERE Id=1") == (set.Position == 1 ? "Birinci İıŞşĞğÜüÖöÇç" : "İkinci sürüm"));
                }
            });
            Check("13 mevcut BAK izinsiz değiştirilmez", () => { string hash = Hash(bak); Rejected(Wait(service.BackupAsync(options, BackupRequest(source, bak), null, CancellationToken.None))); Assert(Hash(bak) == hash); });
            Check("14 olmayan ve 15 bozuk BAK gerçek SQL hatası", () =>
            {
                foreach (string path in new[] { Path.Combine(root,"missing.bak"), FilePath("bozuk.bak") })
                { if (path.EndsWith("bozuk.bak")) File.WriteAllBytes(path, new byte[8192]); bool rejected = false; try { Wait(service.ReadMediaAsync(options, path, CancellationToken.None)); } catch (SqlException e) { rejected = e.Number != 0; } Assert(rejected); }
            });
            Check("16 differential/log tanıma ve restore engeli", () =>
            {
                string baseline = FilePath("base.bak"); var request = BackupRequest(source, baseline); request.CopyOnly = false; Success(Wait(service.BackupAsync(options, request, null, CancellationToken.None)));
                string differential = FilePath("diff.bak"); Sql("master", "BACKUP DATABASE " + SqlNames.Quote(source) + " TO DISK=" + ServerFilePaths.Literal(differential) + " WITH DIFFERENTIAL");
                var set = Wait(service.ReadMediaAsync(options, differential, CancellationToken.None)).Sets.Single(); Assert(set.Type == 5);
                var restore = RestoreRequest(service, differential, set, Name("RejectDiff"), "reject-diff"); Rejected(Wait(service.RestoreAsync(options, restore, null, CancellationToken.None)));
                string fullDb = Create("LogType", simple:false), fullBak = FilePath("log-base.bak"), logBak = FilePath("transaction-log.bak"); var full = BackupRequest(fullDb, fullBak); full.CopyOnly = false; Success(Wait(service.BackupAsync(options, full, null, CancellationToken.None)));
                Sql("master", "BACKUP LOG " + SqlNames.Quote(fullDb) + " TO DISK=" + ServerFilePaths.Literal(logBak)); var log = Wait(service.ReadMediaAsync(options, logBak, CancellationToken.None)).Sets.Single(); Assert(log.Type == 2); var rr = RestoreRequest(service, logBak, log, Name("RejectLog"), "reject-log"); Rejected(Wait(service.RestoreAsync(options, rr, null, CancellationToken.None)));
            });
            Check("Striped medya tanınır ve açıkça reddedilir", () =>
            {
                string a = FilePath("stripe-a.bak"), b = FilePath("stripe-b.bak"); Sql("master", "BACKUP DATABASE " + SqlNames.Quote(source) + " TO DISK=" + ServerFilePaths.Literal(a) + ",DISK=" + ServerFilePaths.Literal(b));
                bool denied = false; try { Wait(service.ReadMediaAsync(options,a,CancellationToken.None)); } catch (NotSupportedException e) { denied = e.Message.Contains("medya"); } Assert(denied);
            });
            string target = Create("OverwriteTarget");
            Check("17 mevcut isim izinsiz; 19 yanlış ad/veri kaybı onayı yok", () =>
            {
                var request = RestoreRequest(service, bak, first.Set, target, "no-overwrite"); Rejected(Wait(service.RestoreAsync(options, request,null,CancellationToken.None)));
                request.Overwrite = true; request.DataLossApproved = true; request.TypedDatabaseName = "wrong"; Rejected(Wait(service.RestoreAsync(options,request,null,CancellationToken.None))); Assert((string)Scalar(target,"SELECT Note FROM dbo.Probe WHERE Id=1") == "Birinci İıŞşĞğÜüÖöÇç");
            });
            Check("18 onaylı SIMPLE mevcut hedef üzerine restore", () =>
            {
                var request = RestoreRequest(service,bak,second.Set,target,"overwrite-target"); request.Overwrite=true; request.DataLossApproved=true; request.TypedDatabaseName=target;
                Success(Wait(service.RestoreAsync(options,request,null,CancellationToken.None))); Assert((string)Scalar(target,"SELECT Note FROM dbo.Probe WHERE Id=1") == "İkinci sürüm");
            });
            Check("Tail-log gerektirebilecek FULL hedefte otomatik atlama yok", () =>
            {
                string fullTarget=Create("FullTarget",simple:false); var request=RestoreRequest(service,bak,first.Set,fullTarget,"tail-log-block"); request.Overwrite=true;request.DataLossApproved=true;request.TypedDatabaseName=fullTarget;
                var r=Wait(service.RestoreAsync(options,request,null,CancellationToken.None));Rejected(r);Assert(r.Operation.Detail.Contains("tail-log"));
            });
            Check("20 başka DB dosyası, 21 tekrar hedef ve 22 sistem DB engeli", () =>
            {
                var sourceInfo=Wait(new AttachDetachService().InspectAsync(options,source,CancellationToken.None));var request=RestoreRequest(service,bak,first.Set,Name("FileOwnerBlock"),"owner-block");request.Files[0].TargetPath=sourceInfo.Files.First(f=>f.Kind==DatabaseFileKind.MDF).Path;Rejected(Wait(service.RestoreAsync(options,request,null,CancellationToken.None)));
                request=RestoreRequest(service,bak,first.Set,Name("DuplicatePath"),"dup-path");request.Files[1].TargetPath=request.Files[0].TargetPath;Rejected(Wait(service.RestoreAsync(options,request,null,CancellationToken.None)));
                request=RestoreRequest(service,bak,first.Set,"master","system-block");request.Overwrite=true;request.TypedDatabaseName="master";request.DataLossApproved=true;Rejected(Wait(service.RestoreAsync(options,request,null,CancellationToken.None)));
            });
            Check("Bağımsız mevcut hedef dosyaya dokunulmaz", () =>
            {
                var request=RestoreRequest(service,bak,first.Set,Name("OrphanBlock"),"orphan-block");File.WriteAllText(request.Files[0].TargetPath,"owned test sentinel");string hash=Hash(request.Files[0].TargetPath);Rejected(Wait(service.RestoreAsync(options,request,null,CancellationToken.None)));Assert(Hash(request.Files[0].TargetPath)==hash);
            });
            Check("23 aktif bağlantı ve 24 açık transaction korunur", () =>
            {
                using(var connection=new SqlConnection(options.BuildConnectionString(target)))
                {
                    connection.Open();var request=RestoreRequest(service,bak,first.Set,target,"active-block");request.Overwrite=true;request.TypedDatabaseName=target;request.DataLossApproved=true;
                    Rejected(Wait(service.RestoreAsync(options,request,null,CancellationToken.None)));
                    using(var command=connection.CreateCommand()){command.CommandText="BEGIN TRAN; SELECT 1;";command.ExecuteNonQuery();Rejected(Wait(service.RestoreAsync(options,request,null,CancellationToken.None)));command.CommandText="SELECT @@TRANCOUNT";Assert(Convert.ToInt32(command.ExecuteScalar())==1);command.CommandText="ROLLBACK";command.ExecuteNonQuery();}
                }
            });
            Check("25 özel DB adı ve 26 Türkçe/tek tırnaklı WITH MOVE", () =>
            {
                string special="TpSqlManager_Test_Özel ]; DROP TABLE x;--_"+Guid.NewGuid().ToString("N");databases.Add(special);var request=RestoreRequest(service,bak,first.Set,special,"Özel Türkçe hedef ' alan");Success(Wait(service.RestoreAsync(options,request,null,CancellationToken.None)));Assert(Convert.ToInt32(Scalar(special,"SELECT COUNT(*) FROM dbo.Probe"))==1);
            });
            Check("28 gerçek Backup/Restore STATS mesajları", () => { Assert(progressValues.Any(p=>p.PercentComplete.HasValue && p.PercentComplete>0 && p.PercentComplete<=100));Assert(progressValues.Any(p=>p.Message.IndexOf("RESTORE",StringComparison.OrdinalIgnoreCase)>=0 || p.Message.IndexOf("BACKUP",StringComparison.OrdinalIgnoreCase)>=0 || p.PercentComplete==100)); });
            Check("29 Backup ve Attach/Detach ortak işlem kilidi", () =>
            {
                bool rejected=false;var gateService=new BackupRestoreService(async(command,token)=>{if(command.CommandText.StartsWith("BACKUP")){try{_ = new AttachDetachService().DetachAsync(options,source,true,null,CancellationToken.None);}catch(InvalidOperationException){rejected=true;}}await command.ExecuteNonQueryAsync(token);});
                Success(Wait(gateService.BackupAsync(options,BackupRequest(source,FilePath("gate.bak")),null,CancellationToken.None)));Assert(rejected);
            });
            Check("30 Backup kayıp yanıt: gerçek set + VERIFYONLY doğrulaması", () =>
            {
                var lost=new BackupRestoreService(async(command,token)=>{await command.ExecuteNonQueryAsync(token);if(command.CommandText.StartsWith("BACKUP"))throw new TimeoutException("Test: backup tamamlandı, yanıt kaybı.");});
                var r=Wait(lost.BackupAsync(options,BackupRequest(source,FilePath("lost-backup.bak")),null,CancellationToken.None));Success(r);Assert(r.VerificationStatus==ManagementStatus.Succeeded && r.Operation.UncertainCommandOutcome);
            });
            Check("30 Restore kayıp yanıt: ONLINE/geçmiş/dosya doğrulaması", () =>
            {
                var lost=new BackupRestoreService(async(command,token)=>{await command.ExecuteNonQueryAsync(token);if(command.CommandText.StartsWith("RESTORE DATABASE"))throw new TimeoutException("Test: restore tamamlandı, yanıt kaybı.");});
                var request=RestoreRequest(service,bak,first.Set,Name("LostRestore"),"lost-restore");var r=Wait(lost.RestoreAsync(options,request,null,CancellationToken.None));Success(r);Assert(r.Operation.UncertainCommandOutcome);
                var unknown=new BackupRestoreService((command,token)=>{throw new TimeoutException("Test: gönderim sonucu bilinmiyor.");});request=RestoreRequest(service,bak,first.Set,Name("UnknownRestore"),"unknown-restore");r=Wait(unknown.RestoreAsync(options,request,null,CancellationToken.None));Assert(r.Operation.Status==ManagementStatus.Unknown && !r.Operation.Verified);
            });
            Check("Backup başarılı / VERIFYONLY başarısız ayrı raporlanır (hata enjeksiyonu)", () =>
            {
                var verificationFailure=new BackupRestoreService(async(command,token)=>{if(command.CommandText.StartsWith("RESTORE VERIFYONLY"))throw new InvalidOperationException("Test: VERIFYONLY hata enjeksiyonu.");await command.ExecuteNonQueryAsync(token);});
                var r=Wait(verificationFailure.BackupAsync(options,BackupRequest(source,FilePath("verify-failure.bak")),null,CancellationToken.None));Assert(r.BackupCompleted && r.Operation.Status==ManagementStatus.Succeeded && r.VerificationStatus==ManagementStatus.Failed);
            });
            Check("İptal talebi sonuçla karıştırılmaz; oluşan dosya korunur", () =>
            {
                using(var cancellation=new CancellationTokenSource())
                {
                    string path=FilePath("cancel.bak");var cancelProgress=new InlineProgress{Callback=p=>{if(p.PercentComplete.HasValue)cancellation.Cancel();}};var r=Wait(service.BackupAsync(options,BackupRequest(source,path),cancelProgress,cancellation.Token));Assert(r.CancelRequested && r.Operation.Dispatched && File.Exists(path));Assert(r.Operation.Status!=ManagementStatus.Cancelled);
                }
            });
            Check("31 başarısız gerçek restore erişim modunu değiştirmez/silmez", () =>
            {
                string broken=FilePath("damaged-payload.bak");File.Copy(bak,broken);using(var file=new FileStream(broken,FileMode.Open,FileAccess.ReadWrite)){file.Position=512*1024;var corrupt=Enumerable.Repeat((byte)0xA5,1024).ToArray();file.Write(corrupt,0,corrupt.Length);}
                string before=Wait(new AttachDetachService().InspectAsync(options,target,CancellationToken.None)).AccessMode;
                var request=RestoreRequest(service,bak,first.Set,target,"failed-restore");request.Path=broken;request.Overwrite=true;request.TypedDatabaseName=target;request.DataLossApproved=true;
                var r=Wait(service.RestoreAsync(options,request,null,CancellationToken.None));Assert(r.Operation.Dispatched && r.Operation.Status!=ManagementStatus.Succeeded,r.Operation.Detail);var after=Wait(new AttachDetachService().InspectAsync(options,target,CancellationToken.None));Assert(after!=null && after.AccessMode==before);
                foreach(var map in request.Files)if(File.Exists(map.TargetPath))Assert(files.Contains(map.TargetPath));
            });
            Check("35 Express gerçek sıkıştırma reddi", () => { var req=BackupRequest(source,FilePath("unsupported-compression.bak"));req.Compression=true;Rejected(Wait(service.BackupAsync(options,req,null,CancellationToken.None))); });
            Check("33 backup bağımsız sorgu oturumunu/transaction'ı etkilemez", () =>
            {
                using(var query=new QueryExecutionService(options,source,Guid.NewGuid()))
                {
                    var started=Wait(query.ExecuteAsync("BEGIN TRAN; UPDATE dbo.Probe SET Note=N'açık işlem' WHERE Id=1;",source,10,100,CancellationToken.None));Assert(started.Status=="Başarılı" && query.TransactionCount==1);int? id=query.SessionId;
                    try{Success(Wait(service.BackupAsync(options,BackupRequest(source,FilePath("independent-session.bak")),null,CancellationToken.None)));var after=Wait(query.ExecuteAsync("SELECT @@TRANCOUNT;",source,10,100,CancellationToken.None));Assert(after.Status=="Başarılı" && (int)after.Tables[0].Rows[0][0]==1 && query.SessionId==id && query.IsValid);}
                    finally{Wait(query.ExecuteAsync("ROLLBACK;",source,10,100,CancellationToken.None));}
                }
            });
            Check("19,32,33 gerçek formlar, yazılı onay, oturumlar, gezgin ve görseller", () => Ui(service,source));
        }
        catch(Exception error){failed++;Console.WriteLine("FAIL TASK04 ortam/fixture: "+error);}
        finally
        {
            SynchronizationContext.SetSynchronizationContext(null);
            foreach(string database in databases)try{Assert(database.StartsWith("TpSqlManager_Test_",StringComparison.Ordinal));if(Convert.ToInt32(Scalar("master","SELECT COUNT(*) FROM sys.databases WHERE name="+ServerFilePaths.Literal(database)))==1)Sql("master","DROP DATABASE "+SqlNames.Quote(database));}catch(Exception error){failed++;Console.WriteLine("FAIL TASK04 kendi DB temizliği: "+database+": "+error.Message);}
            int deleted=0;foreach(string file in files)try{Assert(Path.GetFullPath(file).StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase));if(File.Exists(file)){File.Delete(file);deleted++;}}catch(Exception error){failed++;Console.WriteLine("FAIL TASK04 kayıtlı dosya temizliği: "+file+": "+error.Message);}
            Console.WriteLine("TASK04 kayıtlı test dosyası temizliği: "+deleted+"; kök: "+root);
        }
        Console.WriteLine("TASK04 SONUÇ: "+passed+" başarılı, "+failed+" başarısız.");return failed==0;
    }
    private static FieldInfo FindField(Type type,string name){while(type!=null){var field=type.GetField(name,BindingFlags.Instance|BindingFlags.NonPublic);if(field!=null)return field;type=type.BaseType;}throw new Exception(name);}
    private static T Field<T>(object instance,string name){return(T)FindField(instance.GetType(),name).GetValue(instance);}
    private static object Call(object instance,string name,params object[] args){return instance.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(instance,args);}
    private static void Pump(Task task){var end=DateTime.UtcNow.AddSeconds(45);while(!task.IsCompleted){Application.DoEvents();Thread.Sleep(10);if(DateTime.UtcNow>end)throw new TimeoutException("UI test");}task.GetAwaiter().GetResult();SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());}
    private static void Until(Func<bool> condition){var end=DateTime.UtcNow.AddSeconds(20);while(!condition()){Application.DoEvents();Thread.Sleep(10);if(DateTime.UtcNow>end)throw new TimeoutException("UI load");}SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());}
    private static void Shot(Form form,string label){form.PerformLayout();Application.DoEvents();using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size));bitmap.Save("TestResults/"+label+".png");}SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());}
    private static void Ui(BackupRestoreService service,string source)
    {
        using(var main=new MainForm(new SettingsService(Path.GetFullPath("TestResults/task04-servers.json"))))
        {
            main.Show();Application.DoEvents();SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());DialogResult answer=DialogResult.No;
            FindField(typeof(MainForm),"ask").SetValue(main,new Func<string,MessageBoxButtons,DialogResult>((text,buttons)=>answer));
            try
            {
                Field<ComboBox>(main,"serverBox").Text=options.Server;Pump((Task)Call(main,"ConnectAsync",false));
                var serverTask=new SqlConnectionService().TestAsync(options,CancellationToken.None);Pump(serverTask);var info=serverTask.Result;
                var databasesTask=new DatabaseService().GetDatabasesAsync(options,CancellationToken.None);Pump(databasesTask);
                Assert(Field<Button>(main,"backupButton").Enabled && Field<Button>(main,"restoreButton").Enabled);
                string path=FilePath("ui-backup.bak");
                var entered=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);var release=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var heldService=new BackupRestoreService(async(command,token)=>{if(command.CommandText.StartsWith("BACKUP")){entered.TrySetResult(true);await release.Task.ConfigureAwait(false);}await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);});
                using(var backup=new BackupForm(options,info,heldService,databasesTask.Result.ToArray(),source))
                {
                    backup.Confirmation=(message,buttons)=>answer;backup.Show(main);Application.DoEvents();Until(()=>!Field<bool>(backup,"loading"));Assert(Field<Label>(backup,"sizeLabel").Text.Contains("MiB"));Field<TextBox>(backup,"pathBox").Text=path;
                    Assert(Field<CheckBox>(backup,"copyOnlyBox").Checked && Field<CheckBox>(backup,"checksumBox").Checked && !Field<CheckBox>(backup,"compressionBox").Enabled);
                    Pump((Task)Call(backup,"BackupAsync"));Assert(!File.Exists(path));
                    Shot(backup,"task04-backup-options");answer=DialogResult.Yes;var operation=(Task)Call(backup,"BackupAsync");
                    try{Until(()=>entered.Task.IsCompleted);answer=DialogResult.No;backup.Close();Assert(backup.Visible && Field<bool>(backup,"Running") && heldService.IsBusy);}
                    finally{release.TrySetResult(true);Pump(operation);}
                    answer=DialogResult.Yes;Success(Field<BackupRestoreResult>(backup,"backupResult"));Shot(backup,"task04-backup-result");backup.Close();
                }
                string newDb=Name("UiNew"), folder=Path.Combine(root,"UI yeni hedef");Directory.CreateDirectory(folder);
                Func<ManagementResult,Task> completed=r=>(Task)Call(main,"ManagementCompletedAsync",r);
                using(var restore=new RestoreForm(options,info,service,data=>(Task<bool>)Call(main,"PrepareDatabaseSessionsAsync",data,"RESTORE"),completed,db=>Call(main,"NewQuery","DBCC CHECKDB ("+SqlNames.Quote(db)+") WITH NO_INFOMSGS;",db)))
                {
                    restore.Confirmation=(message,buttons)=>answer;restore.Show(main);Application.DoEvents();SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());Field<TextBox>(restore,"pathBox").Text=path;Pump((Task)Call(restore,"ReadMediaAsync"));
                    Field<TextBox>(restore,"databaseBox").Text=newDb;Field<TextBox>(restore,"folderBox").Text=folder;Call(restore,"ApplyPaths");foreach(var map in Field<System.ComponentModel.BindingList<RestoreFileMap>>(restore,"mappings"))Track(map.TargetPath);
                    Assert(!Field<CheckBox>(restore,"overwriteBox").Checked);Shot(restore,"task04-restore-mappings");Field<TabControl>(restore,"ContentTabs").SelectedIndex=1;Shot(restore,"task04-restore-preview");
                    Pump((Task)Call(restore,"RestoreAsync"));Success(Field<BackupRestoreResult>(restore,"restoreResult"));Assert(((DatabaseInfo)Field<TreeView>(main,"explorer").SelectedNode.Tag).Name==newDb);Shot(restore,"task04-restore-result");
                    int beforeTabs=Field<TabControl>(main,"editorTabs").TabCount;Field<Button>(restore,"checkButton").PerformClick();Assert(Field<TabControl>(main,"editorTabs").TabCount==beforeTabs+1);var checkDoc=(QueryDocument)Field<TabControl>(main,"editorTabs").SelectedTab.Tag;Assert(checkDoc.Editor.Sql.StartsWith("DBCC CHECKDB") && checkDoc.Result==null);restore.Close();
                }
                string target=Create("UiOverwrite"), overwriteFolder=Path.Combine(root,"UI overwrite");Directory.CreateDirectory(overwriteFolder);
                var a=(QueryDocument)Call(main,"NewQuery","BEGIN TRAN; SELECT 1;",target);Pump((Task)Call(main,"ExecuteActiveAsync"));a.Editor.Sql+="\r\n-- Kaydedilmemiş metin";
                var b=(QueryDocument)Call(main,"NewQuery","SELECT 88;",source);Pump((Task)Call(main,"ExecuteActiveAsync"));
                using(var restore=new RestoreForm(options,info,service,data=>(Task<bool>)Call(main,"PrepareDatabaseSessionsAsync",data,"RESTORE"),completed))
                {
                    restore.Confirmation=(message,buttons)=>answer;restore.AskDatabaseName=db=>null;restore.Show(main);Application.DoEvents();SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());Field<TextBox>(restore,"pathBox").Text=path;Pump((Task)Call(restore,"ReadMediaAsync"));Field<TextBox>(restore,"databaseBox").Text=target;Field<TextBox>(restore,"folderBox").Text=overwriteFolder;Call(restore,"ApplyPaths");foreach(var map in Field<System.ComponentModel.BindingList<RestoreFileMap>>(restore,"mappings"))Track(map.TargetPath);Field<CheckBox>(restore,"overwriteBox").Checked=true;
                    Pump((Task)Call(restore,"RestoreAsync"));Assert(!a.Invalidated && a.Execution.TransactionCount==1 && (string)Scalar(target,"SELECT Note FROM dbo.Probe WHERE Id=1")=="Birinci İıŞşĞğÜüÖöÇç");
                    restore.AskDatabaseName=db=>db;answer=DialogResult.No;Pump((Task)Call(restore,"RestoreAsync"));Assert(!a.Invalidated);
                    answer=DialogResult.Yes;Pump((Task)Call(restore,"RestoreAsync"));Success(Field<BackupRestoreResult>(restore,"restoreResult"));Assert(a.Invalidated && a.Dirty && a.Editor.Sql.Contains("Kaydedilmemiş") && !b.Invalidated && b.Execution.IsValid && b.Database==source);restore.Close();
                }
                Pump((Task)Call(main,"ExecuteActiveAsync"));Assert(b.Result.Status=="Başarılı");
                foreach(var size in new[]{new Size(1366,768),new Size(1920,1080)}){main.Size=size;Shot(main,"task04-main-"+size.Width+"x"+size.Height);}
                foreach(TabPage page in Field<TabControl>(main,"editorTabs").TabPages){var doc=(QueryDocument)page.Tag;doc.SavedText=doc.Editor.Sql;}
            }
            finally{FindField(typeof(MainForm),"ask").SetValue(main,new Func<string,MessageBoxButtons,DialogResult>((text,buttons)=>buttons==MessageBoxButtons.YesNoCancel?DialogResult.No:DialogResult.Yes));main.Close();SynchronizationContext.SetSynchronizationContext(null);}
        }
    }
}
