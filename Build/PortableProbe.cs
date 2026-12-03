// Standalone release validation harness. Not included in the portable product.
// No reference to the development application: load the exact packaged EXE.
using System;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
internal static class PortableProbe
{
    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool PrintWindow(IntPtr window, IntPtr destination, uint flags);
    private static string database, reportPath, server, exePath; private static bool created; private static int exitCode = 1;
    private static void Assert(bool value, string message) { if (!value) throw new Exception(message); }
    private static FieldInfo Find(Type type, string name) { while (type != null) { var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic); if (field != null) return field; type = type.BaseType; } throw new Exception(name); }
    private static object Field(object value, string name) { return Find(value.GetType(), name).GetValue(value); }
    private static object Property(object value, string name) { return value.GetType().GetProperty(name).GetValue(value); }
    private static object Call(object value, string name, params object[] args) { return value.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(value, args); }
    private static void Record(string text) { Console.WriteLine(text); File.AppendAllText(reportPath, text + Environment.NewLine, new System.Text.UTF8Encoding(true)); }
    private static void Sql(string text)
    {
        var builder = new SqlConnectionStringBuilder { DataSource = server, IntegratedSecurity = true, Pooling = false, ConnectTimeout = 5 };
        using (var connection = new SqlConnection(builder.ConnectionString)) { connection.Open(); using (var command = connection.CreateCommand()) { command.CommandText = text; command.ExecuteNonQuery(); } }
    }
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            string package = Path.GetFullPath(args[0]); reportPath = Path.GetFullPath(args[1]); server = args[2]; exePath = Path.Combine(package, "TpSqlManager.exe");
            Assert(Directory.GetFiles(package).Select(Path.GetFileName).OrderBy(s => s).SequenceEqual(new[] { "KULLANIM_KILAVUZU.txt", "LICENSE.txt", "TpSqlManager.exe", "TpSqlManager.exe.config" }.OrderBy(s => s)), "Paket dosya listesi beklenenden farklı.");
            File.WriteAllText(reportPath, "Portable 1.0.0 probe\r\n", new System.Text.UTF8Encoding(true));
            Record("Package=" + package); Record("WorkingDirectory=" + Environment.CurrentDirectory);
            bool elevated = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); Record("WindowsAdmin=" + elevated); Assert(!elevated, "Normal kullanıcı testi yükseltilmiş token ile çalıştırılamaz.");
            var assembly = Assembly.LoadFrom(exePath); Assert(String.Equals(assembly.Location, exePath, StringComparison.OrdinalIgnoreCase), "Geliştirme assembly'si yüklendi."); Record("LoadedAssembly=" + assembly.Location);
            database = "TpSqlManager_Test_Portable_" + Guid.NewGuid().ToString("N"); Sql("CREATE DATABASE [" + database + "]"); created = true; Sql("USE [" + database + "]; CREATE TABLE dbo.Probe(Id int PRIMARY KEY,Note nvarchar(50)); INSERT dbo.Probe VALUES(7,N'Taşınabilir Türkçe');");
            EventHandler probe = null;
            probe = async (s, e) =>
                {
                    var main = Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.GetType().FullName == "TpSqlManager.Forms.MainForm"); if (main == null) return; Application.Idle -= probe;
                    try { await VerifyMainAsync(main); exitCode = 0; }
                    catch (Exception error) { Record("FAIL " + error); exitCode = 1; }
                    finally { main.Close(); }
                };
            Application.Idle += probe;
            try { assembly.EntryPoint.Invoke(null, null); } finally { Application.Idle -= probe; }
            Assert(exitCode == 0, "Paket giriş noktası testleri başarısız."); Record("PASS gerçek Program.Main ve normal WinForms kapanışı");
            // Launch the actual product process too; no UI Automation or input injection.
            using (var process = Process.Start(new ProcessStartInfo(exePath) { WorkingDirectory = package, UseShellExecute = true, WindowStyle = ProcessWindowStyle.Normal }))
            {
                try
                {
                    process.WaitForInputIdle(10000); var until = DateTime.UtcNow.AddSeconds(10);
                    do { process.Refresh(); if (process.MainWindowHandle != IntPtr.Zero) break; Thread.Sleep(100); } while (DateTime.UtcNow < until && !process.HasExited);
                    Assert(!process.HasExited && process.Responding && process.MainWindowTitle == "TeknoPass SQL Manager 1.0.0", "Gerçek paket EXE penceresi doğrulanamadı.");
                    Assert(process.CloseMainWindow() && process.WaitForExit(10000) && process.ExitCode == 0, "Gerçek EXE normal kapanmadı."); Record("PASS ayrı TpSqlManager.exe süreci: pencere/yanıt/normal kapanış/exit 0");
                }
                finally { process.Refresh(); if (!process.HasExited) process.Kill(); }
            }
        }
        catch (Exception error) { if (reportPath != null) Record("FAIL " + error); else Console.WriteLine(error); exitCode = 1; }
        finally
        {
            if (created) try { Assert(database.StartsWith("TpSqlManager_Test_", StringComparison.Ordinal), "Temizlik DB kapsamı hatalı."); Sql("DROP DATABASE [" + database + "]"); Record("PASS yalnız bu testin oluşturduğu veritabanı temizlendi"); } catch (Exception error) { Record("FAIL cleanup " + error); exitCode = 1; }
        }
        return exitCode;
    }
    private static async Task VerifyMainAsync(Form main)
    {
        Assert(main.Text == "TeknoPass SQL Manager 1.0.0", "Başlık/sürüm hatalı."); ((ComboBox)Field(main, "serverBox")).Text = server;
        await CaptureHeaderAsync(main, "enabled");
        await (Task)Call(main, "ConnectAsync", false); Assert(Field(main, "session") != null, "Paket SQL bağlantısı kurulamadı.");
        await CaptureHeaderAsync(main, "disabled");
        var tree = (TreeView)Field(main, "explorer"); Assert(tree.Nodes.Count == 1 && tree.Nodes[0].Nodes[0].Nodes.Count > 0, "Veritabanları listelenmedi."); Record("PASS paket kodu: SQL bağlantısı ve veritabanı listesi");
        var document = Call(main, "NewQuery", "SELECT Id,Note FROM dbo.Probe;", database); await (Task)Call(main, "ExecuteActiveAsync");
        var result = Property(document, "Result"); Assert((string)Property(result, "Status") == "Başarılı", "Paket SELECT başarısız."); var tables = (System.Collections.IEnumerable)Property(result, "Tables"); var table = tables.Cast<DataTable>().Single(); Assert((int)table.Rows[0][0] == 7 && (string)table.Rows[0][1] == "Taşınabilir Türkçe", "Paket SELECT verisi eşleşmedi."); Record("PASS paket kodu: özel test veritabanında SELECT ve Türkçe sonuç");
        var editor = Property(document, "Editor"); document.GetType().GetProperty("SavedText").SetValue(document, Property(editor, "Sql"));
        var preferences = Field(main, "settingsService"); var settings = Field(main, "appSettings"); int beforeLimit = (int)Property(settings, "RowLimit"); Call(preferences, "SaveOptions", settings, null); var loaded = Call(preferences, "LoadOptions"); Assert((int)Property(loaded, "RowLimit") == beforeLimit, "Ayarlar korunmadı.");
        string dataDirectory = (string)Property(preferences, "DataDirectory"); Assert(!dataDirectory.StartsWith(Path.GetDirectoryName(exePath), StringComparison.OrdinalIgnoreCase), "Ayarlar EXE dizinine bağlı."); Assert(File.Exists(Path.Combine(dataDirectory, "servers.json")), "Ayarlar yazılmadı."); Record("PASS paket kodu: LocalAppData ayar kaydı/yeniden yükleme; var olan değerler korunuyor");
        var logs = Field(main, "logService"); await (Task)Call(logs, "FlushAsync"); var files = (string[])Call(logs, "Files"); Assert(files.Length > 0 && !(bool)Property(logs, "WriteFailed"), "Paket log kaydı başarısız."); Assert(files.Any(file => File.ReadAllText(file).Contains(database)), "Bu paket SELECT işleminin güvenli log kaydı bulunamadı."); Record("PASS paket kodu: erişilebilir günlük ve bu çalıştırmaya ait sorgu kaydı");
        Call(main, "Disconnect"); Assert(Field(main, "session") == null, "Paket bağlantısı kapanmadı."); Record("PASS paket kodu: SQL bağlantısı kesildi");
    }
    private static async Task CaptureHeaderAsync(Form main, string state)
    {
        await Task.Delay(250); main.Update();
        var size = new System.Drawing.Size(System.Math.Min(main.ClientSize.Width, 1400), System.Math.Min(250, main.ClientSize.Height));
        using (var bitmap = new System.Drawing.Bitmap(size.Width, size.Height))
        using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
        {
            // Capture only our window, even when another application occludes it.
            IntPtr destination = graphics.GetHdc();
            try { Assert(PrintWindow(main.Handle, destination, 3), "Uygulama penceresi yakalanamadı."); }
            finally { graphics.ReleaseHdc(destination); }
            bitmap.Save(Path.Combine(Path.GetDirectoryName(reportPath), Path.GetFileNameWithoutExtension(reportPath) + "-" + state + "-screen.png"));
        }
        Record("PASS canlı pencere başlığı ekran görüntüsü: " + state);
    }
}
