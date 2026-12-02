using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TpSqlManager.Forms;
using TpSqlManager.Helpers;
using TpSqlManager.Models;
using TpSqlManager.Services;

internal static class HealthExtrasTests
{
    private static int passed, failed; private static string root; private static ConnectionOptions options;
    private static void Assert(bool value, string detail = "Doğrulama başarısız") { if (!value) throw new Exception(detail); }
    private static void Check(string name, Action action) { try { action(); passed++; Console.WriteLine("PASS TASK05 " + name); } catch (Exception error) { failed++; Console.WriteLine("FAIL TASK05 " + name + ": " + error); } }
    private static T Wait<T>(Task<T> task) { return task.GetAwaiter().GetResult(); }
    private static void Wait(Task task) { task.GetAwaiter().GetResult(); }
    private static void Sql(string database, string text) { using (var connection = new SqlConnection(options.BuildConnectionString(database))) { connection.Open(); using (var cmd = connection.CreateCommand()) { cmd.CommandText = text; cmd.ExecuteNonQuery(); } } }
    private static object Scalar(string database, string text) { using (var connection = new SqlConnection(options.BuildConnectionString(database))) { connection.Open(); using (var cmd = connection.CreateCommand()) { cmd.CommandText = text; return cmd.ExecuteScalar(); } } }
    private static FieldInfo Find(Type type, string name) { while (type != null) { var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic); if (field != null) return field; type = type.BaseType; } throw new Exception(name); }
    private static T Field<T>(object value, string name) { return (T)Find(value.GetType(), name).GetValue(value); }
    private static object Call(object value, string name, params object[] args) { return value.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(value, args); }
    private static void Pump(Task task) { var limit = DateTime.UtcNow.AddSeconds(30); while (!task.IsCompleted) { Application.DoEvents(); Thread.Sleep(10); if (DateTime.UtcNow > limit) throw new TimeoutException("UI"); } task.GetAwaiter().GetResult(); SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext()); }
    private static void Until(Func<bool> condition) { var limit = DateTime.UtcNow.AddSeconds(20); while (!condition()) { Application.DoEvents(); Thread.Sleep(10); if (DateTime.UtcNow > limit) throw new TimeoutException("UI load"); } SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext()); }
    private static string Value(DatabaseProperties properties, string key) { return properties.Values.Rows.Cast<DataRow>().Single(row => (string)row[0] == key)[1].ToString(); }
    private static HealthStatus Classify(int number, int severity = 16, bool completed = true, bool cancel = false, bool transport = false, bool rows = false) { return DatabaseHealthService.Classify(new[] { new HealthEvidence { Number = number, Severity = severity, Message = "Güvenli sentetik DBCC girdisi" } }, completed, cancel, transport, rows); }
    internal static bool Run(string server)
    {
        SynchronizationContext.SetSynchronizationContext(null); root = Path.GetFullPath("TestResults/SqlAccess03/task05-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
        var table = new DataTable(); table.Columns.Add("Türkçe"); table.Columns.Add("Ondalık", typeof(decimal)); table.Columns.Add("Tarih", typeof(DateTime)); table.Columns.Add("NULL"); table.Columns.Add("Boş"); table.Rows.Add("İıŞşĞğÜüÖöÇç;\"tırnak\"\r\nsatır", 123.45m, new DateTime(2026, 12, 2, 12, 34, 56), DBNull.Value, "");
        var csv = new CsvOptions(); string csvPath = Path.Combine(root, "turkce.csv");
        Check("11 CSV Türkçe, UTF-8 BOM, tarih ve ondalık", () => { Wait(CsvExportService.ExportAsync(table, csvPath, csv, false, CancellationToken.None)); var bytes = File.ReadAllBytes(csvPath); string text = File.ReadAllText(csvPath); Assert(bytes.Take(3).SequenceEqual(new byte[] { 239, 187, 191 }) && text.Contains("İıŞşĞğÜüÖöÇç") && text.Contains("123,45") && text.Contains("2026-12-02 12:34:56.000")); });
        Check("12 NULL ve boş metin ayrımı", () => Assert(CsvExportService.Cell(DBNull.Value, csv) == "\"\\N\"" && CsvExportService.Cell("", csv) == "\"\""));
        Check("13 tırnak, ayırıcı ve satır sonu kaçışları", () => Assert(File.ReadAllText(csvPath).Contains("\"İıŞşĞğÜüÖöÇç;\"\"tırnak\"\"\r\nsatır\"")));
        Check("14 formül koruması, başlık, boşluk ve sayısal negatif", () => { foreach (string text in new[] { "=1+2", "+cmd", "-5", "@SUM(A1)", "  =1", "\tfoo", "\rfoo", "\nfoo", "\uFEFF@foo" }) Assert(CsvExportService.Cell(text, csv).StartsWith("\"'")); Assert(CsvExportService.Cell(-5m, csv) == "\"-5\""); Assert(CsvExportService.Cell("=1", new CsvOptions { ExcelSafe = false }) == "\"=1\""); });
        var other = new DataTable(); other.Columns.Add("Seçilen"); other.Rows.Add("İkinci sonuç");
        Check("15 ikinci sonuç kümesi, başlıksız virgül", () => { string path = Path.Combine(root, "second.csv"); Wait(CsvExportService.ExportAsync(new[] { table, other }[1], path, new CsvOptions { Headers = false, Separator = ',' }, false, CancellationToken.None)); Assert(File.ReadAllText(path) == "\"İkinci sonuç\"\r\n"); });
        Check("16 izinsiz üzerine yazma reddi ve açık onay", () => { byte[] original = File.ReadAllBytes(csvPath); bool denied = false; try { Wait(CsvExportService.ExportAsync(other, csvPath, csv, false, CancellationToken.None)); } catch (IOException) { denied = true; } Assert(denied && original.SequenceEqual(File.ReadAllBytes(csvPath))); Wait(CsvExportService.ExportAsync(other, csvPath, csv, true, CancellationToken.None)); Assert(File.ReadAllText(csvPath).Contains("İkinci sonuç")); });
        Check("CSV ön iptal dosya oluşturmaz", () => { string path = Path.Combine(root, "cancel.csv"); using (var cts = new CancellationTokenSource()) { cts.Cancel(); try { Wait(CsvExportService.ExportAsync(other, path, csv, false, cts.Token)); } catch (OperationCanceledException) { } Assert(!File.Exists(path)); } });
        string logs = Path.Combine(root, "Logs"); using (var logger = new LogService(logs))
        {
            Check("17 günlük log, tür, süre, sonuç ve SQL numarası", () => { logger.Write(LogOperation.Connection, ".\\SQL2019", "TpSqlManager_Test_probe", TimeSpan.FromMilliseconds(123), LogOutcome.Failure, 18456); Wait(logger.FlushAsync()); string text = File.ReadAllText(logger.Files().Single()); Assert(text.Contains("Connection") && text.Contains("123 ms") && text.Contains("18456") && text.Contains("Kimlik doğrulanamadı")); });
            Check("18 sırlar ve bağlantı dizesi loglanmaz", () => { logger.Write(LogOperation.AppError, "Server=x;Password=supersecret;User ID=pii", "pwd=supersecret", TimeSpan.Zero, LogOutcome.Failure); Wait(logger.FlushAsync()); string text = File.ReadAllText(logger.Files().Single()); Assert(!text.Contains("supersecret") && !text.Contains("User ID") && !text.Contains("Password") && text.Contains("[Gizlendi]")); });
            Check("19 erişilemeyen log klasörü ana işlemi engellemez", () => { string blocked = Path.Combine(root, "not-directory"); File.WriteAllText(blocked, "test"); using (var bad = new LogService(blocked)) { bad.Write(LogOperation.Startup, null, null, TimeSpan.Zero, LogOutcome.Success); Wait(bad.FlushAsync()); Assert(bad.WriteFailed); } });
            Check("20 saklama süresi yalnızca kendi günlüklerini temizler", () => { string old = Path.Combine(logs, "tpsql-" + DateTime.Now.AddDays(-31).ToString("yyyyMMdd") + ".log"), keep = Path.Combine(logs, "tpsql-" + DateTime.Now.AddDays(-29).ToString("yyyyMMdd") + ".log"), foreign = Path.Combine(logs, "customer.log"); File.WriteAllText(old, "old"); File.WriteAllText(keep, "keep"); File.WriteAllText(foreign, "foreign"); logger.Prune(DateTime.Now); Assert(!File.Exists(old) && File.Exists(keep) && File.Exists(foreign)); });
            var settings = new SettingsService(Path.Combine(root, "servers.json"));
            Check("21 tüm ayarlar kaydet/yükle ve eski JSON uyumu", () => { File.WriteAllText(Path.Combine(root, "servers.json"), "{\"Servers\":[\"old\"]}"); Assert(settings.LoadOptions().RowLimit == 10000 && settings.Load().Single() == "old"); var value = new AppSettings { QueryTimeout = 77, RowLimit = 88, ConnectionTimeout = 9, EditorFontSize = 14, CsvSeparator = ",", BackupFolder = @"F:\Yedek", AttachFolder = @"F:\Kopya", LogRetentionDays = 7, HasPlacement = true, WindowX = -1900, WindowY = 12, WindowWidth = 1400, WindowHeight = 800, ExplorerWidth = 300, EditorHeight = 280 }; settings.SaveOptions(value); settings.Remember("new"); var loaded = settings.LoadOptions(); foreach (var property in typeof(AppSettings).GetProperties()) Assert(Equals(property.GetValue(value), property.GetValue(loaded)), property.Name); Assert(settings.Load()[0] == "new"); });
            Check("22 eksik/bozuk/geçersiz ayarlar varsayılanları", () => { File.WriteAllText(Path.Combine(root, "servers.json"), "{broken"); Assert(settings.LoadOptions().QueryTimeout == 30 && settings.Load().Count == 0); File.WriteAllText(Path.Combine(root, "servers.json"), "{\"Servers\":[],\"Options\":{\"RowLimit\":-1,\"CsvSeparator\":\"x\"}}"); Assert(settings.LoadOptions().RowLimit == 10000 && settings.LoadOptions().ConnectionTimeout == 15 && settings.LoadOptions().CsvSeparator == ";"); Assert(new SettingsService(Path.Combine(root, "missing.json")).LoadOptions().LogRetentionDays == 30); });
            Check("23 varsayılanlara dön", () => { settings.Remember("temp"); var value = settings.Reset(); Assert(value.QueryTimeout == 30 && settings.LoadOptions().EditorFontSize == 11 && settings.Load().Count == 0); });
            Check("24 ekran dışı, negatif koordinatlı monitör ve panel sınırları", () => { var areas = new[] { new Rectangle(0, 0, 1366, 728), new Rectangle(-1920, 0, 1920, 1040) }; var fit = WindowPlacement.Fit(new Rectangle(50000, 50000, 1900, 1080), areas, new Size(1000, 660)); Assert(areas.Any(a => a.Contains(fit))); var negative = WindowPlacement.Fit(new Rectangle(-1800, 20, 1100, 700), areas, new Size(1000, 660)); Assert(negative.X == -1800 && areas[1].Contains(negative)); Assert(WindowPlacement.Splitter(9000, 1000, 210, 380, 7) == 613); });
            Check("10 sentetik DBCC: 6 sonuç sınıfı ve bilinmeyen mesaj", () => { Assert(Classify(8939) == HealthStatus.IntegrityErrors); Assert(Classify(8939, 16, false, true) == HealthStatus.IntegrityErrors); Assert(Classify(8921) == HealthStatus.Incomplete); Assert(Classify(2571) == HealthStatus.PermissionDenied); Assert(Classify(0, 0, false, true) == HealthStatus.Cancelled); Assert(Classify(0, 0, false, false, true) == HealthStatus.Unknown); Assert(Classify(9999, 0) == HealthStatus.Unknown); Assert(DatabaseHealthService.Classify(new HealthEvidence[0], true, false, false, false) == HealthStatus.NoErrorsDetected); Assert(DatabaseHealthService.Classify(new HealthEvidence[0], true, false, false, true) == HealthStatus.Unknown); Assert(DatabaseHealthService.Classify(new[] { new HealthEvidence { Number = 8990, Severity = 10, Message = "CHECKDB found 0 allocation errors and 2 consistency errors" } }, true, false, false, false) == HealthStatus.IntegrityErrors); });
            Check("CHECKDB SQL yalnızca kontrol, güvenli nesne adı", () => { string sql = DatabaseHealthService.BuildSql("Db]; DROP DATABASE x;--", true); Assert(sql == "DBCC CHECKDB ([Db]]; DROP DATABASE x;--]) WITH NO_INFOMSGS, ALL_ERRORMSGS, PHYSICAL_ONLY;"); foreach (string prohibited in new[] { "REPAIR_", "SINGLE_USER", "EMERGENCY" }) Assert(!DatabaseHealthService.BuildSql("safe", false).Contains(prohibited)); });
            if (server != null) Integration(server, logger, settings, table, other);
            else Console.WriteLine("SKIP TASK05 gerçek SQL: sunucu yok.");
        }
        // Only files under this freshly created, resolved test root are owned by this fixture.
        Check("kendi CSV/log/ayar ve test dosyalarını temizleme", () => { foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) { Assert(Path.GetFullPath(file).StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)); File.Delete(file); } Assert(Directory.GetFiles(root, "*", SearchOption.AllDirectories).Length == 0); });
        Console.WriteLine("GÖREV05 SONUÇ: " + passed + " başarılı, " + failed + " başarısız."); return failed == 0;
    }
    private static void Integration(string server, LogService logger, SettingsService settings, DataTable table, DataTable other)
    {
        options = new ConnectionOptions { Server = server, Timeout = 5 }; string database = "TpSqlManager_Test_Health_" + Guid.NewGuid().ToString("N"); bool created = false; string bak = Path.Combine(root, "history.bak");
        try
        {
            string data = Path.Combine(root, "data.mdf"), extra = Path.Combine(root, "extra.ndf"), log = Path.Combine(root, "log.ldf");
            Sql("master", "CREATE DATABASE " + SqlNames.Quote(database) + " ON PRIMARY (NAME=N'probe',FILENAME=" + ServerFilePaths.Literal(data) + ",SIZE=8MB),(NAME=N'extra',FILENAME=" + ServerFilePaths.Literal(extra) + ",SIZE=8MB) LOG ON (NAME=N'probe_log',FILENAME=" + ServerFilePaths.Literal(log) + ",SIZE=8MB)"); created = true;
            Sql("master", "ALTER DATABASE " + SqlNames.Quote(database) + " SET RECOVERY SIMPLE; ALTER DATABASE " + SqlNames.Quote(database) + " SET COMPATIBILITY_LEVEL=100;"); Sql(database, "CREATE TABLE dbo.Probe(Id int PRIMARY KEY, Note nvarchar(100)); INSERT dbo.Probe VALUES(1,N'Türkçe'); CREATE USER TpProbe WITHOUT LOGIN;");
            DatabaseProperties properties = null; var service = new DatabasePropertiesService();
            Check("1 gerçek özellikler ve salt okunur metadata", () => { properties = Wait(service.ReadAsync(options, database, CancellationToken.None)); Assert(Value(properties, "Veritabanı") == database && Value(properties, "Durum") == "ONLINE" && Value(properties, "Sürüm").StartsWith("15.") && Value(properties, "Edisyon").Contains("Express")); Assert(Value(properties, "Sahip") != "Bilgi alınamadı / yetki veya görünürlük yetersiz"); });
            Check("2 MDF/NDF/LDF logical/type/yol/boyut/max/growth", () => { Assert(properties.Files.Rows.Count == 3); foreach (var pair in new[] { new[] { "probe", data, "ROWS" }, new[] { "extra", extra, "ROWS" }, new[] { "probe_log", log, "LOG" } }) { var row = properties.Files.Rows.Cast<DataRow>().Single(r => (string)r[0] == pair[0]); Assert((string)row[1] == pair[2] && (string)row[2] == pair[1] && Decimal.Parse((string)row[3]) > 0 && row[4].ToString().Length > 0 && row[5].ToString().Length > 0); } Assert(Convert.ToDecimal(Value(properties, "Toplam boyut MiB")) == 24); });
            Check("3 Recovery/Compatibility/Collation değişmeden doğru okunur", () => Assert(Value(properties, "Recovery Model") == "SIMPLE" && Value(properties, "Compatibility Level") == "100" && Value(properties, "Collation") == Convert.ToString(Scalar(database, "SELECT DATABASEPROPERTYEX(DB_NAME(),'Collation')")) && Convert.ToInt32(Scalar("master", "SELECT compatibility_level FROM sys.databases WHERE name=" + ServerFilePaths.Literal(database))) == 100));
            Check("4 gerçek tam/diff/log yedek geçmişi", () => { Sql("master", "ALTER DATABASE " + SqlNames.Quote(database) + " SET RECOVERY FULL; BACKUP DATABASE " + SqlNames.Quote(database) + " TO DISK=" + ServerFilePaths.Literal(bak) + "; BACKUP DATABASE " + SqlNames.Quote(database) + " TO DISK=" + ServerFilePaths.Literal(bak) + " WITH DIFFERENTIAL; BACKUP LOG " + SqlNames.Quote(database) + " TO DISK=" + ServerFilePaths.Literal(bak) + ";"); var p = Wait(service.ReadAsync(options, database, CancellationToken.None)); foreach (string key in new[] { "Son tam yedek", "Son differential yedek", "Son transaction log yedeği" }) Assert(!Value(p, key).Contains("alınamadı") && !Value(p, key).Contains("bulunamadı")); });
            Check("5 gerçek tam CHECKDB", () => { var result = Wait(new DatabaseHealthService().CheckAsync(options, database, false, CancellationToken.None)); Assert(result.Status == HealthStatus.NoErrorsDetected && result.Completed, result.Report(server, database)); File.WriteAllText("TestResults/task05-checkdb-full.txt", result.Report(server, database), Encoding.UTF8); });
            Check("6 gerçek PHYSICAL_ONLY", () => { var result = Wait(new DatabaseHealthService().CheckAsync(options, database, true, CancellationToken.None)); Assert(result.Status == HealthStatus.NoErrorsDetected && result.Completed, result.Report(server, database)); });
            Check("7 olmayan test DB ve bilinmeyen metadata sıfır değildir", () => { string missing = database + "_missing"; var result = Wait(new DatabaseHealthService().CheckAsync(options, missing, false, CancellationToken.None)); Assert(result.Status == HealthStatus.Incomplete && !result.Completed, result.Report(server, missing)); var p = Wait(service.ReadAsync(options, missing, CancellationToken.None)); Assert(Value(p, "Toplam boyut MiB").Contains("Bilgi alınamadı") && p.Files.Rows.Count == 0); });
            Check("8 gerçek SQL yetki hatası — test kullanıcısı", () => { var denied = new DatabaseHealthService(async (cmd, token) => { cmd.CommandText = "USE " + SqlNames.Quote(database) + "; EXECUTE AS USER=N'TpProbe'; " + cmd.CommandText + " REVERT;"; await cmd.ExecuteNonQueryAsync(token).ConfigureAwait(false); return false; }); var result = Wait(denied.CheckAsync(options, database, false, CancellationToken.None)); Assert(result.Status == HealthStatus.PermissionDenied && !result.Completed, result.Report(server, database)); });
            Check("9 gerçek SqlCommand.Cancel — WAITFOR gecikme adaptörü", () => { using (var cancel = new CancellationTokenSource()) { var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously); var slow = new DatabaseHealthService(async (cmd, token) => { cmd.CommandText = "WAITFOR DELAY '00:00:10'; " + cmd.CommandText; var execution = cmd.ExecuteNonQueryAsync(token); entered.TrySetResult(true); await execution.ConfigureAwait(false); return false; }); var task = slow.CheckAsync(options, database, false, cancel.Token); Wait(entered.Task); cancel.Cancel(); var result = Wait(task); Assert(result.Status == HealthStatus.Cancelled && !result.Completed && result.Duration.TotalSeconds < 8, result.Report(server, database)); Assert(!ManagementOperationGate.IsBusy); } });
            Check("8 ek: beklenmeyen hata ve sonuç belirsizliği adaptörü", () => { var unexpected = new DatabaseHealthService((cmd, token) => { throw new IOException("secret raw message"); }); var result = Wait(unexpected.CheckAsync(options, database, false, CancellationToken.None)); Assert(result.Status == HealthStatus.Unknown && !result.Completed && !result.Report(server, database).Contains("secret raw message")); });
            Check("25 gerçek WinForms, log erişimi, sekmeler ve yeni ekranlar", () => Ui(database, logger, settings, table, other));
            Assert((string)Scalar("master", "SELECT user_access_desc FROM sys.databases WHERE name=" + ServerFilePaths.Literal(database)) == "MULTI_USER");
        }
        catch (Exception error) { failed++; Console.WriteLine("FAIL TASK05 fixture: " + error); }
        finally
        {
            Check("gerçek test DB temizliği", () => { if (created) { Assert(database.StartsWith("TpSqlManager_Test_", StringComparison.Ordinal)); Sql("master", "DROP DATABASE " + SqlNames.Quote(database)); } Assert(Convert.ToInt32(Scalar("master", "SELECT COUNT(*) FROM sys.databases WHERE name=" + ServerFilePaths.Literal(database))) == 0); }); SynchronizationContext.SetSynchronizationContext(null);
        }
    }
    private static void Shot(Form form, string name)
    {
        foreach (var size in new[] { new Size(1200, 700), new Size(1850, 1000) }) { form.Size = size; form.PerformLayout(); Application.DoEvents(); using (var bitmap = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size)); bitmap.Save("TestResults/task05-" + name + "-" + size.Width + ".png"); } } SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
    }
    private static void Ui(string database, LogService logger, SettingsService settings, DataTable table, DataTable other)
    {
        using (var main = new MainForm(settings))
        {
            main.Show(); Application.DoEvents(); SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            Find(typeof(MainForm), "ask").SetValue(main, new Func<string, MessageBoxButtons, DialogResult>((text, buttons) => buttons == MessageBoxButtons.YesNoCancel ? DialogResult.No : DialogResult.Yes));
            try
            {
                Field<ComboBox>(main, "serverBox").Text = options.Server; Pump((Task)Call(main, "ConnectAsync", false)); var document = (QueryDocument)Call(main, "NewQuery", "SELECT N'Korunacak Türkçe metin';", database); string text = document.Editor.Sql;
                using (var properties = new PropertiesForm(options, database) { Logger = logger }) { properties.Show(main); Application.DoEvents(); Until(() => !Field<bool>(properties, "Running")); Assert(Field<DataGridView>(properties, "values").Rows.Count >= 17, Field<TextBox>(properties, "Details").Text); Shot(properties, "properties"); Field<TabControl>(properties, "ContentTabs").SelectedIndex = 1; Shot(properties, "files"); properties.Close(); }
                var databasesTask = new DatabaseService().GetDatabasesAsync(options, CancellationToken.None); Pump(databasesTask);
                using (var health = new HealthForm(options, databasesTask.Result.ToArray(), database) { Logger = logger }) { health.Show(main); Application.DoEvents(); Pump((Task)Call(health, "RunCheckAsync")); Assert(Field<HealthResult>(health, "healthResult").Status == HealthStatus.NoErrorsDetected); var report = Field<TextBox>(health, "report"); Console.WriteLine("  Health report: Visible=" + report.Visible + " Handle=" + report.IsHandleCreated + " Bounds=" + report.Bounds + " Parent=" + report.Parent.Visible + " Chars=" + report.TextLength); Assert(report.Visible && report.Width > 100 && report.TextLength > 100); Shot(health, "health-result"); Field<TabControl>(health, "ContentTabs").SelectedIndex = 0; Shot(health, "health-options"); health.Close(); }
                using (var settingsForm = new SettingsForm(settings, settings.LoadOptions())) { settingsForm.Show(main); Shot(settingsForm, "settings"); settingsForm.Close(); }
                using (var csv = new CsvForm(new[] { table, other }, ";", 1)) { csv.Show(main); Assert(Field<ComboBox>(csv, "sets").SelectedIndex == 1); Shot(csv, "csv"); csv.Close(); }
                using (var log = new LogForm(logger)) { log.Show(main); Pump(logger.FlushAsync()); Application.DoEvents(); Shot(log, "logs"); log.Close(); }
                var serverTask = new SqlConnectionService().TestAsync(options, CancellationToken.None); Pump(serverTask);
                var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously); var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var held = new BackupRestoreService(async (cmd, token) => { if (cmd.CommandText.StartsWith("BACKUP")) { entered.TrySetResult(true); await release.Task.ConfigureAwait(false); } await cmd.ExecuteNonQueryAsync(token).ConfigureAwait(false); });
                using (var backup = new BackupForm(options, serverTask.Result, held, databasesTask.Result.ToArray(), database) { Logger = logger })
                {
                    backup.Confirmation = (message, buttons) => DialogResult.Yes; backup.Show(main); Until(() => !Field<bool>(backup, "loading")); Field<TextBox>(backup, "pathBox").Text = Path.Combine(root, "ui-backup.bak"); var operation = (Task)Call(backup, "BackupAsync");
                    try { Until(() => entered.Task.IsCompleted); Assert(Field<bool>(backup, "Running") && Field<Button>(backup, "logsButton").Enabled); Field<Button>(backup, "logsButton").PerformClick(); Application.DoEvents(); var log = backup.OwnedForms.OfType<LogForm>().Single(); Assert(log.Visible && log.Enabled); Call(log, "RefreshAsync"); Shot(log, "logs-during-backup"); log.Close(); Assert(document.Editor.Sql == text && document.Dirty); }
                    finally { release.TrySetResult(true); Pump(operation); }
                    Assert(Field<BackupRestoreResult>(backup, "backupResult").Operation.Status == ManagementStatus.Succeeded); backup.Close();
                }
                Call(main, "ApplySettings", true); Assert(document.Editor.Sql == text && document.Dirty && Field<TabControl>(main, "editorTabs").TabPages.Cast<TabPage>().Any(p => p.Tag == document));
                Shot(main, "main");
                using (var dpi = new CsvForm(new[] { other }, ";")) { dpi.Show(main); dpi.Scale(new SizeF(1.25f, 1.25f)); dpi.Size = new Size(1300, 720); dpi.PerformLayout(); Application.DoEvents(); using (var bitmap = new Bitmap(dpi.Width, dpi.Height)) { dpi.DrawToBitmap(bitmap, new Rectangle(Point.Empty, dpi.Size)); bitmap.Save("TestResults/task05-csv-simulated125.png"); } dpi.Close(); }
            }
            finally { main.Close(); SynchronizationContext.SetSynchronizationContext(null); }
        }
    }
}
