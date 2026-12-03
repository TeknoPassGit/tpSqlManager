using System;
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
    public sealed class BackupForm : ManagementFormBase
    {
        private readonly ConnectionOptions options;
        private readonly ServerInfo server;
        private readonly BackupRestoreService service;
        private readonly ComboBox databaseBox;
        private readonly TextBox pathBox, preview;
        private readonly Label sizeLabel;
        private readonly CheckBox copyOnlyBox, checksumBox, compressionBox, verifyBox, appendBox;
        private BackupRestoreResult backupResult;
        private bool loading;
        private int loadVersion;
        private readonly string defaultFolder;
        public BackupForm(ConnectionOptions connection, ServerInfo info, BackupRestoreService backupService, DatabaseInfo[] databases, string selected, string defaultBackupFolder = "")
            : base("Yedek Al", connection.Server, info.Version + " • " + info.Edition)
        {
            options = connection; server = info; service = backupService; defaultFolder = defaultBackupFolder;
            var page = new TabPage("Tam veritabanı yedeği") { BackColor = Background, ForeColor = Ink }; var sqlPage = new TabPage("SQL önizleme") { BackColor = Background, ForeColor = Ink };
            ContentTabs.TabPages.AddRange(new[] { page, sqlPage });
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 6, ColumnCount = 1, Padding = new Padding(10) };
            foreach (int height in new[] { 38, 30, 44, 38, 38 }) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); page.Controls.Add(layout);
            databaseBox = new ComboBox { Dock = DockStyle.Left, Width = 670, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Surface, ForeColor = Ink };
            foreach (var database in databases.Where(d => d.State == "ONLINE" && !String.Equals(d.Name, "tempdb", StringComparison.OrdinalIgnoreCase))) databaseBox.Items.Add(database);
            databaseBox.SelectedItem = databaseBox.Items.Cast<DatabaseInfo>().FirstOrDefault(d => d.Name == selected); if (databaseBox.SelectedIndex < 0 && databaseBox.Items.Count > 0) databaseBox.SelectedIndex = 0;
            layout.Controls.Add(databaseBox, 0, 0); sizeLabel = new Label { Dock = DockStyle.Fill, Text = "Boyut okunuyor…" }; layout.Controls.Add(sizeLabel, 0, 1);
            var fileRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
            pathBox = new TextBox { Width = 785, BackColor = Surface, ForeColor = Ink, Margin = new Padding(0, 5, 4, 0) }; var browse = ButtonFor("BAK seç…"); browse.Enabled = server.IsLocal; fileRow.Controls.AddRange(new Control[] { pathBox, browse }); layout.Controls.Add(fileRow, 0, 2);
            var flags = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            copyOnlyBox = new TpSqlManager.Controls.DarkCheckBox { Text = "COPY_ONLY", Checked = true, AutoSize = true }; checksumBox = new TpSqlManager.Controls.DarkCheckBox { Text = "CHECKSUM", Checked = true, AutoSize = true }; compressionBox = new TpSqlManager.Controls.DarkCheckBox { Text = "Sıkıştırma", AutoSize = true, Enabled = BackupSql.CanCompress(server) }; verifyBox = new TpSqlManager.Controls.DarkCheckBox { Text = "Sonrasında VERIFYONLY", Checked = true, AutoSize = true };
            flags.Controls.AddRange(new Control[] { copyOnlyBox, checksumBox, compressionBox, verifyBox }); layout.Controls.Add(flags, 0, 3);
            appendBox = new TpSqlManager.Controls.DarkCheckBox { Text = "Mevcut medyaya yeni backup set ekle (ayrı onay gerekir; önceki setler silinmez)", AutoSize = true, Dock = DockStyle.Left }; layout.Controls.Add(appendBox, 0, 4);
            layout.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "Yalnızca tam veritabanı yedeği alınır. INIT/FORMAT uygulanmaz.\r\n" + (compressionBox.Enabled ? "Sıkıştırma bu sürüm/edisyon için kullanılabilir." : "Bu sürüm/edisyon sıkıştırılmış yedek oluşturmayı desteklemiyor; seçenek kapalı.") + "\r\nVERIFYONLY gerçek restore veya veritabanı bütünlük kontrolü yerine geçmez.\r\nDosya yolu SQL Server bilgisayarına aittir; uzak sunucuda manuel yol/UNC kullanın. Yerel dosya seçimi uzak sunucuya aktarım yapmaz." }, 0, 5);
            preview = TextArea(); preview.Font = new Font("Consolas", 10F); sqlPage.Controls.Add(preview);
            browse.Click += (s, e) => { using (var dialog = new SaveFileDialog { Filter = "SQL yedeği (*.bak)|*.bak", DefaultExt = "bak", AddExtension = true, OverwritePrompt = false, FileName = BackupSql.SuggestedFileName(databaseBox.Text, DateTime.Now) }) if (dialog.ShowDialog(this) == DialogResult.OK) pathBox.Text = dialog.FileName; };
            databaseBox.SelectedIndexChanged += async (s, e) => await LoadDatabaseAsync(); pathBox.TextChanged += (s, e) => UpdatePreview();
            foreach (var box in new[] { copyOnlyBox, checksumBox, compressionBox, verifyBox, appendBox }) box.CheckedChanged += (s, e) => UpdatePreview();
            Shown += async (s, e) => await LoadDatabaseAsync(); ActionButton.Click += async (s, e) => await BackupAsync(); VerifyButton.Click += async (s, e) => await RecheckAsync();
            ActionButton.Enabled = false;
        }
        private BackupRequest Request() { return new BackupRequest { Database = databaseBox.SelectedItem?.ToString(), Path = pathBox.Text.Trim(), CopyOnly = copyOnlyBox.Checked, Checksum = checksumBox.Checked, Compression = compressionBox.Checked, VerifyAfter = verifyBox.Checked }; }
        private void UpdatePreview() { try { preview.Text = BackupSql.Backup(Request(), "TpSqlManager full (benzersiz işlem kimliği)"); } catch (Exception error) { preview.Text = error.Message; } }
        private async Task LoadDatabaseAsync()
        {
            if (Running || databaseBox.SelectedItem == null) return; int version = ++loadVersion; loading = true; ActionButton.Enabled = false;
            string database = databaseBox.SelectedItem.ToString();
            sizeLabel.Text = "Boyut okunuyor…";
            try
            {
                var snapshot = await new AttachDetachService().InspectAsync(options, database, CancellationToken.None); var dirs = await service.GetDirectoriesAsync(options, CancellationToken.None);
                if (IsDisposed || version != loadVersion || databaseBox.SelectedItem?.ToString() != database) return;
                sizeLabel.Text = "Veritabanı dosya boyutu: " + ((snapshot?.Files.Sum(f => f.Size ?? 0) ?? 0) / 1048576.0).ToString("N2") + " MiB • Recovery: " + snapshot?.RecoveryModel;
                string folder = String.IsNullOrWhiteSpace(defaultFolder) ? dirs.Data : defaultFolder;
                pathBox.Text = String.IsNullOrEmpty(folder) ? "" : Path.Combine(folder, BackupSql.SuggestedFileName(database, DateTime.Now));
                Details.Text = "Hedef klasör önerisi: " + dirs.Source + ". BAK hedefini inceleyin; istediğiniz sunucu klasörünü seçebilirsiniz.";
            }
            catch (Exception error) { if (!IsDisposed && version == loadVersion) { sizeLabel.Text = "Boyut doğrulanamadı"; ShowFailure(error); } }
            finally { if (version == loadVersion) { loading = false; if (!IsDisposed) ActionButton.Enabled = true; } }
        }
        private async Task BackupAsync()
        {
            if (Running || loading || service.IsBusy) return;
            var request = Request(); backupResult = null; LastResult = null; VerifyButton.Visible = false; Cancellation = new CancellationTokenSource(); SetRunning(true);
            try
            {
                BackupSql.Backup(request, "önizleme");
                var presence = await service.ProbeFileAsync(options, server, request.Path, Cancellation.Token);
                if (presence == FilePresence.Exists)
                {
                    if (!appendBox.Checked)
                    {
                        string folder = Path.GetDirectoryName(request.Path); string initial = Path.Combine(folder, BackupSql.SuggestedFileName(request.Database, DateTime.Now)); string candidate = initial;
                        for (int index = 1; File.Exists(candidate) || String.Equals(candidate, request.Path, StringComparison.OrdinalIgnoreCase); index++) candidate = Path.Combine(folder, Path.GetFileNameWithoutExtension(initial) + "_" + index + ".bak");
                        pathBox.Text = candidate; Details.Text = "Önceki hedef mevcut; üzerine yazılmadı. Yeni BAK adı önerildi. İnceleyip tekrar Yedek Al seçin; mevcut medyaya eklemek için ayrı seçeneği kullanın."; return;
                    }
                    if (Confirmation("Sunucu: " + options.Server + "\r\nVeritabanı: " + request.Database + "\r\nMevcut BAK: " + request.Path + "\r\nÖnceki setler korunarak NOINIT ile yeni backup set eklensin mi?", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                    request.AppendApproved = true;
                }
                if (presence == FilePresence.Unknown)
                {
                    if (Confirmation("Hedef dosyanın varlığı doğrulanamadı: " + request.Path + "\r\nUzak yol ve SQL hesabı erişimini bağımsız kontrol edin. Mevcut medya varsa set eklenebilir; INIT/FORMAT uygulanmaz. Bu belirsizlikle devam edilsin mi?", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                    request.UnknownFileStateApproved = true;
                }
                if (Confirmation("TAM YEDEK\r\nSunucu: " + options.Server + "\r\nVeritabanı: " + request.Database + "\r\nBAK: " + request.Path + "\r\nYedekleme başlatılsın mı?", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                request.Confirmed = true; backupResult = await service.BackupAsync(options, request, ProgressReporter(), Cancellation.Token); ShowBackupResult();
            }
            catch (Exception error) { ShowFailure(error); }
            finally { SetRunning(false); Cancellation.Dispose(); Cancellation = null; if (backupResult?.Operation.Status == ManagementStatus.Unknown) ActionButton.Enabled = false; }
        }
        private void ShowBackupResult()
        {
            ShowResult(backupResult.Operation);
            if (backupResult.VerificationStatus.HasValue) Logger?.Write(LogOperation.Verify, options.Server, backupResult.Operation.Database, backupResult.Operation.Duration, LogService.Outcome(backupResult.VerificationStatus.Value), backupResult.Operation.ErrorNumber);
            Details.Text = "Yedek: " + BackupSql.StatusLabel(backupResult.Operation.Status) + " • VERIFYONLY: " + BackupSql.StatusLabel(backupResult.VerificationStatus) + " • " + backupResult.Operation.Duration.TotalSeconds.ToString("0.00") + " sn\r\nBAK: " + backupResult.Path + "\r\nBoyut: " + (backupResult.FileSize.HasValue ? (backupResult.FileSize.Value / 1048576.0).ToString("N2") + " MiB" : "Doğrulanamadı") + "\r\n" + Details.Text;
            VerifyButton.Visible = backupResult.Operation.Status == ManagementStatus.Unknown || (backupResult.VerificationStatus.HasValue && backupResult.VerificationStatus != ManagementStatus.Succeeded);
            VerifyButton.Text = backupResult.Operation.Status == ManagementStatus.Unknown ? "Durumu yeniden sorgula" : "VERIFYONLY tekrar";
            if (backupResult.Operation.Status == ManagementStatus.Succeeded && backupResult.BackupCompleted && backupResult.VerificationStatus.HasValue && backupResult.VerificationStatus != ManagementStatus.Succeeded) { Details.Text = "YEDEK BAŞARILI • VERIFYONLY " + BackupSql.StatusLabel(backupResult.VerificationStatus) + "\r\n" + Details.Text; ProgressText.Text = "Yedek tamamlandı; doğrulama başarılı değil"; }
        }
        private async Task RecheckAsync()
        {
            if (Running || backupResult == null) return; Cancellation = new CancellationTokenSource(); SetRunning(true);
            try { await service.VerifyBackupOutcomeAsync(options, backupResult, true, ProgressReporter(), Cancellation.Token); ShowBackupResult(); }
            finally { SetRunning(false); Cancellation.Dispose(); Cancellation = null; if (backupResult.Operation.Status == ManagementStatus.Unknown) ActionButton.Enabled = false; }
        }
    }
}
