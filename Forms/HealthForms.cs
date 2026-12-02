using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TpSqlManager.Models;
using TpSqlManager.Services;
namespace TpSqlManager.Forms
{
    public sealed class PropertiesForm : ManagementFormBase
    {
        private readonly ConnectionOptions options; private readonly string database;
        private readonly DataGridView values, files;
        public PropertiesForm(ConnectionOptions connection, string name) : base("Veritabanı Özellikleri", connection.Server, "Salt okunur")
        {
            options = connection; database = name; ActionButton.Text = "Yenile"; Details.Text = "Ayarlar değiştirilmez. Boyutlar ayrılmış dosya boyutlarıdır; boş alan değildir.";
            values = Grid(); files = Grid(); var first = new TabPage("Genel"); first.Controls.Add(values); var second = new TabPage("Dosyalar"); second.Controls.Add(files); ContentTabs.TabPages.AddRange(new[] { first, second });
            values.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells; files.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
            Shown += async (s, e) => await LoadAsync(); ActionButton.Click += async (s, e) => await LoadAsync();
        }
        private async Task LoadAsync()
        {
            if (Running) return; Cancellation = new CancellationTokenSource(); SetRunning(true);
            try { var data = await new DatabasePropertiesService().ReadAsync(options, database, Cancellation.Token); values.DataSource = data.Values; files.DataSource = data.Files; Details.Text = "Salt okunur • " + database + "\r\nBoyutlar ayrılmış dosya alanıdır. Yedek geçmişi msdb kayıtlarıyla sınırlıdır.\r\n" + String.Join("\r\n", data.Notices); }
            catch (OperationCanceledException) { Details.Text = "Metadata okuma iptal edildi."; }
            catch (Exception error) { ShowFailure(error); }
            finally { SetRunning(false); Cancellation.Dispose(); Cancellation = null; }
        }
    }
    public sealed class HealthForm : ManagementFormBase
    {
        private readonly ConnectionOptions options; private readonly ComboBox databaseBox, methodBox; private readonly TextBox preview, report;
        private readonly Button copyButton, saveButton; private HealthResult healthResult;
        public HealthForm(ConnectionOptions connection, DatabaseInfo[] databases, string selected) : base("Veritabanı Bütünlük Kontrolü", connection.Server, "DBCC CHECKDB")
        {
            options = connection; ActionButton.Text = "Başlat";
            var page = new TabPage("Kontrol") { BackColor = Background, ForeColor = Ink }; var output = new TabPage("Sonuç / SQL mesajları"); ContentTabs.TabPages.AddRange(new[] { page, output });
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 5, ColumnCount = 1, Padding = new Padding(10) };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44)); page.Controls.Add(layout);
            databaseBox = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Surface, ForeColor = Ink };
            databaseBox.Items.AddRange(databases.Cast<object>().ToArray()); databaseBox.SelectedItem = databases.FirstOrDefault(d => d.Name == selected); if (databaseBox.SelectedIndex < 0 && databaseBox.Items.Count > 0) databaseBox.SelectedIndex = 0;
            methodBox = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Surface, ForeColor = Ink }; methodBox.Items.AddRange(new object[] { "Hızlı fiziksel kontrol — PHYSICAL_ONLY", "Tam bütünlük kontrolü" }); methodBox.SelectedIndex = 0;
            layout.Controls.Add(databaseBox, 0, 0); layout.Controls.Add(methodBox, 0, 1); layout.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "Büyük veritabanlarında uzun sürebilir ve sunucu kaynaklarını kullanır.\r\nPHYSICAL_ONLY mantıksal kontrollerin tamamını içermez. Otomatik onarım yapılmaz." }, 0, 2);
            preview = TextArea(); layout.Controls.Add(preview, 0, 3); var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true }; copyButton = ButtonFor("Sonucu kopyala"); saveButton = ButtonFor("Metin olarak kaydet"); actions.Controls.AddRange(new Control[] { copyButton, saveButton }); layout.Controls.Add(actions, 0, 4);
            var reportPanel = new Panel { Dock = DockStyle.Fill, BackColor = Surface };
            report = TextArea(); reportPanel.Controls.Add(report); output.Controls.Add(reportPanel); Details.Text = "sysadmin veya db_owner yetkisi gerekir. SQL yalnızca seçilen kontrolü çalıştırır. İptal edilen kontrol tamamlanmış sayılmaz.";
            databaseBox.SelectedIndexChanged += (s, e) => UpdateSql(); methodBox.SelectedIndexChanged += (s, e) => UpdateSql(); UpdateSql();
            ActionButton.Click += async (s, e) => await RunCheckAsync(); copyButton.Click += (s, e) => { try { if (!String.IsNullOrEmpty(report.Text)) Clipboard.SetText(report.Text); } catch (Exception error) { ShowFailure(error); } };
            saveButton.Click += async (s, e) => { if (healthResult == null) return; using (var dialog = new SaveFileDialog { Filter = "Metin (*.txt)|*.txt", DefaultExt = "txt", AddExtension = true, OverwritePrompt = true, FileName = "CHECKDB-sonuc.txt" }) if (dialog.ShowDialog(this) == DialogResult.OK) { string text = report.Text; try { await Task.Run(() => File.WriteAllText(dialog.FileName, text, new System.Text.UTF8Encoding(true))); } catch (Exception error) { ShowFailure(error); } } };
        }
        private void UpdateSql() { preview.Text = databaseBox.SelectedItem == null ? "Veritabanı seçin." : DatabaseHealthService.BuildSql(databaseBox.SelectedItem.ToString(), methodBox.SelectedIndex == 0); }
        private async Task RunCheckAsync()
        {
            if (Running || databaseBox.SelectedItem == null || ManagementOperationGate.IsBusy) return;
            // Activate the output page so all native parents exist on the UI thread before SQL.
            ContentTabs.SelectedIndex = 1;
            var outputHandle = report.Handle;
            string database = databaseBox.SelectedItem.ToString(); bool physical = methodBox.SelectedIndex == 0;
            Cancellation = new CancellationTokenSource(); healthResult = null; report.Clear(); SetRunning(true);
            try
            {
                healthResult = await new DatabaseHealthService().CheckAsync(options, database, physical, Cancellation.Token);
                report.Text = healthResult.Report(options.Server, database); Details.Text = report.Text;
                var outcome = healthResult.Status == HealthStatus.NoErrorsDetected ? LogOutcome.Success : healthResult.Status == HealthStatus.IntegrityErrors ? LogOutcome.IntegrityErrors : healthResult.Status == HealthStatus.Cancelled ? LogOutcome.Cancelled : healthResult.Status == HealthStatus.Unknown ? LogOutcome.Unknown : LogOutcome.Failure;
                Logger?.Write(LogOperation.Health, options.Server, database, healthResult.Duration, outcome, healthResult.Messages.FirstOrDefault(m => m.Severity >= 11)?.Number);
            }
            catch (Exception error) { ShowFailure(error); }
            finally
            {
                SetRunning(false);
                if (healthResult != null)
                {
                    ProgressText.Text = HealthResult.Label(healthResult.Status); ContentTabs.SelectedIndex = 1;
                    report.Text = healthResult.Report(options.Server, database); report.BackColor = Surface; report.ForeColor = Ink; report.BringToFront(); report.Refresh();
                }
                Cancellation.Dispose(); Cancellation = null;
            }
        }
    }
}
