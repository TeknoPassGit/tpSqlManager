using System;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TpSqlManager.Controls;
using TpSqlManager.Helpers;
using TpSqlManager.Models;
using TpSqlManager.Services;

namespace TpSqlManager.Forms
{
    public partial class MainForm
    {
        private Guid serverSession;
        private int queryNumber;
        private bool switchingDocument;
        private Func<string, MessageBoxButtons, DialogResult> ask;
        private QueryDocument ActiveDocument { get { return editorTabs.SelectedTab == null ? null : editorTabs.SelectedTab.Tag as QueryDocument; } }
        private QueryDocument[] Documents { get { return editorTabs.TabPages.Cast<TabPage>().Select(p => p.Tag as QueryDocument).Where(d => d != null).ToArray(); } }

        private void InitializeQueryWorkspace()
        {
            ask = (text, buttons) => MessageBox.Show(this, text, "TpSqlManager", buttons, MessageBoxIcon.Warning, buttons == MessageBoxButtons.YesNoCancel ? MessageBoxDefaultButton.Button3 : MessageBoxDefaultButton.Button2);
            newQueryButton.Click += (s, e) => NewQuery();
            executeButton.Click += async (s, e) => await ExecuteActiveAsync();
            cancelQueryButton.Click += (s, e) => CancelActiveQuery();
            editorTabs.SelectedIndexChanged += (s, e) => SelectDocument();
            var menu = new ContextMenuStrip(components);
            menu.Items.Add("Yeni sorgu · Ctrl+N", null, (s, e) => NewQuery());
            menu.Items.Add("SQL dosyası aç · Ctrl+O", null, (s, e) => OpenSqlFile());
            menu.Items.Add("Kaydet · Ctrl+S", null, (s, e) => SaveDocument(ActiveDocument));
            menu.Items.Add("Farklı kaydet", null, (s, e) => SaveDocument(ActiveDocument, true));
            menu.Items.Add("Sekmeyi kapat · Ctrl+W", null, (s, e) => CloseActiveDocument());
            editorTabs.ContextMenuStrip = menu;
            var tools = new ContextMenuStrip(components);
            tools.Items.Add("SQL dosyası aç · Ctrl+O", null, (s, e) => OpenSqlFile());
            tools.Items.Add("Kaydet · Ctrl+S", null, (s, e) => SaveDocument(ActiveDocument));
            newQueryButton.ContextMenuStrip = tools;
            InitializeExplorerMenu();
        }

        private QueryDocument NewQuery(string sql = "", string database = null)
        {
            if (session == null) { ShowMessage("Yeni sorgu için önce sunucuya bağlanın."); return null; }
            if (Documents.Length >= 16) { ShowMessage("Bellek ve açık SQL oturumlarını sınırlamak için en fazla 16 sorgu sekmesi açılabilir."); return null; }
            database = database ?? databaseBox.SelectedItem?.ToString() ?? "master";
            var document = new QueryDocument
            {
                Name = "Sorgu " + (++queryNumber), Database = database, Server = session.Server, ServerSession = serverSession,
                Editor = new SqlEditor { Dock = DockStyle.Fill },
                Execution = new QueryExecutionService(session, database, serverSession)
            };
            var tab = new TabPage { BackColor = Surface, Tag = document };
            document.Editor.TextBox.Font = new Font("Consolas", appSettings.EditorFontSize);
            tab.Controls.Add(document.Editor);
            document.Editor.ContentChanged += (s, e) => { tab.Text = document.Title; };
            document.Editor.Sql = sql; tab.Text = document.Title;
            editorTabs.TabPages.Add(tab); editorTabs.SelectedTab = tab; document.Editor.TextBox.Focus();
            UpdateQueryControls(); return document;
        }

        private void SelectDocument()
        {
            var document = ActiveDocument;
            switchingDocument = true;
            try
            {
                if (document != null)
                {
                    databaseBox.SelectedItem = databaseBox.Items.Cast<DatabaseInfo>().FirstOrDefault(d => d.Name == document.Database);
                    databaseStatus.Text = "Veritabanı: " + document.Database;
                }
            }
            finally { switchingDocument = false; }
            RenderResult(document?.Result); UpdateQueryControls();
        }

        private void DatabaseSelectionChanged()
        {
            var document = ActiveDocument;
            if (!switchingDocument && document != null && !document.Running && !document.Invalidated && databaseBox.SelectedItem != null)
            { document.Database = databaseBox.SelectedItem.ToString(); editorTabs.SelectedTab.Text = document.Title; }
            databaseStatus.Text = "Veritabanı: " + (document?.Database ?? databaseBox.SelectedItem?.ToString() ?? "—");
        }

        private void UpdateQueryControls()
        {
            if (editorTabs == null) return;
            var document = ActiveDocument;
            bool valid = document != null && !document.Invalidated && document.ServerSession == serverSession && session != null;
            newQueryButton.Enabled = session != null;
            executeButton.Enabled = valid && !document.Running;
            cancelQueryButton.Enabled = document != null && document.Running;
            csvButton.Enabled = document != null && !document.Running && document.Result?.Tables.Count > 0;
            databaseBox.Enabled = session != null && !busy && (document == null || (!document.Running && !document.Invalidated));
            queryTimeoutBox.Enabled = rowLimitBox.Enabled = document == null || !document.Running;
        }

        private async Task ExecuteActiveAsync()
        {
            var document = ActiveDocument;
            if (document == null || document.Running) return;
            if (document.Invalidated || document.ServerSession != serverSession || session == null)
            { ShowMessage("Bu sekme eski bağlantıya ait. Yeni bağlantıda yeni sorgu sekmesi açın; metni inceleyerek aktarın."); return; }
            string sql = document.Editor.ExecutionSql;
            if (String.IsNullOrWhiteSpace(sql)) return;
            var risks = SqlText.GetRisks(sql);
            if (risks.Count > 0 && ask(String.Join("\r\n", risks) + "\r\n\r\nBu denetim tam bir güvenlik garantisi değildir. İptal önceden tamamlanan işlemleri geri almaz.\r\nSunucu: " + document.Server + "\r\nVeritabanı: " + document.Database + "\r\nSeçilen sorguyu çalıştırmak istiyor musunuz?", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            document.Cancellation = new CancellationTokenSource(); document.Running = true;
            document.Result = null; document.Editor.TextBox.ReadOnly = true;
            var tab = editorTabs.TabPages.Cast<TabPage>().First(p => p.Tag == document); tab.Text = document.Title;
            int timeout = (int)queryTimeoutBox.Value, limit = (int)rowLimitBox.Value;
            UpdateQueryControls(); ClearResultGrids(); messages.Text = "Çalışıyor… Başlangıç: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" + document.Server + " / " + document.Database;
            results.SelectedIndex = 0;
            try
            {
                document.Result = await document.Execution.ExecuteAsync(sql, document.Database, timeout, limit, document.Cancellation.Token, document.Editor.ExecutionLineOffset);
                if (!document.Invalidated && !String.IsNullOrEmpty(document.Result.Database)) document.Database = document.Result.Database;
            }
            catch (Exception error) { document.Result = new QueryResult { Finished = DateTime.Now, Status = "Başarısız" }; document.Result.Messages.Add(SqlErrorFormatter.Format(error)); }
            finally
            {
                if (document.Result != null) logService.Write(LogOperation.Query, document.Server, document.Database, document.Result.Duration, document.Result.Status == "Başarılı" ? LogOutcome.Success : document.Result.Status == "İptal edildi" ? LogOutcome.Cancelled : LogOutcome.Failure, document.Result.ErrorNumber);
                document.Running = false; document.Cancellation.Dispose(); document.Cancellation = null;
                if (!IsDisposed && !document.Editor.IsDisposed)
                {
                    document.Editor.TextBox.ReadOnly = false; tab.Text = document.Title;
                    if (ActiveDocument == document) SelectDocument();
                    UpdateQueryControls();
                }
            }
        }

        private void CancelActiveQuery()
        { var document = ActiveDocument; if (document?.Running == true) { document.Cancellation.Cancel(); document.Execution.Cancel(); } }

        private void ClearResultGrids()
        {
            while (resultSets.TabPages.Count > 0) { var page = resultSets.TabPages[0]; resultSets.TabPages.Remove(page); page.Dispose(); }
        }
        private void RenderResult(QueryResult result)
        {
            ClearResultGrids();
            results.TabPages[1].Text = result?.Limited == true ? "Sonuçlar · SINIRLANDI" : "Sonuçlar";
            if (result == null)
            {
                if (ActiveDocument != null) messages.Text = ActiveDocument.Running ? "Sorgu çalışıyor… Bu sekmeden iptal edebilirsiniz." : "Hazır. F5: seçili metni veya tüm sorguyu çalıştırır. Ctrl+N/O/S/W: yeni / aç / kaydet / kapat. Ctrl+F: bul.\r\nSekmeye sağ tıklayarak dosya komutlarına erişebilirsiniz.";
                return;
            }
            var text = new StringBuilder();
            text.AppendLine("Durum: " + result.Status + " | Başlangıç: " + result.Started.ToString("yyyy-MM-dd HH:mm:ss.fff") + " | Bitiş: " + result.Finished.ToString("yyyy-MM-dd HH:mm:ss.fff"));
            text.AppendLine("Süre: " + result.Duration.TotalSeconds.ToString("0.000") + " sn | Batch: " + result.CompletedBatches + "/" + result.TotalBatches);
            text.AppendLine("Etkilenen: " + (result.HasAffectedCount ? result.AffectedRows.ToString() : "SQL Server sayım bildirmedi (SELECT/NOCOUNT olabilir)") + " | Görüntülenen: " + result.DisplayedRows + " | Okunan: " + result.ReadRows);
            foreach (string message in result.Messages) text.AppendLine(message);
            messages.Text = text.ToString();
            for (int i = 0; i < result.Tables.Count; i++)
            {
                var table = result.Tables[i];
                var page = new TabPage("Sonuç " + (i + 1) + " · " + table.Rows.Count);
                page.Controls.Add(CreateResultGrid(table)); resultSets.TabPages.Add(page);
            }
            results.SelectedIndex = result.Status == "Başarılı" && result.Tables.Count > 0 ? 1 : 0;
            durationStatus.Text = "Süre: " + result.Duration.TotalSeconds.ToString("0.000") + " sn";
            rowStatus.Text = "Etkilenen: " + (result.HasAffectedCount ? result.AffectedRows.ToString() : "—") + " | Gösterilen: " + result.DisplayedRows + (result.Limited ? " · SINIRLANDI" : "");
        }

        private DataGridView CreateResultGrid(DataTable table)
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToOrderColumns = true, AllowUserToResizeColumns = true, AllowUserToResizeRows = false,
                BackgroundColor = Surface, BorderStyle = BorderStyle.None, GridColor = Color.FromArgb(48, 63, 82),
                EnableHeadersVisualStyles = false, ColumnHeadersHeight = 32, RowHeadersWidth = 65,
                SelectionMode = DataGridViewSelectionMode.CellSelect, MultiSelect = true,
                ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText,
                AutoGenerateColumns = false, VirtualMode = true, RowTemplate = { Height = 27 }
            };
            grid.DefaultCellStyle = new DataGridViewCellStyle { BackColor = Surface, ForeColor = TextColor, SelectionBackColor = Color.FromArgb(38, 90, 155), SelectionForeColor = Color.White, NullValue = "NULL", Font = new Font("Consolas", 10F), FormatProvider = System.Globalization.CultureInfo.GetCultureInfo("tr-TR") };
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(33, 45, 63);
            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(38, 60, 86), ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 10F) };
            grid.RowHeadersDefaultCellStyle = grid.ColumnHeadersDefaultCellStyle;
            foreach (DataColumn column in table.Columns)
            {
                var gridColumn = new DataGridViewTextBoxColumn { Name = column.ColumnName, HeaderText = column.Caption, Width = 160, SortMode = DataGridViewColumnSortMode.NotSortable, ValueType = column.DataType };
                if (column.DataType == typeof(DateTime)) gridColumn.DefaultCellStyle.Format = "yyyy-MM-dd HH:mm:ss.fff";
                if (column.DataType == typeof(DateTime)) gridColumn.Width = 235;
                if (column.DataType == typeof(decimal)) gridColumn.DefaultCellStyle.Format = "G29";
                grid.Columns.Add(gridColumn);
            }
            grid.RowCount = table.Rows.Count;
            grid.CellValueNeeded += (s, e) => e.Value = table.Rows[e.RowIndex][e.ColumnIndex];
            grid.CellFormatting += (s, e) => { if (e.Value == DBNull.Value) e.CellStyle.ForeColor = Color.FromArgb(185, 155, 227); };
            grid.RowPostPaint += (s, e) => TextRenderer.DrawText(e.Graphics, (e.RowIndex + 1).ToString(), grid.Font, new Rectangle(e.RowBounds.Left, e.RowBounds.Top, grid.RowHeadersWidth - 8, e.RowBounds.Height), TextColor, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            return grid;
        }

        private bool SaveDocument(QueryDocument document, bool saveAs = false)
        {
            if (document == null) return false;
            string path = document.FilePath;
            if (String.IsNullOrEmpty(path) || saveAs)
            {
                using (var dialog = new SaveFileDialog { Filter = "SQL dosyaları (*.sql)|*.sql|Tüm dosyalar (*.*)|*.*", DefaultExt = "sql", AddExtension = true, FileName = document.Name + ".sql", OverwritePrompt = true })
                { if (dialog.ShowDialog(this) != DialogResult.OK) return false; path = dialog.FileName; }
            }
            try
            {
                SqlFileService.Write(path, document.Editor.Sql); document.FilePath = path; document.Name = Path.GetFileName(path); document.SavedText = document.Editor.Sql;
                var tab = editorTabs.TabPages.Cast<TabPage>().First(p => p.Tag == document); tab.Text = document.Title; return true;
            }
            catch (Exception error) { ShowMessage("Dosya kaydedilemedi: " + error.Message); return false; }
        }
        private void OpenSqlFile()
        {
            if (session == null) { ShowMessage("Dosyayı sorgu sekmesinde açmak için önce bağlanın."); return; }
            using (var dialog = new OpenFileDialog { Filter = "SQL dosyaları (*.sql)|*.sql|Tüm dosyalar (*.*)|*.*" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                OpenSqlPath(dialog.FileName);
            }
        }
        private void OpenSqlPath(string path)
        {
            try
            {
                string sql = SqlFileService.Read(path); var document = NewQuery(sql);
                if (document == null) return;
                document.FilePath = path; document.Name = Path.GetFileName(path); document.SavedText = sql; editorTabs.SelectedTab.Text = document.Title;
            }
            catch (Exception error) { ShowMessage("SQL dosyası açılamadı: " + error.Message); }
        }

        private bool ConfirmDocumentClose(QueryDocument document)
        {
            if (!document.Invalidated && (document.Running || document.Execution.TransactionCount != 0) && ask(document.Name + ": " + (document.Running ? "Sorgu çalışıyor. " : "") + (document.Execution.TransactionCount == null ? "Transaction durumu bilinmiyor. " : "Açık transaction sayısı: " + document.Execution.TransactionCount + ". ") + "\r\nSQL oturumu kapanacak. Sunucu açık transaction'ları geri alabilir. Önceden tamamlanan işlemler geri alınmaz. Kapatılsın mı?", MessageBoxButtons.YesNo) != DialogResult.Yes) return false;
            if (document.Dirty)
            {
                var answer = ask(document.Name + " değişiklikleri kaydedilsin mi?", MessageBoxButtons.YesNoCancel);
                if (answer == DialogResult.Cancel || (answer == DialogResult.Yes && !SaveDocument(document))) return false;
            }
            return true;
        }
        private bool ConfirmAllDocuments() { return Documents.All(ConfirmDocumentClose); }
        private void CloseActiveDocument()
        {
            var document = ActiveDocument; if (document == null || !ConfirmDocumentClose(document)) return;
            document.Invalidated = true; document.Cancellation?.Cancel(); document.Execution.Dispose();
            var page = editorTabs.SelectedTab; editorTabs.TabPages.Remove(page); page.Dispose();
            if (Documents.Length == 0) { ClearResultGrids(); messages.Clear(); } UpdateQueryControls();
        }
        private bool ConfirmDisconnect()
        {
            if (!Documents.Any(d => !d.Invalidated && (d.Running || d.Execution.TransactionCount != 0))) return true;
            return ask("Çalışan sorgular iptal edilecek ve tüm sorgu oturumları kapanacak. Açık transaction'lar SQL Server tarafından geri alınabilir. Tamamlanmış işlemler geri alınmaz. Bağlantı kesilsin mi?", MessageBoxButtons.YesNo) == DialogResult.Yes;
        }
        private void InvalidateQuerySessions()
        {
            foreach (var document in Documents)
            { document.Invalidated = true; document.Cancellation?.Cancel(); document.Execution.Dispose(); }
            foreach (TabPage page in editorTabs.TabPages) page.Text = ((QueryDocument)page.Tag).Title;
            UpdateQueryControls();
        }
        private void DisposeQuerySessions() { if (editorTabs != null) foreach (var document in Documents) { document.Cancellation?.Cancel(); document.Execution.Dispose(); } }

        private void FindInEditor()
        {
            var document = ActiveDocument; if (document == null) return;
            using (var dialog = new Form { Text = "SQL içinde bul", Size = new Size(430, 140), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false })
            {
                var input = new TextBox { Dock = DockStyle.Top };
                var find = new Button { Text = "Sonrakini bul", Dock = DockStyle.Bottom, DialogResult = DialogResult.OK };
                dialog.Controls.Add(input); dialog.Controls.Add(find); dialog.AcceptButton = find;
                if (dialog.ShowDialog(this) != DialogResult.OK || input.Text.Length == 0) return;
                var box = document.Editor.TextBox;
                int position = box.Text.IndexOf(input.Text, Math.Min(box.TextLength, box.SelectionStart + box.SelectionLength), StringComparison.OrdinalIgnoreCase);
                if (position < 0) position = box.Text.IndexOf(input.Text, StringComparison.OrdinalIgnoreCase);
                if (position >= 0) { box.Select(position, input.Text.Length); box.ScrollToCaret(); box.Focus(); }
                else ShowMessage("Aranan metin bulunamadı.");
            }
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F5) { _ = ExecuteActiveAsync(); return true; }
            if (keyData == (Keys.Control | Keys.N)) { NewQuery(); return true; }
            if (keyData == (Keys.Control | Keys.W)) { CloseActiveDocument(); return true; }
            if (keyData == (Keys.Control | Keys.O)) { OpenSqlFile(); return true; }
            if (keyData == (Keys.Control | Keys.S)) { SaveDocument(ActiveDocument); return true; }
            if (keyData == (Keys.Control | Keys.F)) { FindInEditor(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
