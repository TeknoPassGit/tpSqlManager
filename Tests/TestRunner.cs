using System;
using System.Data.SqlClient;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TpSqlManager.Forms;
using TpSqlManager.Helpers;
using TpSqlManager.Models;
using TpSqlManager.Services;

internal static class TestRunner
{
    private static int passed, failed;
    private static void Check(string name, Action test)
    {
        try { test(); passed++; Console.WriteLine("PASS " + name); }
        catch (Exception error) { failed++; Console.WriteLine("FAIL " + name + ": " + error); }
    }
    private static void Assert(bool condition) { if (!condition) throw new Exception("Doğrulama başarısız."); }
    private static T Field<T>(MainForm form, string name) { return (T)typeof(MainForm).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form); }
    private static void Pump(Task task)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (!task.IsCompleted) { Application.DoEvents(); Thread.Sleep(10); if (watch.Elapsed.TotalSeconds > 20) throw new TimeoutException("Arayüz testi zaman aşımı."); }
        task.GetAwaiter().GetResult();
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
    }
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Contains("--script-only")) { Application.EnableVisualStyles(); return ObjectScriptTests.Run(args[0] == "--script-only" ? null : args[0]) ? 0 : 1; }
        if (args.Contains("--task05-only")) { Application.EnableVisualStyles(); return HealthExtrasTests.Run(args[0]) ? 0 : 1; }
        if (args.Contains("--task06-only")) { Application.EnableVisualStyles(); return ReleaseTests.Run(args[0]) ? 0 : 1; }
        Directory.CreateDirectory("TestResults");
        Check("Nesne adı güvenli alıntılama", () => Assert(SqlNames.Quote("a]b") == "[a]]b]"));
        Check("Bağlantı dizesi kaçışları ve SQL Authentication", () =>
        {
            var builder = new SqlConnectionStringBuilder(new ConnectionOptions { Server = "127.0.0.1,1433", WindowsAuthentication = false, UserName = "test", Password = "x;Password=other", Encrypt = true }.BuildConnectionString("db];x"));
            Assert(builder.Password == "x;Password=other" && builder.InitialCatalog == "db];x" && !builder.IntegratedSecurity && builder.Encrypt && !builder.PersistSecurityInfo && !builder.Pooling);
        });
        Check("Windows Authentication ve adres biçimleri", () =>
        {
            foreach (var server in new[] { "localhost", ".", @".\SQLEXPRESS", @"BilgisayarAdı\Instance", "192.168.1.1", "192.168.1.1,1433" })
            {
                var builder = new SqlConnectionStringBuilder(new ConnectionOptions { Server = server, Password = "discard" }.BuildConnectionString());
                Assert(builder.DataSource == server && builder.IntegratedSecurity && builder.Password.Length == 0);
            }
        });
        Check("Boş sunucu ve hatalı süre reddi", () =>
        {
            bool rejected = false;
            try { new ConnectionOptions { Server = " " }.BuildConnectionString(); } catch (ArgumentException) { rejected = true; }
            Assert(rejected); rejected = false;
            try { new ConnectionOptions { Server = ".", Timeout = 0 }.BuildConnectionString(); } catch (ArgumentException) { rejected = true; }
            Assert(rejected);
        });
        Check("Geçmiş: on sunucu, tekrar yok, parola alanı yok", () =>
        {
            string path = Path.GetFullPath("TestResults/servers.json");
            if (File.Exists(path)) File.Delete(path);
            var settings = new SettingsService(path);
            for (int i = 0; i < 12; i++) settings.Remember("server" + i);
            settings.Remember("server11");
            Assert(settings.Load().Count == 10 && settings.Load()[0] == "server11" && !File.ReadAllText(path).Contains("Password"));
        });
        Check("Yerel örnek keşfi", () =>
        {
            var names = new SqlServerDiscoveryService().DiscoverLocalAsync().GetAwaiter().GetResult();
            Console.WriteLine("  Bulunan örnek sayısı: " + names.Length);
            Assert(names.Distinct(StringComparer.OrdinalIgnoreCase).Count() == names.Length);
        });
        Check("WinForms açılışı, 1366x768 ve 1920x1080 yerleşimi", () =>
        {
            Application.EnableVisualStyles();
            using (var form = new MainForm(new SettingsService(Path.GetFullPath("TestResults/ui-servers.json"))))
            {
                form.Show();
                foreach (var size in new[] { new Size(1300, 700), new Size(1850, 1000) })
                {
                    form.Size = size; form.PerformLayout(); Application.DoEvents();
                    Assert(form.Visible && form.ClientSize.Width > 900);
                    using (var bitmap = new Bitmap(form.Width, form.Height))
                    { form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size)); bitmap.Save("TestResults/ui-" + size.Width + ".png"); }
                }
                form.Close();
            }
        });
        if (args.Length == 0) Console.WriteLine("SKIP Gerçek SQL testi: sunucu argümanı verilmedi.");
        else Check("Gerçek SQL: bağlantı, iptal, özel test veritabanı ve tablolar", () =>
        {
            var options = new ConnectionOptions { Server = args[0], Timeout = 5 };
            var connectionService = new SqlConnectionService();
            var info = connectionService.TestAsync(options, CancellationToken.None).GetAwaiter().GetResult();
            Assert(!String.IsNullOrEmpty(info.Version));
            Console.WriteLine("  SQL sürümü: " + info.Version + "; " + info.Edition);
            using (var cancel = new CancellationTokenSource())
            {
                cancel.Cancel(); bool cancelled = false;
                try { connectionService.TestAsync(options, cancel.Token).GetAwaiter().GetResult(); } catch (OperationCanceledException) { cancelled = true; }
                Assert(cancelled);
            }
            string database = "TpSqlManager_Test_" + Guid.NewGuid().ToString("N");
            bool created = false;
            using (var connection = new SqlConnection(options.BuildConnectionString()))
            {
                connection.Open();
                try
                {
                    using (var command = connection.CreateCommand()) { command.CommandText = "CREATE DATABASE " + SqlNames.Quote(database); command.ExecuteNonQuery(); created = true; }
                    using (var testConnection = new SqlConnection(options.BuildConnectionString(database)))
                    {
                        testConnection.Open();
                        using (var command = testConnection.CreateCommand()) { command.CommandText = "CREATE TABLE dbo.[Örnek]]Tablo] (Id int NOT NULL PRIMARY KEY, Ad nvarchar(40) NULL)"; command.ExecuteNonQuery(); }
                    }
                    var service = new DatabaseService();
                    var databases = service.GetDatabasesAsync(options, CancellationToken.None).GetAwaiter().GetResult();
                    Assert(databases.Any(d => d.Name == database && d.State == "ONLINE" && d.CanAccess && !d.IsSystem));
                    var tables = service.GetTablesAsync(options, database, CancellationToken.None).GetAwaiter().GetResult();
                    Assert(tables.Count == 1 && tables[0].Schema == "dbo" && tables[0].Name == "Örnek]Tablo");
                    using (var form = new MainForm(new SettingsService(Path.GetFullPath("TestResults/ui-servers.json"))))
                    {
                        form.Show(); Application.DoEvents();
                        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                        Field<ComboBox>(form, "serverBox").Text = options.Server;
                        Pump((Task)typeof(MainForm).GetMethod("ConnectAsync", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, new object[] { false }));
                        Assert(Field<ConnectionOptions>(form, "session") != null);
                        var tree = Field<TreeView>(form, "explorer");
                        var node = tree.Nodes[0].Nodes[0].Nodes.Cast<TreeNode>().Single(n => ((DatabaseInfo)n.Tag).Name == database);
                        Assert(node.Nodes[0].Text == "Yüklemek için açın…");
                        Pump((Task)typeof(MainForm).GetMethod("ExpandDatabaseAsync", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, new object[] { node }));
                        Assert(node.Nodes.Count > 0 && node.Nodes[0].Nodes.Count == 1 && node.Nodes[0].Nodes[0].Text == "dbo.Örnek]Tablo");
                        using (var bitmap = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size)); bitmap.Save("TestResults/ui-connected.png"); }
                        typeof(MainForm).GetMethod("Disconnect", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, null);
                        Assert(Field<ConnectionOptions>(form, "session") == null && Field<TextBox>(form, "passwordBox").Text.Length == 0);
                        form.Close();
                        SynchronizationContext.SetSynchronizationContext(null);
                    }
                    Console.WriteLine("  Gerçek arayüz: bağlanma, tembel tablo yükleme ve bağlantı kesme başarılı.");
                }
                finally
                {
                    if (created && database.StartsWith("TpSqlManager_Test_", StringComparison.Ordinal))
                        using (var command = connection.CreateCommand()) { command.CommandText = "DROP DATABASE " + SqlNames.Quote(database); command.ExecuteNonQuery(); Console.WriteLine("  Yalnızca bu testin oluşturduğu veritabanı temizlendi."); }
                }
            }
        });
        bool scriptTestsSuccess = ObjectScriptTests.Run(args.Length > 0 ? args[0] : null);
        bool queryTestsSuccess = QueryTests.Run(args.Length > 0 ? args[0] : null);
        bool managementTestsSuccess = ManagementTests.Run(args.Length > 0 ? args[0] : null);
        bool backupTestsSuccess = BackupRestoreTests.Run(args.Length > 0 ? args[0] : null);
        bool extrasTestsSuccess = HealthExtrasTests.Run(args.Length > 0 ? args[0] : null);
        bool releaseTestsSuccess = ReleaseTests.Run(args.Length > 0 ? args[0] : null);
        Console.WriteLine("GÖREV01 SONUÇ: " + passed + " başarılı, " + failed + " başarısız.");
        return failed == 0 && scriptTestsSuccess && queryTestsSuccess && managementTestsSuccess && backupTestsSuccess && extrasTestsSuccess && releaseTestsSuccess ? 0 : 1;
    }
}
