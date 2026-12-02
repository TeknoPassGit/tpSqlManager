using System;
using System.Collections.Generic;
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

internal static class ManagementTests
{
    private static int passed, failed;
    private static ConnectionOptions options;
    private static string root;
    private static readonly HashSet<string> ownedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ownedDatabases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static void Assert(bool condition, string message = "Doğrulama başarısız") { if (!condition) throw new Exception(message); }
    private static void Check(string name, Action test)
    { try { test(); passed++; Console.WriteLine("PASS TASK03 " + name); } catch (Exception error) { failed++; Console.WriteLine("FAIL TASK03 " + name + ": " + error); } }
    private static T Wait<T>(Task<T> task) { return task.GetAwaiter().GetResult(); }
    private static void Success(ManagementResult result) { Assert(result.Status == ManagementStatus.Succeeded && result.Verified, result.Status + ": " + result.Detail); }
    private static void Rejected(ManagementResult result) { Assert(result.Status == ManagementStatus.Failed && !result.Dispatched, result.Status + ": " + result.Detail); }
    private static string Name(string label) { string name = "TpSqlManager_Test_" + label + "_" + Guid.NewGuid().ToString("N"); ownedDatabases.Add(name); if (root != null) File.AppendAllLines(Path.Combine(root, "owned-databases.txt"), new[] { name }); return name; }
    private static void Sql(string database, string sql)
    { using (var connection = new SqlConnection(options.BuildConnectionString(database))) { connection.Open(); using (var command = connection.CreateCommand()) { command.CommandText = sql; command.CommandTimeout = 15; command.ExecuteNonQuery(); } } }
    private static object Scalar(string database, string sql)
    { using (var connection = new SqlConnection(options.BuildConnectionString(database))) { connection.Open(); using (var command = connection.CreateCommand()) { command.CommandText = sql; return command.ExecuteScalar(); } } }
    private static string Hash(string path) { using (var input = File.OpenRead(path)) using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(input)); }
    private static void Track(string file)
    {
        string path = Path.GetFullPath(file);
        Assert(path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase), "Test dosyası kendi kökü dışında: " + path); if (ownedFiles.Add(path)) File.AppendAllLines(Path.Combine(root, "owned-files.txt"), new[] { path });
    }
    private static void TrackCopies(ManagementResult result) { foreach (string path in result.CreatedCopies) Track(path); }
    private sealed class Fixture
    {
        internal string Database;
        internal List<DatabaseFile> Files;
        internal AttachRequest Request(bool copies = false, string name = null, string directory = null)
        { return new AttachRequest { Database = name ?? Database, Files = Files.Select(f => new DatabaseFile { Path = f.Path, Kind = f.Kind }).ToList(), UseCopies = copies, TargetDirectory = directory, Confirmed = true, OriginalFilesApproved = true }; }
    }
    private static Fixture Create(string label, int dataFiles = 1, int logs = 1, bool detach = true)
    {
        string database = Name(label), directory = Path.Combine(root, label + " Türkçe boş ' " + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(directory);
        var files = new List<DatabaseFile>();
        for (int i = 0; i < dataFiles; i++) files.Add(new DatabaseFile { Kind = i == 0 ? DatabaseFileKind.MDF : DatabaseFileKind.NDF, Path = Path.Combine(directory, "veri " + i + (i == 0 ? ".mdf" : ".ndf")) });
        for (int i = 0; i < logs; i++) files.Add(new DatabaseFile { Kind = DatabaseFileKind.LDF, Path = Path.Combine(directory, "log " + i + ".ldf") });
        foreach (var file in files) Track(file.Path);
        string sql = "CREATE DATABASE " + SqlNames.Quote(database) + " ON PRIMARY " + String.Join(",", files.Where(f => f.Kind != DatabaseFileKind.LDF).Select((f, i) => "(NAME=" + ServerFilePaths.Literal("data" + i) + ",FILENAME=" + ServerFilePaths.Literal(f.Path) + ",SIZE=8MB)")) + " LOG ON " + String.Join(",", files.Where(f => f.Kind == DatabaseFileKind.LDF).Select((f, i) => "(NAME=" + ServerFilePaths.Literal("log" + i) + ",FILENAME=" + ServerFilePaths.Literal(f.Path) + ",SIZE=8MB)"));
        Sql("master", sql); Sql(database, "CREATE TABLE dbo.Probe(Id int PRIMARY KEY, Note nvarchar(80)); INSERT dbo.Probe VALUES(1,N'İıŞşĞğÜüÖöÇç');");
        if (detach) Sql("master", "EXEC master.dbo.sp_detach_db @dbname=" + ServerFilePaths.Literal(database) + ",@skipchecks=N'true'");
        return new Fixture { Database = database, Files = files };
    }
    private sealed class InlineProgress : IProgress<ManagementProgress>
    {
        internal Action<ManagementProgress> Callback;
        public void Report(ManagementProgress value) { Callback?.Invoke(value); }
    }
    internal static bool Run(string server)
    {
        Check("29 uzak yol mantığı, UNC, yerel eşleme ve cihaz yolları", () =>
        {
            Assert(!ServerFilePaths.CanInspectOnClient(false, @"C:\Uzak\veri.mdf")); Assert(ServerFilePaths.CanInspectOnClient(false, @"\\sunucu\paylaşım\veri.mdf"));
            Assert(ServerFilePaths.Normalize(@"C:\Veri\..\Veri\dosya.mdf") == @"C:\Veri\dosya.mdf");
            var request = new AttachRequest { TargetDirectory = @"\\server\share\target", Files = new List<DatabaseFile> { new DatabaseFile { Path = @"\\server\share\data.mdf" } } };
            Assert(ServerFilePaths.CanCopy(false, request)); request.Files[0].Path = @"C:\data.mdf"; Assert(!ServerFilePaths.CanCopy(false, request));
            foreach (var path in new[] { @"relative.mdf", @"\\?\C:\data.mdf", @"\\.\PhysicalDrive0" }) { bool denied = false; try { ServerFilePaths.Normalize(path); } catch (ArgumentException) { denied = true; } Assert(denied); }
        });
        Check("20 ad/yol SQL kaçışları; sistem adı ve mükerrer dosya engeli", () =>
        {
            var r = new AttachRequest { Database = "TpSqlManager_Test_x];DROP TABLE t;--", UseCopies = false, Files = new List<DatabaseFile> { new DatabaseFile { Kind = DatabaseFileKind.MDF, Path = @"C:\Veri\a';--.mdf" }, new DatabaseFile { Kind = DatabaseFileKind.LDF, Path = @"C:\Veri\log.ldf" } } };
            string sql = AttachDetachService.AttachSql(r); Assert(sql.Contains("[TpSqlManager_Test_x]];DROP TABLE t;--]") && sql.Contains("a'';--.mdf"));
            r.Files.Add(r.Files[0]); bool denied = false; try { AttachDetachService.Validate(r); } catch (ArgumentException) { denied = true; } Assert(denied);
            foreach (string name in new[] { "master", "MODEL", "msdb", "tempdb", "mssqlsystemresource" }) { denied = false; try { AttachDetachService.DetachSql(name); } catch (ArgumentException) { denied = true; } Assert(denied); }
        });
        if (server == null) { Console.WriteLine("SKIP TASK03 Gerçek SQL entegrasyonu: sunucu yok."); return failed == 0; }
        options = new ConnectionOptions { Server = server, Timeout = 5 }; SynchronizationContext.SetSynchronizationContext(null);
        root = Path.GetFullPath(Path.Combine("TestResults", "SqlAccess03", "task03-" + Guid.NewGuid().ToString("N"))); Directory.CreateDirectory(root);
        try
        {
            var service = new AttachDetachService(); var multi = Create("Multi", 2, 2);
            Check("01-05 standart attach, çoklu NDF/LDF, veri erişimi", () =>
            {
                var r = Wait(service.AttachAsync(options, multi.Request(), null, CancellationToken.None)); Success(r);
                var snapshot = Wait(service.InspectAsync(options, multi.Database, CancellationToken.None)); Assert(snapshot.Files.Count == 4 && snapshot.Files.Count(f => f.Kind == DatabaseFileKind.LDF) == 2);
                Assert((string)Scalar(multi.Database, "SELECT Note FROM dbo.Probe WHERE Id=1") == "İıŞşĞğÜüÖöÇç");
            });
            Check("10 aynı veritabanı adı", () => Rejected(Wait(service.AttachAsync(options, multi.Request(), null, CancellationToken.None))));
            Check("11 bağlı veritabanının dosyası", () => Rejected(Wait(service.AttachAsync(options, multi.Request(name: Name("Occupied")), null, CancellationToken.None))));
            Check("22 aktif bağlantı sonlandırılmadan detach reddi", () =>
            {
                using (var connection = new SqlConnection(options.BuildConnectionString(multi.Database))) { connection.Open(); var r = Wait(service.DetachAsync(options, multi.Database, true, null, CancellationToken.None)); Rejected(r); Assert(connection.State == System.Data.ConnectionState.Open); }
            });
            Check("23 açık transaction değiştirilmeden detach reddi", () =>
            {
                using (var connection = new SqlConnection(options.BuildConnectionString(multi.Database)))
                {
                    connection.Open(); using (var cmd = connection.CreateCommand())
                    { cmd.CommandText = "BEGIN TRAN; UPDATE dbo.Probe SET Note=N'açık' WHERE Id=1"; cmd.ExecuteNonQuery(); Rejected(Wait(service.DetachAsync(options, multi.Database, true, null, CancellationToken.None))); cmd.CommandText = "SELECT @@TRANCOUNT"; Assert(Convert.ToInt32(cmd.ExecuteScalar()) == 1); cmd.CommandText = "ROLLBACK"; cmd.ExecuteNonQuery(); }
                }
            });
            Check("24 onay yok; attach/detach çalıştırılmaz", () =>
            {
                Rejected(Wait(service.DetachAsync(options, multi.Database, false, null, CancellationToken.None)));
                var request = multi.Request(); request.Confirmed = false; Rejected(Wait(service.AttachAsync(options, request, null, CancellationToken.None)));
            });
            Check("21 sistem veritabanlarında detach engeli", () => { foreach (string name in new[] { "master", "model", "msdb", "tempdb" }) Rejected(Wait(service.DetachAsync(options, name, true, null, CancellationToken.None))); });
            Check("04-06 detach ve fiziksel dosyaların korunması", () => { Success(Wait(service.DetachAsync(options, multi.Database, true, null, CancellationToken.None))); Assert(multi.Files.All(f => File.Exists(f.Path))); Success(Wait(service.AttachAsync(options, multi.Request(), null, CancellationToken.None))); Success(Wait(service.DetachAsync(options, multi.Database, true, null, CancellationToken.None))); });
            string copyName = Name("Copy"), copyDirectory = Path.Combine(root, "Kopyalar ' Türkçe");
            var before = multi.Files.ToDictionary(f => f.Path, f => Hash(f.Path));
            Check("07-08 kopya attach, tüm dosyalar ve kaynak SHA-256", () =>
            {
                var r = Wait(service.AttachAsync(options, multi.Request(true, copyName, copyDirectory), null, CancellationToken.None)); TrackCopies(r); Success(r);
                Assert(r.CreatedCopies.Count == 4 && r.EffectiveFiles.All(f => f.Path.StartsWith(copyDirectory, StringComparison.OrdinalIgnoreCase)));
                Assert(multi.Files.All(f => Hash(f.Path) == before[f.Path])); Success(Wait(service.DetachAsync(options, copyName, true, null, CancellationToken.None))); Assert(multi.Files.All(f => Hash(f.Path) == before[f.Path]));
            });
            Check("09 mevcut kopyanın üzerine yazılmaz", () =>
            {
                var hashes = ownedFiles.Where(f => f.StartsWith(copyDirectory, StringComparison.OrdinalIgnoreCase) && File.Exists(f)).ToDictionary(f => f, Hash);
                var r = Wait(service.AttachAsync(options, multi.Request(true, Name("Overwrite"), copyDirectory), null, CancellationToken.None)); Rejected(r); Assert(r.CreatedCopies.Count == 0 && hashes.All(h => Hash(h.Key) == h.Value));
            });
            Check("12 olmayan MDF", () => { var req = multi.Request(); req.Files[0].Path = Path.Combine(root, "missing.mdf"); Rejected(Wait(service.AttachAsync(options, req, null, CancellationToken.None))); });
            Check("13 geçersiz/bozuk MDF ve orijinal SQL hata ayrıntısı", () =>
            {
                string mdf = Path.Combine(root, "bozuk.mdf"), log = Path.Combine(root, "bozuk.ldf"); File.WriteAllBytes(mdf, new byte[8192]); File.WriteAllBytes(log, new byte[8192]); Track(mdf); Track(log);
                var req = multi.Request(name: Name("Corrupt")); req.Files = new List<DatabaseFile> { new DatabaseFile { Path = mdf, Kind = DatabaseFileKind.MDF }, new DatabaseFile { Path = log, Kind = DatabaseFileKind.LDF } };
                var r = Wait(service.AttachAsync(options, req, null, CancellationToken.None)); Rejected(r); Assert(r.Detail.Contains("SQL hata"));
            });
            Check("14 eksik LDF standart attach; otomatik rebuild yok", () =>
            {
                var req = multi.Request(); req.Files.First(f => f.Kind == DatabaseFileKind.LDF).Path = Path.Combine(root, "missing.ldf"); var r = Wait(service.AttachAsync(options, req, null, CancellationToken.None)); Rejected(r);
                req = multi.Request(); req.Files.RemoveAll(f => f.Kind == DatabaseFileKind.LDF); r = Wait(service.AttachAsync(options, req, null, CancellationToken.None)); Rejected(r); Assert(!r.Dispatched);
            });
            Check("17 eksik NDF listesi/dosyası; özgün yerden açma yok", () =>
            {
                var req = multi.Request(); req.Files.RemoveAll(f => f.Kind == DatabaseFileKind.NDF); Rejected(Wait(service.AttachAsync(options, req, null, CancellationToken.None)));
                req = multi.Request(); req.Files.First(f => f.Kind == DatabaseFileKind.NDF).Path = Path.Combine(root, "missing.ndf"); Rejected(Wait(service.AttachAsync(options, req, null, CancellationToken.None)));
            });
            Check("18-20 özel veritabanı adı, Türkçe/boşluk/tek tırnaklı yollar", () =>
            {
                var req = multi.Request(name: "TpSqlManager_Test_Özel ]; DROP TABLE x;--_" + Guid.NewGuid().ToString("N")); ownedDatabases.Add(req.Database);
                var r = Wait(service.AttachAsync(options, req, null, CancellationToken.None)); Success(r); Assert(Convert.ToInt32(Scalar(req.Database, "SELECT COUNT(*) FROM dbo.Probe")) == 1); Success(Wait(service.DetachAsync(options, req.Database, true, null, CancellationToken.None)));
            });
            var clean = Create("Rebuild");
            Check("Rebuild onayı ve mevcut özgün log koruması", () =>
            {
                var req = clean.Request(true, directory: Path.Combine(root, "rebuild-block")); req.Files.RemoveAll(f => f.Kind == DatabaseFileKind.LDF); req.RebuildLog = true;
                Rejected(Wait(service.AttachAsync(options, req, null, CancellationToken.None))); req.RebuildApproved = true; var r = Wait(service.AttachAsync(options, req, null, CancellationToken.None)); Rejected(r); Assert(r.CreatedCopies.Count == 0 && clean.Files.All(f => File.Exists(f.Path)));
            });
            Check("15 temiz test veritabanında kopyadan ATTACH_REBUILD_LOG", () =>
            {
                var log = clean.Files.Single(f => f.Kind == DatabaseFileKind.LDF); string saved = log.Path + ".test-saved"; Track(saved); File.Move(log.Path, saved);
                string hash = Hash(clean.Files[0].Path);
                var req = clean.Request(true, directory: Path.Combine(root, "rebuild-copy")); req.Files.RemoveAll(f => f.Kind == DatabaseFileKind.LDF); req.RebuildLog = true; req.RebuildApproved = true;
                var r = Wait(service.AttachAsync(options, req, null, CancellationToken.None)); TrackCopies(r); Success(r); Assert(Hash(clean.Files[0].Path) == hash && r.EffectiveFiles.Any(f => f.Kind == DatabaseFileKind.LDF)); Assert(Convert.ToInt32(Scalar(clean.Database, "SELECT COUNT(*) FROM dbo.Probe")) == 1);
                // SQL DROP removes only this owned test database, including its server-generated log.
                Sql("master", "DROP DATABASE " + SqlNames.Quote(clean.Database));
            });
            Check("16 yazılamayan MDF ile gerçek log rebuild başarısızlığı", () =>
            {
                var dirty = Create("ReadOnlyFile");
                string log = dirty.Files.Single(f => f.Kind == DatabaseFileKind.LDF).Path; Track(log + ".test-saved"); File.Move(log, log + ".test-saved");
                string readonlyCopy = Path.Combine(root, "readonly-rebuild.mdf"); Track(readonlyCopy); File.Copy(dirty.Files[0].Path, readonlyCopy); File.SetAttributes(readonlyCopy, FileAttributes.ReadOnly);
                try
                {
                    var req = dirty.Request(name: Name("ReadOnlyRebuild")); req.Files = new List<DatabaseFile> { new DatabaseFile { Path = readonlyCopy, Kind = DatabaseFileKind.MDF } }; req.RebuildLog = true; req.RebuildApproved = true;
                    var r = Wait(service.AttachAsync(options, req, null, CancellationToken.None)); Assert(r.Dispatched && r.Status == ManagementStatus.Failed && r.Detail.Contains("SQL hata"), r.Status + ": " + r.Detail);
                }
                finally { if (File.Exists(readonlyCopy)) File.SetAttributes(readonlyCopy, FileAttributes.Normal); }
            });
            Check("27 eşzamanlı ikinci yönetim işlemi ve gerçek kopya ilerlemesi", () =>
            {
                bool rejected = false; long bytes = 0;
                var progress = new InlineProgress { Callback = value => { if (value.Copying) { bytes = value.CopiedBytes; if (!rejected) { try { service.DetachAsync(options, multi.Database, true, null, CancellationToken.None); } catch (InvalidOperationException) { rejected = true; } } } } };
                string name = Name("Gate"); var r = Wait(service.AttachAsync(options, multi.Request(true, name, Path.Combine(root, "gate-copy")), progress, CancellationToken.None)); TrackCopies(r); Success(r); Assert(rejected && bytes == multi.Files.Sum(f => new FileInfo(f.Path).Length)); Success(Wait(service.DetachAsync(options, name, true, null, CancellationToken.None)));
            });
            Check("Kopyalama iptali: kısmi dosya raporlanır, silinmez", () =>
            {
                using (var cancellation = new CancellationTokenSource())
                {
                    var progress = new InlineProgress { Callback = value => { if (value.Copying) cancellation.Cancel(); } };
                    var r = Wait(service.AttachAsync(options, multi.Request(true, Name("CopyCancel"), Path.Combine(root, "cancel-copy")), progress, cancellation.Token)); TrackCopies(r);
                    Assert(r.Status == ManagementStatus.Cancelled && !r.Dispatched && r.CreatedCopies.Count > 0 && r.CreatedCopies.All(File.Exists) && r.Detail.Contains("otomatik silinmedi"));
                }
            });
            Check("28 kayıp yanıt: gerçek attach/detach durum doğrulaması", () =>
            {
                var lostAck = new AttachDetachService(async (command, token) => { await command.ExecuteNonQueryAsync(token); throw new TimeoutException("Test: sunucu tamamladıktan sonra yanıt kaybı."); });
                var r = Wait(lostAck.AttachAsync(options, multi.Request(), null, CancellationToken.None)); Success(r); Assert(r.UncertainCommandOutcome);
                r = Wait(lostAck.DetachAsync(options, multi.Database, true, null, CancellationToken.None)); Success(r); Assert(r.UncertainCommandOutcome && multi.Files.All(f => File.Exists(f.Path)));
                var beforeSendTimeout = new AttachDetachService((command, token) => { throw new TimeoutException("Test: gönderim sonucu bilinmiyor."); });
                r = Wait(beforeSendTimeout.AttachAsync(options, multi.Request(), null, CancellationToken.None)); Assert(r.Status == ManagementStatus.Unknown && !r.Verified && r.Dispatched);
            });
            Check("SQL servis dosya erişim hatası (paylaşım kilidi, ACL değiştirmeden)", () =>
            { using (var hold = new FileStream(multi.Files[0].Path, FileMode.Open, FileAccess.Read, FileShare.None)) { var r = Wait(service.AttachAsync(options, multi.Request(), null, CancellationToken.None)); Rejected(r); Assert(r.Detail.Contains("SQL hata") && r.Detail.Contains("32")); } });
            Check("24-26 gerçek formlar, oturum/metin koruması, gezgin ve görseller", () => Ui(service, multi));
        }
        catch (Exception error) { failed++; Console.WriteLine("FAIL TASK03 ortam/fixture: " + error); }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(null);
            foreach (string database in ownedDatabases)
            {
                try { Assert(database.StartsWith("TpSqlManager_Test_", StringComparison.Ordinal)); if (Convert.ToInt32(Scalar("master", "SELECT COUNT(*) FROM sys.databases WHERE name=" + ServerFilePaths.Literal(database))) == 1) Sql("master", "DROP DATABASE " + SqlNames.Quote(database)); }
                catch (Exception error) { failed++; Console.WriteLine("FAIL TASK03 yalnızca kendi test DB temizliği: " + database + ": " + error.Message); }
            }
            int deleted = 0;
            foreach (string file in ownedFiles)
            {
                try { Assert(Path.GetFullPath(file).StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)); if (File.Exists(file)) { File.Delete(file); deleted++; } }
                catch (Exception error) { failed++; Console.WriteLine("FAIL TASK03 kayıtlı test dosyası temizliği: " + file + ": " + error.Message); }
            }
            Console.WriteLine("TASK03 yalnızca oluşturulduğu kaydedilen test dosyaları temizlendi: " + deleted + "; kök: " + root);
        }
        Console.WriteLine("TASK03 SONUÇ: " + passed + " başarılı, " + failed + " başarısız."); return failed == 0;
    }
    private static FieldInfo FindField(Type type, string name)
    { while (type != null) { var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic); if (field != null) return field; type = type.BaseType; } throw new Exception("Alan bulunamadı: " + name); }
    private static T Field<T>(object target, string name) { return (T)FindField(target.GetType(), name).GetValue(target); }
    private static object Call(object target, string name, params object[] args) { return target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args); }
    private static void Pump(Task task)
    { var end = DateTime.UtcNow.AddSeconds(30); while (!task.IsCompleted) { Application.DoEvents(); Thread.Sleep(10); if (DateTime.UtcNow > end) throw new TimeoutException("UI test"); } task.GetAwaiter().GetResult(); SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext()); }
    private static void Shot(Form form, string name)
    { form.PerformLayout(); Application.DoEvents(); using (var bitmap = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size)); bitmap.Save("TestResults/" + name + ".png"); } SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext()); }
    private static void Ui(AttachDetachService service, Fixture fixture)
    {
        using (var main = new MainForm(new SettingsService(Path.GetFullPath("TestResults/task03-servers.json"))))
        {
            main.Show(); Application.DoEvents(); SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            DialogResult answer = DialogResult.No;
            FindField(typeof(MainForm), "ask").SetValue(main, new Func<string, MessageBoxButtons, DialogResult>((message, buttons) => answer));
            try
            {
                Field<ComboBox>(main, "serverBox").Text = options.Server; Pump((Task)Call(main, "ConnectAsync", false));
                var infoTask = new SqlConnectionService().TestAsync(options, CancellationToken.None); Pump(infoTask); var info = infoTask.Result; Assert(info.IsLocal);
                Assert(Field<Button>(main, "attachButton").Enabled && Field<Button>(main, "detachButton").Enabled);
                string attached = Name("UiCopy"), target = Path.Combine(root, "ui-copy");
                Func<ManagementResult, Task> completed = result => (Task)Call(main, "ManagementCompletedAsync", result);
                using (var attach = new AttachForm(options, info, service, completed))
                {
                    attach.Confirmation = (message, buttons) => answer; attach.Show(main); Application.DoEvents(); SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                    Assert(Field<ComboBox>(attach, "modeBox").SelectedIndex == 0 && !Field<CheckBox>(attach, "rebuildBox").Checked);
                    Pump((Task)Call(attach, "AddFileAsync", fixture.Files[0].Path)); Assert(Field<TextBox>(attach, "databaseBox").Text == Path.GetFileNameWithoutExtension(fixture.Files[0].Path));
                    Assert(Field<ComboBox>(attach, "logSuggestions").Items.Count == 2 && Field<List<DatabaseFile>>(attach, "files").Count == 1);
                    foreach (var file in fixture.Files.Skip(1)) Pump((Task)Call(attach, "AddFileAsync", file.Path));
                    int fileCount = Field<List<DatabaseFile>>(attach, "files").Count;
                    Pump((Task)Call(attach, "AddFileAsync", fixture.Files[0].Path)); Assert(Field<List<DatabaseFile>>(attach, "files").Count == fileCount);
                    var grid = Field<DataGridView>(attach, "fileGrid"); grid.ClearSelection(); grid.Rows[grid.Rows.Count - 1].Selected = true;
                    var remove = grid.Parent.Controls.Cast<Control>().SelectMany(c => c.Controls.Cast<Control>()).OfType<Button>().Single(button => button.Text == "Listeden kaldır");
                    remove.PerformClick(); Assert(Field<List<DatabaseFile>>(attach, "files").Count == fileCount - 1 && File.Exists(fixture.Files.Last().Path));
                    Pump((Task)Call(attach, "AddFileAsync", fixture.Files.Last().Path));
                    Assert(!((FlowLayoutPanel)Field<TextBox>(attach, "pathBox").Parent).VerticalScroll.Visible);
                    Field<TextBox>(attach, "databaseBox").Text = attached; Field<TextBox>(attach, "targetBox").Text = target;
                    Pump((Task)Call(attach, "AttachAsync")); Assert(!service.IsBusy && Wait(service.InspectAsync(options, attached, CancellationToken.None)) == null);
                    Shot(attach, "task03-attach-files"); var tabs = Field<TabControl>(attach, "ContentTabs"); tabs.SelectedIndex = 1; Shot(attach, "task03-attach-preview");
                    answer = DialogResult.Yes; Pump((Task)Call(attach, "AttachAsync")); var r = Field<ManagementResult>(attach, "LastResult"); TrackCopies(r); Success(r);
                    Assert(((DatabaseInfo)Field<TreeView>(main, "explorer").SelectedNode.Tag).Name == attached); Shot(attach, "task03-attach-result"); attach.Close();
                }
                var other = Create("Other", detach: false);
                var a = (QueryDocument)Call(main, "NewQuery", "BEGIN TRAN; UPDATE dbo.Probe SET Note=N'değişti' WHERE Id=1;", attached); Pump((Task)Call(main, "ExecuteActiveAsync")); Assert(a.Execution.TransactionCount == 1); a.Editor.Sql += "\r\n-- Kaydedilmemiş metin korunacak";
                var b = (QueryDocument)Call(main, "NewQuery", "SELECT 22;", other.Database); Pump((Task)Call(main, "ExecuteActiveAsync")); Assert(b.Result.Status == "Başarılı");
                var editorTabs = Field<TabControl>(main, "editorTabs"); editorTabs.SelectedTab = editorTabs.TabPages.Cast<TabPage>().Single(page => page.Tag == a);
                a.Editor.Sql = "WAITFOR DELAY '00:00:20';\r\n-- Kaydedilmemiş metin korunacak";
                var runningQuery = (Task)Call(main, "ExecuteActiveAsync"); Assert(a.Running); editorTabs.SelectedTab = editorTabs.TabPages.Cast<TabPage>().Single(page => page.Tag == b);
                var snapshot = Wait(service.InspectAsync(options, attached, CancellationToken.None)); answer = DialogResult.No;
                var reject = (Task<bool>)Call(main, "PrepareDatabaseDetachAsync", snapshot); Pump(reject); Assert(!reject.Result && !a.Invalidated && a.Execution.TransactionCount == 1);
                var databaseTask = new DatabaseService().GetDatabasesAsync(options, CancellationToken.None); Pump(databaseTask); var databases = databaseTask.Result.ToArray();
                using (var detach = new DetachForm(options, info, service, databases, attached, data => (Task<bool>)Call(main, "PrepareDatabaseDetachAsync", data), completed, data => (string)Call(main, "DescribeDatabaseDocuments", data)))
                {
                    detach.Confirmation = (message, buttons) => answer; detach.Show(main); Application.DoEvents(); SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext()); Pump((Task)Call(detach, "LoadAsync"));
                    Shot(detach, "task03-detach-files"); Field<TabControl>(detach, "ContentTabs").SelectedIndex = 1; Shot(detach, "task03-detach-sessions");
                    Pump((Task)Call(detach, "DetachAsync")); Assert(!a.Invalidated);
                    answer = DialogResult.Yes; Pump((Task)Call(detach, "DetachAsync")); Success(Field<ManagementResult>(detach, "LastResult"));
                    Assert(Field<DataGridView>(detach, "connections").Rows.Count == 0 && !Field<TextBox>(detach, "queryTabs").Text.Contains("ÇALIŞIYOR"));
                    Pump(runningQuery); Assert(!a.Running && a.Result.Status == "İptal edildi");
                    Assert(a.Invalidated && a.Editor.Sql.Contains("Kaydedilmemiş") && a.Dirty && b.Execution.IsValid && !b.Invalidated && b.Database == other.Database);
                    Assert(!Field<TreeView>(main, "explorer").Nodes[0].Nodes[0].Nodes.Cast<TreeNode>().Any(n => ((DatabaseInfo)n.Tag).Name == attached));
                    Shot(detach, "task03-detach-result"); detach.Close();
                }
                Pump((Task)Call(main, "ExecuteActiveAsync")); Assert(b.Result.Status == "Başarılı");
                foreach (TabPage page in Field<TabControl>(main, "editorTabs").TabPages) { var doc = (QueryDocument)page.Tag; doc.SavedText = doc.Editor.Sql; }
            }
            finally
            {
                FindField(typeof(MainForm), "ask").SetValue(main, new Func<string, MessageBoxButtons, DialogResult>((message, buttons) => buttons == MessageBoxButtons.YesNoCancel ? DialogResult.No : DialogResult.Yes)); main.Close(); SynchronizationContext.SetSynchronizationContext(null);
            }
        }
    }
}
