using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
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

internal static class ReleaseTests
{
    private static int passed, failed; private static ConnectionOptions options; private static string root;
    private static readonly List<string> ownedDatabases = new List<string>();
    private static void Assert(bool value, string message = "Doğrulama başarısız") { if (!value) throw new Exception(message); }
    private static void Check(string name, Action test) { try { test(); passed++; Console.WriteLine("PASS TASK06 " + name); } catch (Exception error) { failed++; Console.WriteLine("FAIL TASK06 " + name + ": " + error); } }
    private static T Wait<T>(Task<T> task) { return task.GetAwaiter().GetResult(); }
    private static void Wait(Task task) { task.GetAwaiter().GetResult(); }
    private static FieldInfo Find(Type type, string name) { while (type != null) { var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic); if (field != null) return field; type = type.BaseType; } throw new Exception(name); }
    private static T Field<T>(object value, string name) { return (T)Find(value.GetType(), name).GetValue(value); }
    private static object Call(object value, string name, params object[] args) { return value.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(value, args); }
    private static void Pump(Task task) { var end = DateTime.UtcNow.AddSeconds(45); while (!task.IsCompleted) { Application.DoEvents(); Thread.Sleep(10); if (DateTime.UtcNow > end) throw new TimeoutException("Release UI test"); } task.GetAwaiter().GetResult(); SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext()); }
    private static void Until(Func<bool> ready) { var end = DateTime.UtcNow.AddSeconds(20); while (!ready()) { Application.DoEvents(); Thread.Sleep(10); if (DateTime.UtcNow > end) throw new TimeoutException("Release UI load"); } SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext()); }
    private static string NewName(string suffix) { string value = "TpSqlManager_Test_Release_" + suffix + "_" + Guid.NewGuid().ToString("N"); ownedDatabases.Add(value); return value; }
    private static void Sql(string database, string text) { using (var connection = new SqlConnection(options.BuildConnectionString(database))) { connection.Open(); using (var cmd = connection.CreateCommand()) { cmd.CommandText = text; cmd.ExecuteNonQuery(); } } }
    private static object Scalar(string database, string text) { using (var connection = new SqlConnection(options.BuildConnectionString(database))) { connection.Open(); using (var cmd = connection.CreateCommand()) { cmd.CommandText = text; return cmd.ExecuteScalar(); } } }
    private static string Hash(string path) { using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""); }
    private static void Success(ManagementResult result) { Assert(result.Status == ManagementStatus.Succeeded && result.Verified, result.Detail); }
    private static void Rejected(ManagementResult result) { Assert(result.Status == ManagementStatus.Failed && !result.Dispatched, result.Detail); }
    private static void AllowClose(MainForm main) { Find(typeof(MainForm), "ask").SetValue(main, new Func<string, MessageBoxButtons, DialogResult>((text, buttons) => buttons == MessageBoxButtons.YesNoCancel ? DialogResult.No : DialogResult.Yes)); }
    private static void Connect(MainForm main) { SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext()); Field<ComboBox>(main, "serverBox").Text = options.Server; Pump((Task)Call(main, "ConnectAsync", false)); Assert(Field<ConnectionOptions>(main, "session") != null); }
    private static QueryDocument Query(MainForm main, string database, string sql) { var doc = (QueryDocument)Call(main, "NewQuery", sql, database); Pump((Task)Call(main, "ExecuteActiveAsync")); Assert(doc.Result.Status == "Başarılı", String.Join("\r\n", doc.Result.Messages)); return doc; }
    private static void Shot(Form form, string name)
    {
        foreach (var size in new[] { new Size(1300, 700), new Size(1850, 1000) })
        {
            form.Size = size; form.Location = Screen.PrimaryScreen.WorkingArea.Location; form.PerformLayout(); Application.DoEvents(); form.Refresh();
            using (var bitmap = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size)); bitmap.Save("TestResults/Release/" + name + "-" + size.Width + "x" + size.Height + ".png"); }
        }
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
    }
    internal static bool Run(string server)
    {
        SynchronizationContext.SetSynchronizationContext(null); Directory.CreateDirectory("TestResults/Release"); root = Path.GetFullPath("TestResults/SqlAccess03/task06-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
        Check("Sürüm, Windows dosya özellikleri ve geçici ikon", () => { var info = FileVersionInfo.GetVersionInfo(typeof(MainForm).Assembly.Location); Assert(info.CompanyName == "TeknoPass" && info.ProductName == ProductInfo.Name && info.FileVersion == "1.0.0.0" && info.ProductVersion == "1.0.0" && info.LegalCopyright == "Copyright © 2026 TeknoPass" && info.FileDescription == ProductInfo.Name); Assert(typeof(MainForm).Assembly.GetName().Version == new Version(1, 0, 0, 0)); using (var icon = ProductInfo.CreateIcon()) Assert(icon.Width >= 16 && icon.Height >= 16); });
        Check("Geçmişe bağlantı dizesi/parola kaydı reddi", () => { var settings = new SettingsService(Path.Combine(root, "secret-test.json")); settings.SaveOptions(new AppSettings(), new List<string> { "Password=secret-marker", "Server=x;Password=secret-marker", ".\\SQL2019" }); Assert(settings.Load().SequenceEqual(new[] { ".\\SQL2019" })); bool rejected = false; try { settings.Remember("Server=x;Password=secret-marker"); } catch (ArgumentException) { rejected = true; } Assert(rejected && !File.ReadAllText(Path.Combine(root, "secret-test.json")).Contains("secret-marker")); });
        Check("DBCC 2537/2570 veri bütünlüğü hatası sınıfları — sentetik", () => { foreach (int number in new[] { 2537, 2570 }) Assert(DatabaseHealthService.Classify(new[] { new HealthEvidence { Number = number, Severity = 16, Message = "Sentetik veri bütünlüğü kanıtı" } }, true, false, false, false) == HealthStatus.IntegrityErrors); Assert(DatabaseHealthService.Classify(new[] { new HealthEvidence { Number = 2571, Severity = 16 } }, false, false, false, false) == HealthStatus.PermissionDenied); });
        if (server == null) { Console.WriteLine("SKIP TASK06 gerçek E2E: sunucu argümanı yok."); Console.WriteLine("TASK06 SONUÇ: " + passed + " başarılı, " + failed + " başarısız."); return failed == 0; }
        options = new ConnectionOptions { Server = server, Timeout = 3 }; string original = NewName("Original"), attached = NewName("Copy"), restored = NewName("Restored");
        string mdf = Path.Combine(root, "original.mdf"), ldf = Path.Combine(root, "original_log.ldf"), bak = Path.Combine(root, "full.bak"); var management = new AttachDetachService(); var backup = new BackupRestoreService(); BackupRestoreResult backed = null; RestoreRequest restore = null;
        try
        {
            Sql("master", "CREATE DATABASE " + SqlNames.Quote(original) + " ON PRIMARY (NAME=N'probe',FILENAME=" + ServerFilePaths.Literal(mdf) + ",SIZE=8MB) LOG ON (NAME=N'probe_log',FILENAME=" + ServerFilePaths.Literal(ldf) + ",SIZE=8MB); ALTER DATABASE " + SqlNames.Quote(original) + " SET RECOVERY SIMPLE;"); Sql(original, "CREATE TABLE dbo.Probe(Id int NOT NULL PRIMARY KEY,Note nvarchar(100)); INSERT dbo.Probe VALUES(1,N'Başlangıç Türkçe');");
            var settings = new SettingsService(Path.Combine(root, "servers.json")); settings.SaveOptions(new AppSettings { RowLimit = 543 });
            Check("A günlük sorgu: UI bağlantı/gezgin/SELECT/UPDATE/CSV/kesme", () =>
            {
                using (var main = new MainForm(settings))
                {
                    main.Show(); Application.DoEvents(); AllowClose(main);
                    try { Connect(main); var tree = Field<TreeView>(main, "explorer"); var node = tree.Nodes[0].Nodes[0].Nodes.Cast<TreeNode>().Single(n => ((DatabaseInfo)n.Tag).Name == original); Pump((Task)Call(main, "ExpandDatabaseAsync", node)); var table = node.Nodes[0].Nodes.Cast<TreeNode>().Single(n => ((TableInfo)n.Tag).Name == "Probe"); Pump((Task)Call(main, "ExpandNodeAsync", table)); Assert(table.Nodes.Count == 2 && table.Nodes[0].Text.Contains("PK")); var doc = Query(main, original, "SELECT Id,Note FROM dbo.Probe;"); Assert((string)doc.Result.Tables[0].Rows[0][1] == "Başlangıç Türkçe"); doc.Editor.Sql = "UPDATE dbo.Probe SET Note=N'Güncel Türkçe' WHERE Id=1; SELECT Id,Note FROM dbo.Probe;"; Pump((Task)Call(main, "ExecuteActiveAsync")); Assert((string)doc.Result.Tables[0].Rows[0][1] == "Güncel Türkçe"); Pump(CsvExportService.ExportAsync(doc.Result.Tables[0], Path.Combine(root, "daily.csv"), new CsvOptions(), false, CancellationToken.None)); Assert(File.ReadAllText(Path.Combine(root, "daily.csv")).Contains("Güncel Türkçe")); Shot(main, "main-query-results"); Call(main, "Disconnect"); Assert(doc.Invalidated && doc.Dirty && doc.Editor.Sql.Contains("Güncel Türkçe") && Field<ConnectionOptions>(main, "session") == null); }
                    finally { main.Close(); SynchronizationContext.SetSynchronizationContext(null); }
                }
            });
            Check("B Detach/kopya Attach/veri ve orijinal SHA-256", () => { Success(Wait(management.DetachAsync(options, original, true, null, CancellationToken.None))); string originalData = Hash(mdf), originalLog = Hash(ldf); var result = Wait(management.AttachAsync(options, new AttachRequest { Database = attached, Confirmed = true, UseCopies = true, TargetDirectory = Path.Combine(root, "copies"), Files = new List<DatabaseFile> { new DatabaseFile { Path = mdf, Kind = DatabaseFileKind.MDF }, new DatabaseFile { Path = ldf, Kind = DatabaseFileKind.LDF } } }, null, CancellationToken.None)); Success(result); Assert((string)Scalar(attached, "SELECT Note FROM dbo.Probe WHERE Id=1") == "Güncel Türkçe"); Assert(Hash(mdf) == originalData && Hash(ldf) == originalLog); });
            Check("C tam Backup/VERIFY/header/files/WITH MOVE/veri/CHECKDB", () => { backed = Wait(backup.BackupAsync(options, new BackupRequest { Database = attached, Path = bak, Confirmed = true }, null, CancellationToken.None)); Success(backed.Operation); Assert(backed.BackupCompleted && backed.VerificationStatus == ManagementStatus.Succeeded); var media = Wait(backup.ReadMediaAsync(options, bak, CancellationToken.None)); Assert(media.Sets.Count == 1 && media.Sets[0].Database == attached); var files = Wait(backup.ReadFilesAsync(options, bak, media.Sets[0].Position, CancellationToken.None)); Assert(files.Count == 2 && files.Any(f => f.Type == "L")); string destination = Path.Combine(root, "restore"); Directory.CreateDirectory(destination); restore = new RestoreRequest { Database = restored, Path = bak, Set = media.Sets[0], Confirmed = true, Files = BackupSql.MapFiles(files, restored, new ServerDirectories(), destination) }; Success(Wait(backup.RestoreAsync(options, restore, null, CancellationToken.None)).Operation); Assert((string)Scalar(restored, "SELECT Note FROM dbo.Probe WHERE Id=1") == (string)Scalar(attached, "SELECT Note FROM dbo.Probe WHERE Id=1")); var health = Wait(new DatabaseHealthService().CheckAsync(options, restored, false, CancellationToken.None)); Assert(health.Completed && health.Status == HealthStatus.NoErrorsDetected); });
            Check("D hatalar, onay iptali, aktif bağlantı ve eşzamanlılık", () =>
            {
                bool rejected = false; try { Wait(new SqlConnectionService().TestAsync(new ConnectionOptions { Server = "tcp:127.0.0.1,1", Timeout = 1 }, CancellationToken.None)); } catch (SqlException) { rejected = true; } Assert(rejected);
                rejected = false; try { Wait(new SqlConnectionService().TestAsync(new ConnectionOptions { Server = options.Server, Timeout = 3, WindowsAuthentication = false, UserName = "TpSqlManager_Test_Invalid_" + Guid.NewGuid().ToString("N"), Password = "Task06-invalid-credential" }, CancellationToken.None)); } catch (SqlException error) { rejected = new[] { 18456, 18452 }.Contains(error.Number); } Assert(rejected, "Gerçek geçersiz SQL kimliği reddi bekleniyordu.");
                using (var query = new QueryExecutionService(options, attached, Guid.NewGuid())) { var bad = Wait(query.ExecuteAsync("SELEC invalid;", attached, 3, 100, CancellationToken.None)); Assert(bad.Status == "Başarısız" && bad.ErrorNumber.HasValue); using (var cancel = new CancellationTokenSource()) { cancel.CancelAfter(150); var cancelled = Wait(query.ExecuteAsync("WAITFOR DELAY '00:00:10'; SELECT 1;", attached, 0, 100, cancel.Token)); Assert(cancelled.Status == "İptal edildi"); } Rejected(Wait(management.DetachAsync(options, attached, true, null, CancellationToken.None))); }
                var missing = new AttachRequest { Database = NewName("Missing"), UseCopies = false, OriginalFilesApproved = true, Confirmed = true, Files = new List<DatabaseFile> { new DatabaseFile { Path = Path.Combine(root, "missing.mdf"), Kind = DatabaseFileKind.MDF }, new DatabaseFile { Path = ldf, Kind = DatabaseFileKind.LDF } } }; Rejected(Wait(management.AttachAsync(options, missing, null, CancellationToken.None))); missing.Confirmed = false; Rejected(Wait(management.AttachAsync(options, missing, null, CancellationToken.None)));
                string broken = Path.Combine(root, "broken.bak"); File.WriteAllText(broken, "Only this test owns this malformed media."); rejected = false; try { Wait(backup.ReadMediaAsync(options, broken, CancellationToken.None)); } catch (SqlException) { rejected = true; } Assert(rejected); Rejected(Wait(backup.RestoreAsync(options, restore, null, CancellationToken.None)).Operation);
                using (ManagementOperationGate.Enter()) { rejected = false; try { management.DetachAsync(options, attached, true, null, CancellationToken.None); } catch (InvalidOperationException) { rejected = true; } Assert(rejected); }
                using (var main = new MainForm(settings)) { main.Show(); Application.DoEvents(); AllowClose(main); try { Connect(main); var doc = Query(main, attached, "SELECT Note FROM dbo.Probe WHERE Id=1;"); string before = (string)doc.Result.Tables[0].Rows[0][0]; Find(typeof(MainForm), "ask").SetValue(main, new Func<string, MessageBoxButtons, DialogResult>((text, buttons) => DialogResult.No)); doc.Editor.Sql = "UPDATE dbo.Probe SET Note=N'Onaysız değişmemeli';"; Pump((Task)Call(main, "ExecuteActiveAsync")); Assert((string)Scalar(attached, "SELECT Note FROM dbo.Probe WHERE Id=1") == before); } finally { AllowClose(main); main.Close(); SynchronizationContext.SetSynchronizationContext(null); } }
            });
            Check("E yeniden bağlanma/bağımsız sekme/iptal/kapanış/ayar/log", () => Stability(settings, attached));
            Check("Final tüm formlar ve Hakkında görselleri", () => Visual(settings, attached, bak));
        }
        catch (Exception error) { failed++; Console.WriteLine("FAIL TASK06 fixture: " + error); }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(null);
            bool clean = true;
            foreach (string database in ownedDatabases) try { Assert(database.StartsWith("TpSqlManager_Test_", StringComparison.Ordinal)); if (Convert.ToInt32(Scalar("master", "SELECT COUNT(*) FROM sys.databases WHERE name=" + ServerFilePaths.Literal(database))) == 1) Sql("master", "DROP DATABASE " + SqlNames.Quote(database)); } catch (Exception error) { clean = false; failed++; Console.WriteLine("FAIL TASK06 DB cleanup: " + error.Message); }
            if (clean) foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) try { Assert(Path.GetFullPath(file).StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)); File.Delete(file); } catch (Exception error) { failed++; Console.WriteLine("FAIL TASK06 file cleanup: " + error.Message); }
            Console.WriteLine("TASK06 kalan kendi test dosyası: " + Directory.GetFiles(root, "*", SearchOption.AllDirectories).Length);
        }
        Console.WriteLine("TASK06 SONUÇ: " + passed + " başarılı, " + failed + " başarısız."); return failed == 0;
    }
    private static void Stability(SettingsService settings, string database)
    {
        using (var main = new MainForm(settings))
        {
            main.Show(); Application.DoEvents(); AllowClose(main);
            try
            {
                for (int i = 0; i < 3; i++) { Connect(main); Call(main, "Disconnect"); Assert(Field<ConnectionOptions>(main, "session") == null); }
                Connect(main); var first = Query(main, database, "CREATE TABLE #Private(Id int); INSERT #Private VALUES(1); SELECT @@SPID;"); var second = Query(main, database, "SELECT @@SPID;"); Assert(first.Execution.SessionId != second.Execution.SessionId);
                Field<TabControl>(main, "editorTabs").SelectedTab = Field<TabControl>(main, "editorTabs").TabPages.Cast<TabPage>().Single(p => p.Tag == first); first.Editor.Sql = "WAITFOR DELAY '00:00:10'; SELECT * FROM #Private; -- kaydedilmemiş"; string text = first.Editor.Sql; var running = (Task)Call(main, "ExecuteActiveAsync"); Until(() => first.Running);
                Field<TabControl>(main, "editorTabs").SelectedTab = Field<TabControl>(main, "editorTabs").TabPages.Cast<TabPage>().Single(p => p.Tag == second); second.Editor.Sql = "SELECT 7 AS [Arayüz kullanılabilir];"; Pump((Task)Call(main, "ExecuteActiveAsync")); Assert(Convert.ToInt32(second.Result.Tables[0].Rows[0][0]) == 7 && first.Running);
                Field<TabControl>(main, "editorTabs").SelectedTab = Field<TabControl>(main, "editorTabs").TabPages.Cast<TabPage>().Single(p => p.Tag == first); Call(main, "CancelActiveQuery"); Pump(running); Assert(first.Dirty && first.Editor.Sql == text && first.Result.Status == "İptal edildi");
                var logs = Field<LogService>(main, "logService"); Pump(logs.FlushAsync()); Assert(logs.Files().Length > 0 && !logs.WriteFailed); var safeLog = File.ReadAllText(logs.Files()[0]); Assert(!safeLog.Contains("#Private") && !safeLog.Contains("kaydedilmemiş"));
            }
            finally { main.Close(); Assert(!main.Visible); SynchronizationContext.SetSynchronizationContext(null); }
        }
        Assert(settings.LoadOptions().HasPlacement && settings.LoadOptions().RowLimit == 543 && settings.Load().Contains(options.Server));
        using (var reopened = new MainForm(settings)) { reopened.Show(); Application.DoEvents(); Assert(reopened.Text == ProductInfo.Title && Field<NumericUpDown>(reopened, "rowLimitBox").Value == 543); reopened.Close(); } SynchronizationContext.SetSynchronizationContext(null);
    }
    private static void Visual(SettingsService settings, string database, string bak)
    {
        using (var main = new MainForm(settings))
        {
            main.Show(); Application.DoEvents(); AllowClose(main);
            try
            {
                Connect(main); var doc = Query(main, database, "SELECT Id,Note FROM dbo.Probe;"); Shot(main, "main-results"); var infoTask = new SqlConnectionService().TestAsync(options, CancellationToken.None); Pump(infoTask); var info = infoTask.Result; var only = new[] { new DatabaseInfo { Name = database, State = "ONLINE", CanAccess = true } }; var logs = Field<LogService>(main, "logService");
                using (var about = new AboutForm()) { about.Show(main); Shot(about, "about"); about.Close(); }
                using (var attach = new AttachForm(options, info, new AttachDetachService()) { Logger = logs }) { attach.Show(main); Shot(attach, "attach"); attach.Close(); }
                using (var detach = new DetachForm(options, info, new AttachDetachService(), only, database, null, null, null) { Logger = logs }) { detach.Show(main); Application.DoEvents(); Until(() => !Field<bool>(detach, "loading")); Shot(detach, "detach"); detach.Close(); }
                using (var backup = new BackupForm(options, info, new BackupRestoreService(), only, database) { Logger = logs }) { backup.Show(main); Application.DoEvents(); Until(() => !Field<bool>(backup, "loading")); Shot(backup, "backup"); backup.Close(); }
                using (var restore = new RestoreForm(options, info, new BackupRestoreService(), null, null) { Logger = logs }) { restore.Show(main); Application.DoEvents(); Field<TextBox>(restore, "pathBox").Text = bak; Pump((Task)Call(restore, "ReadMediaAsync")); Shot(restore, "restore"); restore.Close(); }
                using (var properties = new PropertiesForm(options, database) { Logger = logs }) { properties.Show(main); Application.DoEvents(); Until(() => !Field<bool>(properties, "Running")); Shot(properties, "properties"); Field<TabControl>(properties, "ContentTabs").SelectedIndex = 1; Shot(properties, "properties-files"); properties.Close(); }
                using (var health = new HealthForm(options, only, database) { Logger = logs }) { health.Show(main); Application.DoEvents(); Pump((Task)Call(health, "RunCheckAsync")); Shot(health, "health-result"); Field<TabControl>(health, "ContentTabs").SelectedIndex = 0; Shot(health, "health-options"); health.Close(); }
                using (var csv = new CsvForm(doc.Result.Tables, ";")) { csv.Show(main); Shot(csv, "csv"); csv.Close(); }
                using (var preferences = new SettingsForm(settings, settings.LoadOptions())) { preferences.Show(main); Shot(preferences, "settings"); preferences.Close(); }
                using (var log = new LogForm(logs)) { log.Show(main); Pump((Task)Call(log, "RefreshAsync")); Shot(log, "logs"); log.Close(); }
            }
            finally { main.Close(); SynchronizationContext.SetSynchronizationContext(null); }
        }
    }
}
