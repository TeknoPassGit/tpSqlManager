using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TpSqlManager.Helpers;
using TpSqlManager.Models;
using TpSqlManager.Services;

namespace TpSqlManager.Forms
{
    public sealed class RestoreForm : ManagementFormBase
    {
        private readonly ConnectionOptions options;
        private readonly ServerInfo server;
        private readonly BackupRestoreService service;
        private readonly Func<DetachInfo, Task<bool>> prepare;
        private readonly Func<ManagementResult, Task> completed;
        private readonly Action<string> checkDbQuery;
        private readonly TextBox pathBox, databaseBox, folderBox, preview;
        private readonly ComboBox setBox;
        private readonly Label sourceLabel;
        private readonly DataGridView fileGrid;
        private readonly CheckBox overwriteBox;
        private readonly Button checkButton;
        private BindingList<RestoreFileMap> mappings = new BindingList<RestoreFileMap>();
        private List<RestoreFileMap> sourceFiles;
        private ServerDirectories directories = new ServerDirectories();
        private string loadedPath;
        private BackupRestoreResult restoreResult;
        public Func<string, string> AskDatabaseName { get; set; }

        public RestoreForm(ConnectionOptions connection, ServerInfo info, BackupRestoreService restoreService, Func<DetachInfo, Task<bool>> prepareSessions, Func<ManagementResult, Task> onCompleted, Action<string> checkQuery = null)
            : base("Restore", connection.Server, info.Version + " • " + info.Edition)
        {
            options = connection; server = info; service = restoreService; prepare = prepareSessions; completed = onCompleted; checkDbQuery = checkQuery;
            AskDatabaseName = PromptDatabaseName;
            var page = new TabPage("Yedek ve hedef dosyalar") { BackColor = Background, ForeColor = Ink }; var sqlPage = new TabPage("SQL önizleme ve güvenlik") { BackColor = Background, ForeColor = Ink }; ContentTabs.TabPages.AddRange(new[] { page, sqlPage });
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 7, ColumnCount = 1, Padding = new Padding(8) };
            foreach (int height in new[] { 44, 35, 45, 35, 44 }) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30)); page.Controls.Add(layout);
            var sourceRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
            pathBox = new TextBox { Width = 610, BackColor = Surface, ForeColor = Ink, Margin = new Padding(0, 5, 4, 0) }; var browse = ButtonFor("BAK seç…"); browse.Enabled = server.IsLocal; var read = ButtonFor("Yedek bilgilerini oku"); sourceRow.Controls.AddRange(new Control[] { pathBox, browse, read }); layout.Controls.Add(sourceRow, 0, 0);
            setBox = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Surface, ForeColor = Ink }; layout.Controls.Add(setBox, 0, 1);
            sourceLabel = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, Text = "Önce yedek bilgilerini okuyun. Dosya seçmek restore başlatmaz." }; layout.Controls.Add(sourceLabel, 0, 2);
            var databaseRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty }; databaseRow.Controls.Add(new Label { Text = "Hedef veritabanı", AutoSize = true, Margin = new Padding(0, 5, 8, 0) });
            databaseBox = new TextBox { Width = 625, BackColor = Surface, ForeColor = Ink }; databaseRow.Controls.Add(databaseBox); layout.Controls.Add(databaseRow, 0, 3);
            var folderRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
            folderBox = new TextBox { Width = 600, BackColor = Surface, ForeColor = Ink, Margin = new Padding(0, 5, 4, 0) }; var folderBrowse = ButtonFor("Klasör…"); folderBrowse.Enabled = server.IsLocal; var apply = ButtonFor("Yolları öner / uygula"); folderRow.Controls.AddRange(new Control[] { folderBox, folderBrowse, apply }); layout.Controls.Add(folderRow, 0, 4);
            fileGrid = Grid(); fileGrid.AutoGenerateColumns = false; fileGrid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            foreach (var definition in new[] { new[] { "LogicalName", "LogicalName", "80" }, new[] { "OriginalPath", "Özgün yol", "110" }, new[] { "Type", "Tür", "25" }, new[] { "Size", "Boyut (bayt)", "65" }, new[] { "TargetPath", "Yeni hedef yol (düzenlenebilir)", "220" } })
                fileGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = definition[0], HeaderText = definition[1], Name = definition[0], ReadOnly = definition[0] != "TargetPath", FillWeight = Int32.Parse(definition[2]) });
            fileGrid.ReadOnly = false; fileGrid.DataSource = mappings; layout.Controls.Add(fileGrid, 0, 5);
            overwriteBox = new CheckBox { Text = "Mevcut veritabanının üzerine restore (varsayılan kapalı; adını yazarak ayrıca onaylayın)", Dock = DockStyle.Left, AutoSize = true }; layout.Controls.Add(overwriteBox, 0, 6);
            var sqlLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 }; sqlLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 150)); sqlLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            sqlLayout.Controls.Add(new Label { Dock = DockStyle.Fill, Padding = new Padding(8), Text = "Varsayılan: yeni veritabanına restore. Kaynak fiziksel yolları yerine WITH MOVE hedeflerini inceleyin.\r\nÜzerine restore mevcut verileri kaybettirebilir; önce hedefin yedeğini alın. REPLACE yalnızca ad ve veri kaybı onayından sonra kullanılır. FULL/BULK_LOGGED hedefte tail-log gerekebileceğinden bu sürüm üzerine restoreyi engeller.\r\nOturumlar zorla kapatılmaz; SINGLE_USER/ROLLBACK IMMEDIATE uygulanmaz. İlgili uygulama oturumları için ayrı onay sorulur; sorgu metinleri korunur.\r\nUzak dosya varlığı ve disk alanı doğrulanmış sayılmaz. Yerel dosya seçmek uzak sunucuya aktarım yapmaz. Windows izinleri değiştirilmez." }, 0, 0);
            preview = TextArea(); preview.Font = new Font("Consolas", 10F); sqlLayout.Controls.Add(preview, 0, 1); sqlPage.Controls.Add(sqlLayout);
            checkButton = ButtonFor("CHECKDB sorgusu aç"); checkButton.Enabled = false; ((FlowLayoutPanel)ActionButton.Parent).Controls.Add(checkButton);
            checkButton.Click += (s, e) => { if (restoreResult?.Operation.Status == ManagementStatus.Succeeded && checkDbQuery != null) { checkDbQuery(restoreResult.Operation.Database); Details.AppendText("\r\nCHECKDB sorgusu editöre eklendi. Bu pencereyi kapatıp sorguyu inceleyerek F5 ile çalıştırabilirsiniz."); } };
            browse.Click += (s, e) => { using (var dialog = new OpenFileDialog { Filter = "SQL yedeği (*.bak)|*.bak|Tüm dosyalar|*.*" }) if (dialog.ShowDialog(this) == DialogResult.OK) pathBox.Text = dialog.FileName; };
            folderBrowse.Click += (s, e) => { using (var dialog = new FolderBrowserDialog { Description = "SQL Server hedef dosya klasörünü seçin" }) if (dialog.ShowDialog(this) == DialogResult.OK) folderBox.Text = dialog.SelectedPath; };
            read.Click += async (s, e) => await ReadMediaAsync(); setBox.SelectedIndexChanged += async (s, e) => { if (!Running) await LoadFilesAsync(); };
            pathBox.TextChanged += (s, e) => { if (loadedPath != pathBox.Text.Trim()) { loadedPath = null; ActionButton.Enabled = false; sourceFiles = null; mappings.Clear(); setBox.Items.Clear(); sourceLabel.Text = "Yedek bilgilerini yeniden okuyun. Dosya seçmek restore başlatmaz."; restoreResult = null; LastResult = null; VerifyButton.Visible = false; checkButton.Enabled = false; } };
            apply.Click += (s, e) => ApplyPaths(); databaseBox.TextChanged += (s, e) => UpdatePreview(); overwriteBox.CheckedChanged += (s, e) => UpdatePreview(); fileGrid.CellEndEdit += (s, e) => UpdatePreview();
            ActionButton.Enabled = false; ActionButton.Click += async (s, e) => await RestoreAsync(); VerifyButton.Click += async (s, e) => await RecheckAsync();
            UpdatePreview();
        }
        private async Task ReadMediaAsync()
        {
            if (Running) return; Cancellation = new CancellationTokenSource(); LastResult = null; VerifyButton.Visible = false; SetRunning(true); sourceFiles = null; mappings.Clear(); loadedPath = null; restoreResult = null; checkButton.Enabled = false;
            try
            {
                string path = ServerFilePaths.Normalize(pathBox.Text); var media = await service.ReadMediaAsync(options, path, Cancellation.Token);
                if (IsDisposed) return;
                setBox.Items.Clear(); setBox.Items.AddRange(media.Sets.ToArray()); setBox.SelectedIndex = Math.Max(0, media.Sets.FindIndex(s => s.Type == 1)); loadedPath = path;
                try { directories = await service.GetDirectoriesAsync(options, Cancellation.Token); } catch (Exception error) { directories = new ServerDirectories { Source = "Otomatik klasör bulunamadı; manuel yol girin. " + error.Message }; }
                Details.Text = "Medya: " + media.Families + " aile • " + media.Sets.Count + " backup set. " + directories.Source;
            }
            catch (Exception error) { if (!IsDisposed) Details.Text = AttachDetachService.DescribeError(error); }
            finally { SetRunning(false); Cancellation.Dispose(); Cancellation = null; ActionButton.Enabled = false; }
            if (loadedPath != null) await LoadFilesAsync();
        }
        private async Task LoadFilesAsync()
        {
            if (Running || loadedPath == null || !(setBox.SelectedItem is BackupSetInfo)) return;
            var set = (BackupSetInfo)setBox.SelectedItem; mappings.Clear(); sourceFiles = null;
            sourceLabel.Text = "Kaynak: " + set.Database + " • " + set.TypeDescription + " • " + set.Finished?.ToString("yyyy-MM-dd HH:mm:ss") + "\r\nSQL " + set.VersionMajor + "." + set.VersionMinor + "." + set.VersionBuild + " • " + (set.Size / 1048576.0).ToString("N2") + " MiB • FILE = " + set.Position;
            if (set.Type != 1 || set.Damaged) { ActionButton.Enabled = false; Details.Text = "Bu yedek türü veya hasarlı yedek restore edilmez. Yalnızca tam veritabanı setini seçin."; UpdatePreview(); return; }
            Cancellation = new CancellationTokenSource(); SetRunning(true);
            try { sourceFiles = await service.ReadFilesAsync(options, loadedPath, set.Position, Cancellation.Token); if (String.IsNullOrWhiteSpace(databaseBox.Text)) databaseBox.Text = set.Database + "_Restore"; ApplyPaths(); }
            catch (Exception error) { Details.Text = AttachDetachService.DescribeError(error); }
            finally { SetRunning(false); Cancellation.Dispose(); Cancellation = null; ActionButton.Enabled = sourceFiles != null; }
        }
        private void ApplyPaths()
        {
            if (sourceFiles == null) return;
            try { mappings = new BindingList<RestoreFileMap>(BackupSql.MapFiles(sourceFiles, databaseBox.Text, directories, String.IsNullOrWhiteSpace(folderBox.Text) ? null : folderBox.Text.Trim())); fileGrid.DataSource = mappings; UpdatePreview(); }
            catch (Exception error) { Details.Text = error.Message; }
        }
        private RestoreRequest Request()
        { fileGrid.EndEdit(); return new RestoreRequest { Database = databaseBox.Text.Trim(), Path = loadedPath, Set = setBox.SelectedItem as BackupSetInfo, Files = mappings.ToList(), Overwrite = overwriteBox.Checked }; }
        private void UpdatePreview()
        {
            if (preview == null) return;
            try { var request = Request(); request.Overwrite = false; preview.Text = BackupSql.Restore(request) + (overwriteBox.Checked ? "\r\n-- REPLACE, hedef adı yazılıp onaylanınca eklenir." : ""); }
            catch (Exception error) { preview.Text = "Önizleme için: " + error.Message; }
        }
        private string PromptDatabaseName(string database)
        {
            using (var dialog = new Form { Text = "Üzerine restore — hedef adını yazın", ClientSize = new Size(620, 180), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false })
            {
                var label = new Label { Dock = DockStyle.Top, Height = 95, Text = "Sunucu: " + options.Server + "\r\nHedef: " + database + "\r\nMevcut veriler kaybedilebilir. Önce hedefin yedeğini alın. Kurtarma/log zinciri etkilenebilir. Hedef adını birebir yazın:" };
                var text = new TextBox { Dock = DockStyle.Top }; var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 38, FlowDirection = FlowDirection.RightToLeft };
                var ok = new Button { Text = "Onayla", DialogResult = DialogResult.OK }; var cancel = new Button { Text = "Vazgeç", DialogResult = DialogResult.Cancel }; buttons.Controls.AddRange(new Control[] { cancel, ok }); dialog.Controls.Add(text); dialog.Controls.Add(label); dialog.Controls.Add(buttons); dialog.CancelButton = cancel;
                return dialog.ShowDialog(this) == DialogResult.OK ? text.Text : null;
            }
        }
        private async Task RestoreAsync()
        {
            if (Running || service.IsBusy || loadedPath == null || sourceFiles == null) return;
            var request = Request(); Cancellation = new CancellationTokenSource(); SetRunning(true);
            try
            {
                ServerFilePaths.ValidateDatabaseName(request.Database);
                if (request.Overwrite)
                {
                    var target = await new AttachDetachService().InspectAsync(options, request.Database, Cancellation.Token);
                    if (target == null || target.RecoveryModel != "SIMPLE") throw new InvalidOperationException("Üzerine restore için mevcut SIMPLE hedef gerekir. FULL/BULK_LOGGED tail-log gereksinimi bu sürümde atlanmaz.");
                    request.TypedDatabaseName = AskDatabaseName(request.Database); if (request.TypedDatabaseName != request.Database) { Details.Text = "Hedef adı onaylanmadı. Hiçbir oturum kapatılmadı veya restore yapılmadı."; return; } request.DataLossApproved = true;
                }
                if (!server.IsLocal)
                {
                    if (Confirmation("Uzak hedeflerde dosya yokluğu ve disk alanı istemciden doğrulanamaz. Hedeflerin yeni/boş olduğunu sunucuda bağımsız kontrol edin. Bu yollarla devam etmeyi onaylıyor musunuz?\r\n" + String.Join("\r\n", request.Files.Select(f => f.TargetPath)), MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                    request.UnknownFileStateApproved = true;
                }
                preview.Text = BackupSql.Restore(request);
                if (Confirmation("RESTORE\r\nSunucu: " + options.Server + "\r\nHedef: " + request.Database + "\r\nKaynak: " + request.Path + " • FILE " + request.Set.Position + (request.Overwrite ? "\r\nMevcut veriler değiştirilecek. REPLACE açıkça onaylandı." : "\r\nYeni veritabanı; REPLACE kullanılmayacak.") + "\r\nSQL önizlemesindeki hedef dosyalarla başlatılsın mı?", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                request.Confirmed = true; var existing = await service.PreflightRestoreAsync(options, request, false, Cancellation.Token);
                if (existing != null && prepare != null && !await prepare(existing)) { Details.Text = "Uygulama sorgu oturumlarını kapatma onayı verilmedi; restore çalıştırılmadı."; return; }
                restoreResult = await service.RestoreAsync(options, request, ProgressReporter(), Cancellation.Token); ShowRestoreResult();
                checkButton.Enabled = restoreResult.Operation.Status == ManagementStatus.Succeeded && checkDbQuery != null;
                if (completed != null) await completed(restoreResult.Operation);
            }
            catch (Exception error) { Details.Text = AttachDetachService.DescribeError(error); }
            finally { SetRunning(false); Cancellation.Dispose(); Cancellation = null; if (restoreResult?.Operation.Status == ManagementStatus.Succeeded || restoreResult?.Operation.Status == ManagementStatus.Unknown) ActionButton.Enabled = false; }
        }
        private async Task RecheckAsync()
        {
            if (Running || restoreResult == null) return; SetRunning(true);
            try { await service.VerifyRestoreOutcomeAsync(options, restoreResult); ShowRestoreResult(); checkButton.Enabled = restoreResult.Operation.Status == ManagementStatus.Succeeded && checkDbQuery != null; if (completed != null) await completed(restoreResult.Operation); }
            finally { SetRunning(false); if (restoreResult.Operation.Status == ManagementStatus.Succeeded || restoreResult.Operation.Status == ManagementStatus.Unknown) ActionButton.Enabled = false; }
        }
        private void ShowRestoreResult()
        {
            ShowResult(restoreResult.Operation);
            var info = restoreResult.DatabaseInfo;
            Details.Text = "Restore: " + BackupSql.StatusLabel(restoreResult.Operation.Status) + " • SQL durumu: " + (info?.State ?? "Doğrulanamadı") + " • Compatibility Level: " + (info?.CompatibilityLevel.ToString() ?? "—") + " • " + restoreResult.Operation.Duration.TotalSeconds.ToString("0.00") + " sn\r\nDosyalar:\r\n" + String.Join("\r\n", restoreResult.Operation.EffectiveFiles.Select(f => f.Path)) + "\r\n" + Details.Text;
        }
    }
}
