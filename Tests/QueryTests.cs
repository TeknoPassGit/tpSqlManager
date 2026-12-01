using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TpSqlManager.Controls;
using TpSqlManager.Forms;
using TpSqlManager.Helpers;
using TpSqlManager.Models;
using TpSqlManager.Services;

internal static class QueryTests
{
    private static int passed, failed;
    private static void Check(string name, Action test)
    {
        try { test(); passed++; Console.WriteLine("PASS TASK02 " + name); }
        catch (Exception error) { failed++; Console.WriteLine("FAIL TASK02 " + name + ": " + error); }
    }
    private static void Assert(bool condition, string reason = "Doğrulama başarısız") { if (!condition) throw new Exception(reason); }
    private static T Field<T>(object target, string name) { return (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target); }
    private static object Call(object target, string method, params object[] args) { return target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args); }
    private static void Pump(Task task)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (!task.IsCompleted) { Application.DoEvents(); Thread.Sleep(10); if (watch.Elapsed.TotalSeconds > 25) throw new TimeoutException("UI test timeout"); }
        task.GetAwaiter().GetResult(); SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
    }
    private static QueryResult Exec(QueryExecutionService service, string database, string sql, int limit = 10000, int timeout = 10)
    { return service.ExecuteAsync(sql, database, timeout, limit, CancellationToken.None).GetAwaiter().GetResult(); }
    private static void Success(QueryResult result) { Assert(result.Status == "Başarılı", result.Status + ": " + String.Join(" | ", result.Messages)); }
    private static void Command(SqlConnection connection, string sql) { using (var command = connection.CreateCommand()) { command.CommandText = sql; command.ExecuteNonQuery(); } }

    internal static bool Run(string server)
    {
        Check("07 GO, metin, kaçış, tanımlayıcı ve iç içe yorumlar", () =>
        {
            string text = "SELECT N'GO\nGO\n''GO''';\n/* GO\n /* GO */\nGO\n*/\nSELECT [GO], \"GO\"; -- GO\nGO -- separator\nSELECT 2;\nGO\n";
            var batches = SqlText.SplitBatches(text);
            Assert(batches.Count == 2 && batches[0].Text.Contains("SELECT [GO]") && batches[1].Text == "SELECT 2;\n");
            Assert(batches[1].StartLine == 10);
            bool rejected = false; try { SqlText.SplitBatches("SELECT 1\nGO 2\n"); } catch (ArgumentException) { rejected = true; } Assert(rejected);
        });
        Check("19 WHERE uyarıları; alt sorgu WHERE ve yorumlar", () =>
        {
            Assert(SqlText.GetRisks("UPDATE dbo.t SET a='WHERE'; -- WHERE\nDELETE FROM dbo.t;").Count == 2);
            Assert(SqlText.GetRisks("UPDATE dbo.t SET a=(SELECT x FROM dbo.x WHERE id=1);").Any());
            Assert(SqlText.GetRisks("UPDATE dbo.t SET a=2 WHERE id=1; DELETE FROM dbo.t WHERE id=2").Count == 0);
            Assert(SqlText.GetRisks("UPDATE dbo.t SET a=2; DELETE FROM dbo.t WHERE id=2").Count == 1);
            Assert(SqlText.GetRisks("SELECT 'DROP TABLE x', [DELETE], \"TRUNCATE\"; /* UPDATE t */").Count == 0);
        });
        Check("20 DROP/TRUNCATE ve dinamik SQL uyarıları", () =>
        {
            Assert(SqlText.GetRisks("DROP TABLE [x]; TRUNCATE TABLE [y];").Count == 2);
            Assert(SqlText.GetRisks("EXEC(N'DELETE FROM t')").Any());
        });
        Check("02 seçili metin ve satır ofseti", () =>
        {
            using (var editor = new SqlEditor())
            {
                editor.Sql = "SELECT 0;\nSELECT 42;\nSELECT 9;";
                editor.TextBox.Select(10, 10); Assert(editor.ExecutionSql == "SELECT 42;" && editor.ExecutionLineOffset == 1);
                editor.TextBox.Select(0, 0); Assert(editor.ExecutionSql == editor.Sql);
            }
        });
        Check("18 UTF-8/UTF-16 SQL dosyası aç/kaydet", () =>
        {
            string path = Path.GetFullPath("TestResults/task02.sql");
            string sql = "SELECT N'İıŞşĞğÜüÖöÇç';\r\nGO\r\n";
            SqlFileService.Write(path, sql); Assert(SqlFileService.Read(path) == sql);
            File.WriteAllText(path, sql, System.Text.Encoding.Unicode); Assert(SqlFileService.Read(path) == sql);
        });
        Check("Editör: renklendirme, undo/redo, satır numaraları", () =>
        {
            using (var editor = new SqlEditor())
            {
                editor.CreateControl(); editor.Sql = "SELECT 1"; editor.Sql = "SELECT 2"; editor.Highlight();
                editor.UndoText(); Assert(editor.Sql == "SELECT 1"); editor.RedoText(); Assert(editor.Sql == "SELECT 2");
                editor.TextBox.Select(0, 6); editor.Highlight(); Assert(editor.TextBox.SelectionLength == 6);
                Assert(editor.TextBox.Font.Name == "Consolas" && !editor.TextBox.WordWrap);
            }
        });
        if (server == null) { Console.WriteLine("SKIP TASK02 Gerçek SQL ve arayüz entegrasyonu: sunucu belirtilmedi."); return failed == 0; }
        SynchronizationContext.SetSynchronizationContext(null);
        var options = new ConnectionOptions { Server = server, Timeout = 5 };
        string database = "TpSqlManager_Test_" + Guid.NewGuid().ToString("N");
        bool created = false;
        try
        {
            using (var admin = new SqlConnection(options.BuildConnectionString()))
            {
                admin.Open();
                try
                {
                    Command(admin, "CREATE DATABASE " + SqlNames.Quote(database)); created = true;
                    using (var setup = new SqlConnection(options.BuildConnectionString(database)))
                    {
                        setup.Open();
                        Command(setup, "CREATE TABLE dbo.[Örnek]]Tablo] ([No]]Id] int IDENTITY PRIMARY KEY, [Ad'ı] nvarchar(60) NULL, Tutar decimal(18,4), Tarih datetime NULL)");
                        Command(setup, "CREATE VIEW dbo.[Görünüm]]1] AS SELECT [No]]Id] FROM dbo.[Örnek]]Tablo]");
                        Command(setup, "CREATE PROCEDURE dbo.[İşlem]]1] AS SELECT 7 AS N");
                    }
                    using (var service = new QueryExecutionService(options, database, Guid.NewGuid()))
                    {
                        Check("01 normal SELECT", () => { var r = Exec(service, database, "SELECT 42 AS N;"); Success(r); Assert((int)r.Tables[0].Rows[0][0] == 42); });
                        Check("03-04 INSERT UPDATE DELETE ve etkilenen sayı", () =>
                        {
                            var r = Exec(service, database, "INSERT dbo.[Örnek]]Tablo] ([Ad'ı],Tutar) VALUES(N'Öğrenci',1.25); UPDATE dbo.[Örnek]]Tablo] SET Tutar=2.5 WHERE [No]]Id]=1; DELETE dbo.[Örnek]]Tablo] WHERE [No]]Id]=1;");
                            Success(r); Assert(r.HasAffectedCount && r.AffectedRows == 3, "Affected=" + r.AffectedRows);
                        });
                        Check("05 çoklu sonuç, yinelenen/adsız sütun başlıkları", () =>
                        {
                            var r = Exec(service, database, "SELECT 1 AS A, 2 AS A, 3; SELECT 4 AS B;"); Success(r);
                            Assert(r.Tables.Count == 2 && r.DisplayedRows == 2 && r.Tables[0].Columns[1].Caption == "A");
                        });
                        Check("06 GO ile batch ve satır bilgisi", () => { var r = Exec(service, database, "SELECT 1;\nGO\nSELECT 2;"); Success(r); Assert(r.TotalBatches == 2 && r.CompletedBatches == 2); });
                        Check("07 gerçek SQL: metin ve yorum içindeki GO", () =>
                        { var r = Exec(service, database, "SELECT N'GO\nGO' AS T;\n/* GO\nGO\n*/\nGO -- ayırıcı\nSELECT N'GO' AS T;"); Success(r); Assert(r.Tables.Count == 2); });
                        Check("08 PRINT ve bilgi/uyarı mesajı", () =>
                        { var r = Exec(service, database, "PRINT N'İşlem başladı'; RAISERROR(N'Uyarı örneği',10,1); SELECT 1;"); Success(r); Assert(r.Messages.Any(m => m.Contains("İşlem başladı")) && r.Messages.Any(m => m.Contains("Uyarı örneği"))); });
                        Check("09 hatalı SQL, hata numarası/orijinal satır", () =>
                        { var r = Exec(service, database, "SELECT 1;\nGO\nSELECT FROM;"); Assert(r.Status == "Başarısız" && r.ErrorNumber == 156 && r.ErrorLine == 3 && r.CompletedBatches == 1 && r.Messages.Any(), "Number=" + r.ErrorNumber + ", line=" + r.ErrorLine); });
                        Check("10 olmayan tablo", () =>
                        { var r = Exec(service, database, "SELECT * FROM dbo.TableDoesNotExist;"); Assert(r.Status == "Başarısız" && r.ErrorNumber == 208); });
                        Check("11 uzun sorgu iptali ve 12 aynı sekmede ikinci sorgu engeli", () =>
                        {
                            using (var cancellation = new CancellationTokenSource())
                            {
                                var task = service.ExecuteAsync("WAITFOR DELAY '00:00:15'; SELECT 1;", database, 30, 100, cancellation.Token);
                                bool denied = false; try { service.ExecuteAsync("SELECT 2;", database, 30, 100, CancellationToken.None); } catch (InvalidOperationException) { denied = true; }
                                Assert(denied); Thread.Sleep(250); cancellation.Cancel(); var r = task.GetAwaiter().GetResult(); Assert(r.Status == "İptal edildi");
                            }
                            Success(Exec(service, database, "SELECT 3;"));
                        });
                        Check("İptal tamamlanmış ifadeleri geri almaz", () =>
                        {
                            using (var cancellation = new CancellationTokenSource())
                            {
                                var task = service.ExecuteAsync("CREATE TABLE #beforeCancel(N int); INSERT #beforeCancel VALUES(17); WAITFOR DELAY '00:00:10';", database, 30, 100, cancellation.Token);
                                Thread.Sleep(350); cancellation.Cancel(); Assert(task.GetAwaiter().GetResult().Status == "İptal edildi");
                            }
                            var r = Exec(service, database, "SELECT N FROM #beforeCancel;"); Success(r); Assert((int)r.Tables[0].Rows[0][0] == 17);
                        });
                        Check("Sorgu zaman aşımı başarı olarak raporlanmaz", () => { var r = Exec(service, database, "WAITFOR DELAY '00:00:05';", timeout: 1); Assert(r.Status == "Başarısız" && r.ErrorNumber == -2); });
                        Check("13 bağımsız sekmeler ve 21 aynı oturumda geçici tablo", () =>
                        {
                            Success(Exec(service, database, "CREATE TABLE #tmp (N int); INSERT #tmp VALUES (7);\nGO\nSELECT N FROM #tmp;"));
                            var a = Exec(service, database, "SELECT N FROM #tmp;"); Success(a); Assert((int)a.Tables[0].Rows[0][0] == 7);
                            using (var other = new QueryExecutionService(options, database, Guid.NewGuid()))
                            {
                                var r = Exec(other, database, "SELECT * FROM #tmp;"); Assert(r.Status == "Başarısız" && r.ErrorNumber == 208);
                                var slow = service.ExecuteAsync("WAITFOR DELAY '00:00:02'; SELECT 1;", database, 10, 100, CancellationToken.None);
                                var watch = System.Diagnostics.Stopwatch.StartNew(); Success(Exec(other, database, "SELECT 2;")); Assert(watch.Elapsed.TotalSeconds < 1.5); Success(slow.GetAwaiter().GetResult());
                            }
                        });
                        Check("14-16 NULL Türkçe özel adlar tarih/ondalık", () =>
                        {
                            var r = Exec(service, database, "SELECT CAST(NULL AS nvarchar(20)) AS [Boş]]değer], N'' AS [Boş metin], N'İıŞşĞğÜüÖöÇç' AS [Türkçe], CAST(1234.5678 AS decimal(18,4)) AS Tutar, CONVERT(datetime,'20261201',112) AS Tarih;"); Success(r);
                            Assert(r.Tables[0].Rows[0][0] == DBNull.Value && (string)r.Tables[0].Rows[0][1] == "" && (string)r.Tables[0].Rows[0][2] == "İıŞşĞğÜüÖöÇç" && (decimal)r.Tables[0].Rows[0][3] == 1234.5678m && ((DateTime)r.Tables[0].Rows[0][4]).Year == 2026);
                        });
                        Check("17 ve 25 satır sınırından sonraki sonuçlar/batch", () =>
                        {
                            var r = Exec(service, database, "SELECT TOP (12000) a.object_id FROM sys.all_objects a CROSS JOIN sys.all_objects b; SELECT 99;\nGO\nCREATE TABLE #afterLimit (N int); INSERT #afterLimit VALUES(88); SELECT N FROM #afterLimit;", 10000);
                            Success(r); Assert(r.Limited && r.DisplayedRows == 10000 && r.ReadRows == 12002 && r.Tables.Count == 3 && r.CompletedBatches == 2);
                            var after = Exec(service, database, "SELECT N FROM #afterLimit;"); Success(after); Assert((int)after.Tables[0].Rows[0][0] == 88);
                        });
                        Check("Büyük hücre ve sonuç kümesi bütçesi", () =>
                        {
                            var r = Exec(service, database, "SELECT REPLICATE(CAST(N'Ö' AS nvarchar(max)), 100000) AS Huge, CAST(0x1234 AS varbinary(max)) AS B;"); Success(r);
                            Assert(r.Limited && ((string)r.Tables[0].Rows[0][0]).Length == QueryExecutionService.CellCharacterLimit && ((string)r.Tables[0].Rows[0][0]).EndsWith("… [kesildi]") && (string)r.Tables[0].Rows[0][1] == "0x1234");
                            r = Exec(service, database, String.Concat(Enumerable.Repeat("SELECT 1;", 105))); Success(r); Assert(r.Tables.Count == 100 && r.ReadRows == 105 && r.Limited);
                        });
                        Check("64 MiB veri bütçesi sonraki ifadeyi engellemez", () =>
                        {
                            var r = Exec(service, database, "SELECT TOP (1100) REPLICATE(CAST(N'X' AS nvarchar(max)),32768) AS Big FROM sys.all_objects a CROSS JOIN sys.all_objects b;\nGO\nCREATE TABLE #budget(N int); INSERT #budget VALUES(77);", 10000);
                            Success(r); long chars = r.Tables[0].Rows.Cast<DataRow>().Sum(row => (long)((string)row[0]).Length);
                            Assert(r.Limited && r.ReadRows == 1100 && r.DisplayedRows < 1100 && chars * 2 < QueryExecutionService.MemoryLimit);
                            var after = Exec(service, database, "SELECT N FROM #budget;"); Success(after); Assert((int)after.Tables[0].Rows[0][0] == 77);
                        });
                        Check("22 açık transaction sayımı, kullanıcı ROLLBACK", () =>
                        { var r = Exec(service, database, "BEGIN TRAN; SELECT @@TRANCOUNT;"); Success(r); Assert(r.TransactionCount == 1); r = Exec(service, database, "SELECT @@TRANCOUNT;"); Success(r); Assert((int)r.Tables[0].Rows[0][0] == 1 && r.TransactionCount == 1); r = Exec(service, database, "ROLLBACK;"); Success(r); Assert(r.TransactionCount == 0); });
                        Check("24 ilk batch başarılı sonraki başarısız: kısmi sonuç", () =>
                        { var r = Exec(service, database, "CREATE TABLE #partial(N int); INSERT #partial VALUES(3); SELECT 1;\nGO\nSELECT * FROM dbo.NoSuchTable;"); Assert(r.Status == "Başarısız" && r.CompletedBatches == 1 && r.Tables.Count == 1 && r.Messages.Any(m => m.Contains("kısmen"))); var after = Exec(service, database, "SELECT N FROM #partial"); Success(after); Assert((int)after.Tables[0].Rows[0][0] == 3); });
                        Check("CREATE ALTER EXEC DBCC ve kontrollü DROP", () =>
                        { Success(Exec(service, database, "CREATE TABLE #ddl(N int); ALTER TABLE #ddl ADD X int; EXEC dbo.[İşlem]]1]; DBCC CHECKTABLE ('[dbo].[Örnek]]Tablo]') WITH NO_INFOMSGS; DROP TABLE #ddl;")); });
                    }
                    Check("Gezgin kolonları, PK, views/procedures ve güvenli şablonlar", () =>
                    {
                        var db = new DatabaseService(); var table = new TableInfo { Schema = "dbo", Name = "Örnek]Tablo" };
                        var columns = db.GetColumnsAsync(options, database, table, CancellationToken.None).GetAwaiter().GetResult();
                        Assert(columns.Count == 4 && columns[0].PrimaryKey && columns[0].Identity && columns[1].Nullable && columns[1].DataType == "nvarchar(60)");
                        Assert(db.GetObjectsAsync(options, database, "V", CancellationToken.None).GetAwaiter().GetResult().Any(o => o.Name == "Görünüm]1"));
                        Assert(db.GetObjectsAsync(options, database, "P", CancellationToken.None).GetAwaiter().GetResult().Any(o => o.Name == "İşlem]1"));
                        Assert(QueryTemplateService.Build("INSERT", table, columns).Contains("[Ad'ı]") && !QueryTemplateService.Build("INSERT", table, columns).Contains("[No]]Id]"));
                        Assert(QueryTemplateService.Build("UPDATE", table, columns).Contains("WHERE 1 = 0"));
                    });
                    Check("Gerçek UI: sorgu, seçim, onaylar, transaction, dosya, yeniden bağlanma ve ekranlar", () => Ui(options, database));
                }
                finally
                {
                    if (created && database.StartsWith("TpSqlManager_Test_", StringComparison.Ordinal))
                        Command(admin, "DROP DATABASE " + SqlNames.Quote(database));
                    Console.WriteLine("TASK02 yalnızca bu çalıştırmaya ait test veritabanı temizlendi.");
                }
            }
        }
        catch (Exception error) { failed++; Console.WriteLine("FAIL TASK02 entegrasyon altyapısı/temizleme: " + error); }
        Console.WriteLine("TASK02 SONUÇ: " + passed + " başarılı, " + failed + " başarısız."); return failed == 0;
    }

    private static void Ui(ConnectionOptions options, string database)
    {
        using (var form = new MainForm(new SettingsService(Path.GetFullPath("TestResults/task02-ui-servers.json"))))
        {
            var askField = typeof(MainForm).GetField("ask", BindingFlags.Instance | BindingFlags.NonPublic);
            int prompts = 0; string lastPrompt = ""; DialogResult response = DialogResult.No;
            askField.SetValue(form, new Func<string, MessageBoxButtons, DialogResult>((text, buttons) => { prompts++; lastPrompt = text; return response; }));
            form.Show(); Application.DoEvents(); SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            try
            {
                Field<ComboBox>(form, "serverBox").Text = options.Server; Pump((Task)Call(form, "ConnectAsync", false));
                var tabs = Field<TabControl>(form, "editorTabs");
                var doc = (QueryDocument)Call(form, "NewQuery", "SELECT 0;\nSELECT N'İıŞşĞğÜüÖöÇç' AS [Ad], CAST(NULL AS int) AS [NULL], CAST(1234.5678 AS decimal(18,4)) AS Tutar, CONVERT(datetime,'20261201',112) AS Tarih;\nSELECT 9;", database);
                int start = doc.Editor.Sql.IndexOf("SELECT N'"); int length = doc.Editor.Sql.IndexOf("\nSELECT 9") - start; doc.Editor.TextBox.Select(start, length);
                Pump((Task)Call(form, "ExecuteActiveAsync")); Success(doc.Result); Assert(doc.Result.Tables.Count == 1 && (string)doc.Result.Tables[0].Rows[0][0] == "İıŞşĞğÜüÖöÇç");
                var sets = Field<TabControl>(form, "resultSets"); var grid = (DataGridView)sets.TabPages[0].Controls[0];
                Assert(grid.ReadOnly && !grid.AllowUserToAddRows && grid.RowCount == 1 && grid.ClipboardCopyMode == DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText && grid.DefaultCellStyle.NullValue.ToString() == "NULL");
                grid.SelectAll(); string copied = grid.GetClipboardContent().GetText(); Assert(copied.Contains("İıŞşĞğÜüÖöÇç") && copied.Contains("NULL")); grid.ClearSelection();
                doc.Editor.TextBox.Select(0, 0); doc.Editor.Highlight();
                foreach (var size in new[] { new Size(1366, 768), new Size(1920, 1080) })
                {
                    form.Size = size; form.PerformLayout(); Application.DoEvents();
                    Assert(!((FlowLayoutPanel)Field<NumericUpDown>(form, "rowLimitBox").Parent).VerticalScroll.Visible, "Sorgu araç çubuğunda gereksiz dikey kaydırma");
                    using (var bitmap = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size)); bitmap.Save("TestResults/task02-" + size.Width + "x" + size.Height + ".png"); }
                }
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                doc.Editor.Sql = "UPDATE dbo.[Örnek]]Tablo] SET Tutar=0"; int previousPrompts = prompts;
                Pump((Task)Call(form, "ExecuteActiveAsync")); Assert(prompts == previousPrompts + 1 && lastPrompt.Contains("WHERE"));
                doc.Editor.Sql = "DELETE FROM dbo.[Örnek]]Tablo]"; Pump((Task)Call(form, "ExecuteActiveAsync")); Assert(lastPrompt.Contains("DELETE"));
                doc.Editor.Sql = "DROP TABLE dbo.[Örnek]]Tablo]"; Pump((Task)Call(form, "ExecuteActiveAsync")); Assert(lastPrompt.Contains("DROP"));
                doc.Editor.Sql = "TRUNCATE TABLE dbo.[Örnek]]Tablo]"; Pump((Task)Call(form, "ExecuteActiveAsync")); Assert(lastPrompt.Contains("TRUNCATE"));
                doc.Editor.Sql = "BEGIN TRAN; SELECT @@TRANCOUNT;"; Pump((Task)Call(form, "ExecuteActiveAsync")); Success(doc.Result);
                int count = tabs.TabCount; response = DialogResult.No; Call(form, "CloseActiveDocument"); Assert(tabs.TabCount == count && lastPrompt.Contains("transaction"));
                // Explicit user SQL closes the transaction, never the application doing so automatically.
                doc.Editor.Sql = "ROLLBACK;"; Pump((Task)Call(form, "ExecuteActiveAsync")); Assert(doc.Execution.TransactionCount == 0);
                doc.FilePath = Path.GetFullPath("TestResults/task02-ui.sql"); Assert((bool)Call(form, "SaveDocument", doc, false)); Assert(!doc.Dirty && SqlFileService.Read(doc.FilePath) == "ROLLBACK;");
                Call(form, "OpenSqlPath", doc.FilePath); var openedDoc = (QueryDocument)tabs.SelectedTab.Tag;
                Assert(openedDoc.Editor.Sql == "ROLLBACK;" && !openedDoc.Dirty && openedDoc.FilePath == doc.FilePath);
                Call(form, "CloseActiveDocument"); tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(p => p.Tag == doc);
                // Exercise the actual form shortcut dispatcher without native input automation.
                int tabCount = tabs.TabCount;
                var message = Message.Create(form.Handle, 0x0100, IntPtr.Zero, IntPtr.Zero);
                var keyArgs = new object[] { message, Keys.Control | Keys.N };
                Assert((bool)Call(form, "ProcessCmdKey", keyArgs) && tabs.TabCount == tabCount + 1);
                keyArgs = new object[] { message, Keys.Control | Keys.W }; Call(form, "ProcessCmdKey", keyArgs); Assert(tabs.TabCount == tabCount);
                tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(p => p.Tag == doc);
                doc.Editor.Sql = "SELECT 999;"; response = DialogResult.Cancel; Call(form, "CloseActiveDocument"); Assert(tabs.TabCount == count && lastPrompt.Contains("kaydedilsin"));
                keyArgs = new object[] { message, Keys.Control | Keys.S }; Call(form, "ProcessCmdKey", keyArgs); Assert(!doc.Dirty && SqlFileService.Read(doc.FilePath) == "SELECT 999;");
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                keyArgs = new object[] { message, Keys.F5 }; Call(form, "ProcessCmdKey", keyArgs);
                var deadline = DateTime.UtcNow.AddSeconds(10); while (doc.Running && DateTime.UtcNow < deadline) { Application.DoEvents(); Thread.Sleep(10); }
                Assert(!doc.Running); Success(doc.Result); Assert((int)doc.Result.Tables[0].Rows[0][0] == 999);
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                doc.SavedText = doc.Editor.Sql;
                var other = (QueryDocument)Call(form, "NewQuery", "SELECT DB_NAME();", "tempdb");
                Assert(other.Database == "tempdb" && doc.Database == database);
                tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(p => p.Tag == doc);
                doc.Editor.Sql = "WAITFOR DELAY '00:00:08'; SELECT 1;";
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                var slow = (Task)Call(form, "ExecuteActiveAsync"); Assert(doc.Running);
                Pump((Task)Call(form, "ExecuteActiveAsync")); Assert(doc.Running); // UI duplicate rejected
                tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(p => p.Tag == other); Assert(Field<Button>(form, "executeButton").Enabled);
                // Do not execute in tempdb: all user query integration is confined to our database.
                tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(p => p.Tag == doc); Call(form, "CancelActiveQuery"); Pump(slow); Assert(doc.Result.Status == "İptal edildi");
                response = DialogResult.Yes; Call(form, "Disconnect"); Assert(doc.Invalidated && other.Invalidated);
                Pump((Task)Call(form, "ConnectAsync", false)); Assert(Field<ConnectionOptions>(form, "session") != null);
                tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(p => p.Tag == doc); var old = doc.Result; Pump((Task)Call(form, "ExecuteActiveAsync")); Assert(doc.Result == old && !Field<Button>(form, "executeButton").Enabled);
                // Metadata context actions: all write templates only populate a tab.
                var tree = Field<TreeView>(form, "explorer"); var dbNode = tree.Nodes[0].Nodes[0].Nodes.Cast<TreeNode>().Single(n => ((DatabaseInfo)n.Tag).Name == database);
                Pump((Task)Call(form, "ExpandDatabaseAsync", dbNode)); var tableNode = dbNode.Nodes[0].Nodes[0]; tree.SelectedNode = tableNode;
                foreach (var action in new[] { "INSERT", "UPDATE", "DELETE" })
                { Pump((Task)Call(form, "TableActionAsync", action)); var template = (QueryDocument)tabs.SelectedTab.Tag; Assert(template.Editor.Sql.Contains(action) && template.Result == null); template.SavedText = template.Editor.Sql; }
                Pump((Task)Call(form, "ExpandNodeAsync", tableNode)); Assert(tableNode.Nodes.Cast<TreeNode>().Any(n => n.Text.Contains("PK")));
                Pump((Task)Call(form, "ExpandNodeAsync", dbNode.Nodes[1])); Assert(dbNode.Nodes[1].Nodes.Count == 1);
                Pump((Task)Call(form, "ExpandNodeAsync", dbNode.Nodes[2])); Assert(dbNode.Nodes[2].Nodes.Count == 1);
                Pump((Task)Call(form, "TableActionAsync", "100")); Success(((QueryDocument)tabs.SelectedTab.Tag).Result);
                Pump((Task)Call(form, "TableActionAsync", "1000")); Success(((QueryDocument)tabs.SelectedTab.Tag).Result);
                Pump((Task)Call(form, "TableActionAsync", "COUNT")); Success(((QueryDocument)tabs.SelectedTab.Tag).Result);
                Pump((Task)Call(form, "TableActionAsync", "SELECT")); Assert(((QueryDocument)tabs.SelectedTab.Tag).Result == null);
                Pump((Task)Call(form, "TableActionAsync", "STRUCTURE")); Assert(((QueryDocument)tabs.SelectedTab.Tag).Result.Tables[0].Rows.Count == 4);
                // Confirm closing an open transaction and verify its uncommitted write was rolled back by SQL Server on disconnect.
                var transactionDoc = (QueryDocument)Call(form, "NewQuery", "BEGIN TRAN; INSERT dbo.[Örnek]]Tablo] ([Ad'ı]) VALUES(N'transaction-close');", database);
                Pump((Task)Call(form, "ExecuteActiveAsync")); Success(transactionDoc.Result); Assert(transactionDoc.Execution.TransactionCount == 1);
                transactionDoc.SavedText = transactionDoc.Editor.Sql; response = DialogResult.Yes; int beforeClose = tabs.TabCount;
                Call(form, "CloseActiveDocument"); Assert(!transactionDoc.Execution.IsValid && tabs.TabCount == beforeClose - 1 && lastPrompt.Contains("transaction"));
                var verifyDoc = (QueryDocument)Call(form, "NewQuery", "SELECT COUNT(*) FROM dbo.[Örnek]]Tablo] WHERE [Ad'ı]=N'transaction-close';", database);
                Pump((Task)Call(form, "ExecuteActiveAsync")); Success(verifyDoc.Result); Assert((int)verifyDoc.Result.Tables[0].Rows[0][0] == 0);
                foreach (TabPage page in tabs.TabPages) { var d = (QueryDocument)page.Tag; d.SavedText = d.Editor.Sql; }
                response = DialogResult.No;
            }
            finally
            {
                // Test teardown confirms closing any uncertain/cancelled session; no save dialogs.
                askField.SetValue(form, new Func<string, MessageBoxButtons, DialogResult>((text, buttons) => buttons == MessageBoxButtons.YesNoCancel ? DialogResult.No : DialogResult.Yes));
                form.Close(); SynchronizationContext.SetSynchronizationContext(null);
            }
        }
    }
}
