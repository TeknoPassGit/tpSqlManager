using System;
using System.Collections.Generic;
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
    public sealed class AttachForm : ManagementFormBase
    {
        private readonly ConnectionOptions options;
        private readonly ServerInfo server;
        private readonly AttachDetachService service;
        private readonly Func<ManagementResult, Task> completed;
        private readonly List<DatabaseFile> files = new List<DatabaseFile>();
        private readonly TextBox databaseBox, pathBox, targetBox, preview;
        private readonly DataGridView fileGrid;
        private readonly ComboBox modeBox, logSuggestions;
        private readonly CheckBox rebuildBox;
        public const string UpgradeWarning = "Yeni SQL Server sürümüne attach dosyaları yükseltebilir; eski sürüme geri takılamayabilir (örn. 2008 R2 → 2019). Orijinal MDF/NDF/LDF dosyalarının yedeğini alın. Bozuk MDF onarımı yapılmaz.";
        public const string RebuildWarning = "Log yeniden oluşturma her durumda mümkün değildir. Temiz kapanmış veritabanı ve tüm veri dosyaları gerekebilir. Log yedekleme zinciri etkilenir; sonrasında tam yedek gerekir. Önce kopya alın. Mevcut log silinmez/yeniden adlandırılmaz; otomatik kurtarma denenmez.";

        public AttachForm(ConnectionOptions connection, ServerInfo info, AttachDetachService managementService, Func<ManagementResult, Task> onCompleted = null, string defaultFolder = "")
            : base("Attach", connection.Server, info.Version + " • " + info.Edition)
        {
            options = connection; server = info; service = managementService; completed = onCompleted;
            var filePage = new TabPage("Dosyalar ve kopyalama") { BackColor = Background, ForeColor = Ink };
            var previewPage = new TabPage("SQL önizleme ve uyarılar") { BackColor = Background, ForeColor = Ink };
            ContentTabs.TabPages.AddRange(new[] { filePage, previewPage });
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8), ColumnCount = 1, RowCount = 7 };
            foreach (int height in new[] { 33, 44 }) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            foreach (int height in new[] { 44, 35, 44, 32 }) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height)); filePage.Controls.Add(layout);
            var dbRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            dbRow.Controls.Add(new Label { Text = "Veritabanı adı", AutoSize = true, Margin = new Padding(0, 5, 10, 0) });
            databaseBox = new TextBox { Width = 450, BackColor = Surface, ForeColor = Ink }; dbRow.Controls.Add(databaseBox); layout.Controls.Add(dbRow, 0, 0);
            var fileRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true, Margin = Padding.Empty };
            pathBox = new TextBox { Width = 550, BackColor = Surface, ForeColor = Ink, Margin = new Padding(0, 5, 4, 0) };
            var add = ButtonFor("Yolu ekle"); var browse = ButtonFor("Dosya seç…"); var remove = ButtonFor("Listeden kaldır"); browse.Enabled = server.IsLocal;
            fileRow.Controls.AddRange(new Control[] { pathBox, add, browse, remove }); layout.Controls.Add(fileRow, 0, 1);
            fileGrid = Grid(); fileGrid.Columns.Add("Kind", "Tür"); fileGrid.Columns.Add("Size", "Boyut / istemci"); fileGrid.Columns.Add("Path", "SQL Server dosya yolu"); fileGrid.Columns[0].FillWeight = 15; fileGrid.Columns[1].FillWeight = 35; fileGrid.Columns[2].FillWeight = 140;
            layout.Controls.Add(fileGrid, 0, 2);
            var suggestRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
            logSuggestions = new ComboBox { Width = 625, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Surface, ForeColor = Ink, Margin = new Padding(0, 5, 4, 0) };
            var suggestAdd = ButtonFor("Önerilen LDF'yi ekle"); suggestRow.Controls.AddRange(new Control[] { logSuggestions, suggestAdd }); layout.Controls.Add(suggestRow, 0, 3);
            modeBox = new ComboBox { Dock = DockStyle.Left, Width = 650, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Surface, ForeColor = Ink };
            modeBox.Items.AddRange(new object[] { "B) Kopyaları oluşturup attach et (orijinalleri korur)", "A) Seçilen orijinal dosyaları kullan (ayrı onay gerekir)" }); modeBox.SelectedIndex = server.IsLocal ? 0 : 1; layout.Controls.Add(modeBox, 0, 4);
            var targetRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
            targetRow.Controls.Add(new Label { Text = "Kopya hedefi", AutoSize = true, Margin = new Padding(0, 8, 8, 0) });
            targetBox = new TextBox { Text = defaultFolder ?? "", Width = 610, BackColor = Surface, ForeColor = Ink, Margin = new Padding(0, 5, 4, 0) }; var targetBrowse = ButtonFor("Klasör…"); targetBrowse.Enabled = server.IsLocal;
            targetRow.Controls.AddRange(new Control[] { targetBox, targetBrowse }); layout.Controls.Add(targetRow, 0, 5);
            rebuildBox = new TpSqlManager.Controls.DarkCheckBox { Text = "LDF yok: FOR ATTACH_REBUILD_LOG (varsayılan kapalı, ayrıca onaylanır)", AutoSize = true, Dock = DockStyle.Left }; layout.Controls.Add(rebuildBox, 0, 6);
            var warningLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 }; warningLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 180)); warningLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            warningLayout.Controls.Add(new Label { Dock = DockStyle.Fill, Padding = new Padding(10), Text = UpgradeWarning + "\r\n\r\n" + RebuildWarning + "\r\n\r\nUzak sunucunun C: yolu istemciye ait değildir. Kopyalama yalnızca yerelde veya kaynak/hedef UNC olduğunda yapılır. Dosya seçmek uzak sunucuya dosya aktarmaz." }, 0, 0);
            preview = TextArea(); preview.Font = new Font("Consolas", 10F); warningLayout.Controls.Add(preview, 0, 1); previewPage.Controls.Add(warningLayout);
            add.Click += async (s, e) => await AddFileAsync(pathBox.Text);
            browse.Click += async (s, e) =>
            {
                using (var dialog = new OpenFileDialog { Filter = "SQL dosyaları|*.mdf;*.ndf;*.ldf", Multiselect = true })
                    if (dialog.ShowDialog(this) == DialogResult.OK) foreach (string path in dialog.FileNames) await AddFileAsync(path);
            };
            remove.Click += (s, e) => { foreach (DataGridViewRow row in fileGrid.SelectedRows.Cast<DataGridViewRow>().OrderByDescending(r => r.Index)) files.RemoveAt(row.Index); RefreshFiles(); };
            suggestAdd.Click += async (s, e) => { if (logSuggestions.SelectedItem != null) await AddFileAsync(logSuggestions.SelectedItem.ToString()); };
            targetBrowse.Click += (s, e) => { using (var dialog = new FolderBrowserDialog { Description = "Yeni kopyaların hedef klasörünü seçin. Mevcut dosyalar üzerine yazılmaz." }) if (dialog.ShowDialog(this) == DialogResult.OK) targetBox.Text = dialog.SelectedPath; };
            databaseBox.TextChanged += (s, e) => UpdatePreview(); targetBox.TextChanged += (s, e) => UpdatePreview(); rebuildBox.CheckedChanged += (s, e) => UpdatePreview(); modeBox.SelectedIndexChanged += (s, e) => UpdatePreview();
            ActionButton.Click += async (s, e) => await AttachAsync();
            VerifyButton.Click += async (s, e) => await VerifyAsync();
            Details.Text = (server.IsLocal ? "Yerel sunucu doğrulandı. Varsayılan: kopyaları kullanın; hedef klasörü seçin." : "Uzak sunucu. Dosya yollarını SQL Server bilgisayarına göre manuel girin. C: yollarının istemcideki varlığı kontrol edilmez.") + "\r\nLDF önerileri yalnızca aynı klasördeki adaylardır; benzer ad kesin eşleşme değildir. Öneriler otomatik eklenmez.\r\n" + UpgradeWarning;
            UpdatePreview();
        }
        private async Task AddFileAsync(string path)
        {
            if (Running) return;
            try
            {
                path = ServerFilePaths.Normalize(path); var kind = ServerFilePaths.KindFromPath(path);
                if (files.Any(f => String.Equals(ServerFilePaths.Normalize(f.Path), path, StringComparison.OrdinalIgnoreCase))) throw new IOException("Dosya zaten listede.");
                if (kind == DatabaseFileKind.MDF && files.Any(f => f.Kind == DatabaseFileKind.MDF)) throw new IOException("Yalnızca bir MDF seçilebilir.");
                long? size = null;
                if (ServerFilePaths.CanInspectOnClient(server.IsLocal, path)) size = await Task.Run(() => { try { return (long?)new FileInfo(path).Length; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } });
                if (IsDisposed) return;
                files.Add(new DatabaseFile { Path = path, Kind = kind, Size = size });
                if (kind == DatabaseFileKind.MDF)
                {
                    if (String.IsNullOrWhiteSpace(databaseBox.Text)) databaseBox.Text = Path.GetFileNameWithoutExtension(path);
                    if (ServerFilePaths.CanInspectOnClient(server.IsLocal, path))
                    {
                        try { var candidates = await Task.Run(() => FileCopyService.SuggestLogs(path)); if (!IsDisposed) { logSuggestions.Items.Clear(); logSuggestions.Items.AddRange(candidates); logSuggestions.SelectedIndex = -1; } }
                        catch (Exception error) { Details.Text = "LDF önerileri okunamadı: " + error.Message; }
                    }
                }
                if (!IsDisposed) { RefreshFiles(); Details.Text = "Dosya eklendi: " + path + "\r\nLDF önerileri kesin eşleşme değildir; gerekli tüm dosyaları kontrol edin.\r\n" + UpgradeWarning; }
            }
            catch (Exception error) { if (!IsDisposed) Details.Text = error.Message; }
        }
        private void RefreshFiles()
        {
            fileGrid.Rows.Clear(); foreach (var file in files) fileGrid.Rows.Add(file.Kind, file.Size.HasValue ? (file.Size.Value / 1048576.0).ToString("0.00") + " MiB" : "Doğrulanamadı", file.Path); UpdatePreview();
        }
        private AttachRequest Request()
        { return new AttachRequest { Database = databaseBox.Text.Trim(), Files = files.ToList(), UseCopies = modeBox.SelectedIndex == 0, TargetDirectory = targetBox.Text.Trim(), RebuildLog = rebuildBox.Checked }; }
        private void UpdatePreview()
        {
            if (preview == null) return;
            targetBox.Enabled = modeBox.SelectedIndex == 0;
            try { preview.Text = AttachDetachService.AttachSql(Request()); } catch (Exception error) { preview.Text = "Önizleme için: " + error.Message; }
        }
        private async Task AttachAsync()
        {
            if (Running || service.IsBusy) return;
            AttachRequest request = Request();
            try { AttachDetachService.Validate(request); } catch (Exception error) { Details.Text = error.Message; return; }
            if (Confirmation("ATTACH\r\nSunucu: " + options.Server + "\r\nVeritabanı: " + request.Database + "\r\n" + (request.UseCopies ? "Hedef kopyalar: " + request.TargetDirectory : "ORİJİNAL dosyalar kullanılacak.") + "\r\n\r\n" + UpgradeWarning + "\r\nİşlemi onaylıyor musunuz?", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            request.Confirmed = true;
            if (!request.UseCopies)
            {
                if (Confirmation("Sunucu: " + options.Server + "\r\nVeritabanı: " + request.Database + "\r\nSeçilen ORİJİNAL dosyalar SQL Server tarafından değiştirilebilir/yükseltilebilir. Geri dönüş için dosya yedeği gerekir. Orijinallerle devam edilsin mi?", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                request.OriginalFilesApproved = true;
            }
            if (request.RebuildLog)
            {
                if (Confirmation("Sunucu: " + options.Server + "\r\nVeritabanı: " + request.Database + "\r\n" + RebuildWarning + "\r\nLog rebuild açıkça onaylanıyor mu?", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                request.RebuildApproved = true;
            }
            Cancellation = new CancellationTokenSource(); SetRunning(true);
            try { ShowResult(await service.AttachAsync(options, request, ProgressReporter(), Cancellation.Token)); if (completed != null) await completed(LastResult); }
            catch (Exception error) { ShowFailure(error); }
            finally { SetRunning(false); Cancellation.Dispose(); Cancellation = null; if (LastResult?.Status == ManagementStatus.Succeeded || LastResult?.Status == ManagementStatus.Unknown) ActionButton.Enabled = false; }
        }
        private async Task VerifyAsync()
        {
            if (LastResult == null || Running) return; SetRunning(true);
            try { ShowResult(await service.VerifyAsync(options, LastResult, true)); if (completed != null) await completed(LastResult); }
            finally { SetRunning(false); if (LastResult?.Status == ManagementStatus.Succeeded || LastResult?.Status == ManagementStatus.Unknown) ActionButton.Enabled = false; }
        }
    }
}
