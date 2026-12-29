using System;
using System.ComponentModel;
using System.Data.SqlClient;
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

internal static class ObjectScriptTests
{
    private static int passed, failed;
    private static void Assert(bool condition, string message = "Doğrulama başarısız") { if (!condition) throw new Exception(message); }
    private static void Check(string name, Action action) { try { action(); passed++; Console.WriteLine("PASS SCRIPT " + name); } catch (Exception ex) { failed++; Console.WriteLine("FAIL SCRIPT " + name + ": " + ex); } }
    private static object Call(object value, string name, params object[] args) { return value.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(value, args); }
    private static T Field<T>(object value, string name) { return (T)value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(value); }
    private static void Pump(Task task) { var until = DateTime.UtcNow.AddSeconds(30); while (!task.IsCompleted) { Application.DoEvents(); Thread.Sleep(10); if (DateTime.UtcNow > until) throw new TimeoutException(); } task.GetAwaiter().GetResult(); SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext()); }
    private static string Script(ConnectionOptions options, string database, TableInfo item, bool edit = false) { return new ObjectScriptService().BuildAsync(options, database, item, edit, CancellationToken.None).GetAwaiter().GetResult(); }
    private static void Sql(ConnectionOptions options, string database, string sql) { using (var c = new SqlConnection(options.BuildConnectionString(database))) { c.Open(); foreach (var batch in SqlText.SplitBatches(sql)) using (var cmd = c.CreateCommand()) { cmd.CommandText = batch.Text; cmd.ExecuteNonQuery(); } } }
    internal static bool Run(string server)
    {
        Check("Çevrimdışı view başlığı: yorum, CREATE/ALTER, kaçış ve yeniden adlandırma", () =>
        {
            var view = new TableInfo { Schema = "ş]ema", Name = "yeni]view", Kind = "V" };
            string tail = " ([a]) WITH SCHEMABINDING AS SELECT N'CREATE VIEW fake' AS [a];";
            foreach (var header in new[] { "CREATE VIEW", "ALTER VIEW", "CREATE OR ALTER VIEW" })
            {
                string definition = "/* CREATE VIEW yanlış /* iç */ */\r\n" + header + " [eski].[ad]" + tail;
                var created = ObjectScriptService.RewriteView(definition, view, false);
                var edited = ObjectScriptService.RewriteView(definition, view, true);
                Assert(created.EndsWith("CREATE VIEW [ş]]ema].[yeni]]view]" + tail));
                Assert(edited.EndsWith("ALTER VIEW [ş]]ema].[yeni]]view]" + tail));
            }
        });
        if (server == null) { Console.WriteLine("SKIP SCRIPT gerçek SQL ve menü entegrasyonu: sunucu yok."); return failed == 0; }
        SynchronizationContext.SetSynchronizationContext(null);
        var options = new ConnectionOptions { Server = server, Timeout = 5 };
        string database = "TpSqlManager_Test_Script_" + Guid.NewGuid().ToString("N"); bool createdDb = false;
        var item = new TableInfo { Schema = "dbo", Name = "Örnek]Tablo" };
        var viewItem = new TableInfo { Schema = "dbo", Name = "Görünüm]1", Kind = "V" };
        try
        {
            Sql(options, "master", "CREATE DATABASE " + SqlNames.Quote(database)); createdDb = true;
            Sql(options, database, @"CREATE TABLE dbo.Parent(Id int NOT NULL PRIMARY KEY);
CREATE TABLE dbo.[Örnek]]Tablo](Id bigint IDENTITY(12,3) NOT NULL CONSTRAINT PK_Probe PRIMARY KEY NONCLUSTERED, ParentId int NULL,
[Ad'ı] nvarchar(60) COLLATE Turkish_CI_AS NULL CONSTRAINT DF_Probe DEFAULT(N'Türkçe'), Amount decimal(18,4) NOT NULL,
WhenAt datetime2(3) NULL, Data varbinary(max) NULL, SparseValue int SPARSE NULL, Calculated AS (Amount*2) PERSISTED,
CONSTRAINT UQ_Probe UNIQUE CLUSTERED(Amount DESC,Id ASC), CONSTRAINT CK_Probe CHECK(Amount>=0), CONSTRAINT FK_Probe FOREIGN KEY(ParentId) REFERENCES dbo.Parent(Id));
GO
CREATE VIEW dbo.[Görünüm]]1] AS SELECT Id, N'CREATE VIEW kelimesi' AS Note FROM dbo.[Örnek]]Tablo];
GO
CREATE VIEW dbo.Secret WITH ENCRYPTION AS SELECT 1 AS N;");
            Check("Gerçek tablo CREATE: kolonlar, identity, computed, sparse ve kısıt roundtrip", () =>
            {
                string sql = Script(options, database, item);
                Assert(sql.Contains("IDENTITY(12,3)") && sql.Contains("[nvarchar](60)") && sql.Contains("[decimal](18,4)") && sql.Contains("[datetime2](3)") && sql.Contains("[varbinary](max)"));
                Assert(sql.Contains("PERSISTED") && sql.Contains("SPARSE") && sql.Contains("[Amount] DESC") && sql.Contains("[FK_Probe]"));
                Sql(options, database, "DROP VIEW dbo.[Görünüm]]1]; DROP TABLE dbo.[Örnek]]Tablo];");
                Sql(options, database, sql);
                string again = Script(options, database, item);
                Assert(sql == again, "Metadata roundtrip değişti");
                Sql(options, database, "INSERT dbo.[Örnek]]Tablo](Amount) VALUES(1.25);");
                using (var c = new SqlConnection(options.BuildConnectionString(database))) { c.Open(); using (var cmd = c.CreateCommand()) { cmd.CommandText = "SELECT Id FROM dbo.[Örnek]]Tablo]"; Assert(Convert.ToInt64(cmd.ExecuteScalar()) == 12); } }
                Sql(options, database, "CREATE VIEW dbo.[Görünüm]]1] AS SELECT Id, N'CREATE VIEW kelimesi' AS Note FROM dbo.[Örnek]]Tablo];");
            });
            Check("Gerçek tablo ALTER: yalnızca yorumlu şablon, mevcut tipler", () =>
            {
                string sql = Script(options, database, item, true);
                Assert(sql.Contains("-- ALTER TABLE [dbo].[Örnek]]Tablo] ALTER COLUMN [Ad'ı] [nvarchar](60)"));
                Assert(!sql.Contains("ALTER COLUMN [Calculated]") && !sql.Contains("ALTER COLUMN [Id]"));
                Assert(SqlText.SplitBatches(sql).Count == 1, "ALTER şablonu yürütülebilir DDL içeriyor");
            });
            Check("Gerçek view CREATE/ALTER ve güncel ad, ANSI ayarları", () =>
            {
                string sql = Script(options, database, viewItem);
                Assert(sql.Contains("SET ANSI_NULLS ON") && sql.Contains("SET QUOTED_IDENTIFIER ON"));
                Sql(options, database, "DROP VIEW dbo.[Görünüm]]1];"); Sql(options, database, sql);
                Sql(options, database, Script(options, database, viewItem, true));
                Sql(options, database, "EXEC sp_rename N'dbo.[Görünüm]]1]',N'Yeni]View',N'OBJECT';");
                var renamed = new TableInfo { Schema = "dbo", Name = "Yeni]View", Kind = "V" };
                string alter = Script(options, database, renamed, true);
                Assert(alter.Contains("ALTER VIEW [dbo].[Yeni]]View]")); Sql(options, database, alter);
                Sql(options, database, "EXEC sp_rename N'dbo.[Yeni]]View]',N'Görünüm]1',N'OBJECT';");
            });
            Check("Şifreli view, eksik nesne ve iptal kontrollü reddi", () =>
            {
                bool denied = false;
                try { Script(options, database, new TableInfo { Schema = "dbo", Name = "Secret", Kind = "V" }); } catch (InvalidOperationException ex) { denied = ex.Message.Contains("şifreli"); } Assert(denied);
                denied = false; try { Script(options, database, new TableInfo { Schema = "dbo", Name = "Missing" }); } catch (InvalidOperationException) { denied = true; } Assert(denied);
                using (var cts = new CancellationTokenSource()) { cts.Cancel(); denied = false; try { new ObjectScriptService().BuildAsync(options, database, item, false, cts.Token).GetAwaiter().GetResult(); } catch (OperationCanceledException) { denied = true; } Assert(denied); }
            });
            Check("Gerçek WinForms gezgin: view Tag, menü görünürlüğü, CREATE/ALTER yeni sekme", () =>
            {
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                string settingsPath = Path.GetFullPath("TestResults/script-settings.json");
                try
                {
                    using (var form = new MainForm(new SettingsService(settingsPath)))
                    {
                        form.Show(); Application.DoEvents(); SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext()); Field<ComboBox>(form, "serverBox").Text = server; Pump((Task)Call(form, "ConnectAsync", false));
                        Assert(Field<ConnectionOptions>(form, "session") != null, Field<TextBox>(form, "messages").Text);
                        var tree = Field<TreeView>(form, "explorer");
                        var dbNode = tree.Nodes[0].Nodes[0].Nodes.Cast<TreeNode>().First(n => (n.Tag as DatabaseInfo)?.Name == database);
                        Pump((Task)Call(form, "ExpandNodeAsync", dbNode));
                        var folder = dbNode.Nodes.Cast<TreeNode>().First(n => (n.Tag as ObjectFolder)?.Kind == "V");
                        Pump((Task)Call(form, "ExpandNodeAsync", folder));
                        var view = folder.Nodes.Cast<TreeNode>().First(n => (n.Tag as TableInfo)?.Name == viewItem.Name);
                        Assert(((TableInfo)view.Tag).Kind == "V");
                        var menu = tree.ContextMenuStrip;
                        foreach (var target in new[] { view, new TreeNode("Table") { Tag = item }, new TreeNode("Procedure") { Tag = new TableInfo { Schema = "dbo", Name = "P", Kind = "P" } }, folder })
                        {
                            if (target.Parent == null) dbNode.Nodes.Add(target);
                            tree.SelectedNode = target;
                            var args = new CancelEventArgs(); typeof(ContextMenuStrip).GetMethod("OnOpening", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(menu, new object[] { args });
                            bool expected = target.Tag is TableInfo && ((TableInfo)target.Tag).Kind != "P";
                            Assert(menu.Items.Cast<ToolStripItem>().First(i => i.Text == "CREATE SQL kodunu aç").Available == expected);
                            if (expected)
                            {
                                foreach (bool edit in new[] { false, true })
                                {
                                    Pump((Task)Call(form, "ObjectScriptAsync", edit));
                                    var doc = (QueryDocument)form.GetType().GetProperty("ActiveDocument", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);
                                    Assert(doc.Database == database && doc.Result == null && !doc.Running);
                                    Assert(doc.Editor.Sql.Contains(edit ? "ALTER" : "CREATE"));
                                }
                            }
                        }
                        form.GetType().GetField("ask", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(form, new Func<string, MessageBoxButtons, DialogResult>((t, b) => DialogResult.No)); form.Close();
                    }
                }
                finally { if (File.Exists(settingsPath)) File.Delete(settingsPath); SynchronizationContext.SetSynchronizationContext(null); }
            });
        }
        catch (Exception ex) { failed++; Console.WriteLine("FAIL SCRIPT hazırlık: " + ex); }
        finally { if (createdDb) { try { Sql(options, "master", "ALTER DATABASE " + SqlNames.Quote(database) + " SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE " + SqlNames.Quote(database)); } catch (Exception ex) { failed++; Console.WriteLine("FAIL SCRIPT temizleme: " + ex.Message); } } }
        Console.WriteLine("SCRIPT SONUÇ: " + passed + " başarılı, " + failed + " başarısız.");
        return failed == 0;
    }
}
