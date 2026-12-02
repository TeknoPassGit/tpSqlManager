using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TpSqlManager.Models;
using TpSqlManager.Services;

namespace TpSqlManager.Forms
{
    public sealed class DetachForm : ManagementFormBase
    {
        private readonly ConnectionOptions options;
        private readonly AttachDetachService service;
        private readonly Func<DetachInfo, Task<bool>> prepare;
        private readonly Func<ManagementResult, Task> completed;
        private readonly Func<DetachInfo, string> documentSummary;
        private readonly ComboBox databaseBox;
        private readonly TextBox preview, queryTabs;
        private readonly DataGridView fileGrid, connections;
        private DetachInfo snapshot;
        private bool loading;
        private int loadVersion;

        public DetachForm(ConnectionOptions connection, ServerInfo server, AttachDetachService managementService, DatabaseInfo[] databases, string selectedDatabase, Func<DetachInfo, Task<bool>> prepareQueries, Func<ManagementResult, Task> onCompleted, Func<DetachInfo, string> summarize)
            : base("Detach", connection.Server, server.Version + " • " + server.Edition)
        {
            options = connection; service = managementService; prepare = prepareQueries; completed = onCompleted; documentSummary = summarize;
            var filePage = new TabPage("Veritabanı ve dosyalar") { BackColor = Background, ForeColor = Ink };
            var sessionPage = new TabPage("Aktif bağlantılar ve sorgu sekmeleri") { BackColor = Background, ForeColor = Ink };
            var sqlPage = new TabPage("İşlem önizlemesi") { BackColor = Background, ForeColor = Ink }; ContentTabs.TabPages.AddRange(new[] { filePage, sessionPage, sqlPage });
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Padding = new Padding(8) }; layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            databaseBox = new ComboBox { Width = 650, Dock = DockStyle.Left, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Surface, ForeColor = Ink };
            foreach (var database in databases.Where(d => !d.IsSystem)) databaseBox.Items.Add(database);
            databaseBox.SelectedItem = databaseBox.Items.Cast<DatabaseInfo>().FirstOrDefault(d => d.Name == selectedDatabase);
            if (databaseBox.SelectedIndex < 0 && databaseBox.Items.Count > 0) databaseBox.SelectedIndex = 0;
            layout.Controls.Add(databaseBox, 0, 0);
            fileGrid = Grid(); fileGrid.Columns.Add("Kind", "Tür"); fileGrid.Columns.Add("Size", "Boyut (MiB)"); fileGrid.Columns.Add("Path", "Fiziksel dosya yolu (Ctrl+C ile kopyalanabilir)"); fileGrid.Columns[2].FillWeight = 300;
            layout.Controls.Add(fileGrid, 0, 1); filePage.Controls.Add(layout);
            var sessionLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 }; sessionLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 60)); sessionLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
            connections = Grid(); connections.Columns.Add("Id", "Oturum"); connections.Columns.Add("Login", "Kullanıcı"); connections.Columns.Add("Host", "Bilgisayar"); connections.Columns.Add("Program", "Uygulama"); connections.Columns.Add("Status", "Durum"); connections.Columns.Add("Tran", "Açık tran.");
            queryTabs = TextArea(); sessionLayout.Controls.Add(connections, 0, 0); sessionLayout.Controls.Add(queryTabs, 0, 1); sessionPage.Controls.Add(sessionLayout);
            preview = TextArea(); preview.Font = new System.Drawing.Font("Consolas", 10F); sqlPage.Controls.Add(preview);
            databaseBox.SelectedIndexChanged += async (s, e) => await LoadAsync();
            Shown += async (s, e) => await LoadAsync();
            ActionButton.Click += async (s, e) => await DetachAsync(); VerifyButton.Click += async (s, e) => await VerifyAsync(); ActionButton.Enabled = false;
        }
        private async Task LoadAsync()
        {
            if (Running) return;
            string database = databaseBox.SelectedItem?.ToString(); if (database == null) return;
            int version = ++loadVersion; loading = true; ActionButton.Enabled = false;
            try
            {
                var info = await service.InspectAsync(options, database, CancellationToken.None);
                if (IsDisposed || version != loadVersion) return;
                snapshot = info; fileGrid.Rows.Clear(); connections.Rows.Clear();
                LastResult = null; VerifyButton.Visible = false;
                if (snapshot == null) { Details.Text = "Veritabanı artık sunucuya bağlı değil."; return; }
                foreach (var file in snapshot.Files) fileGrid.Rows.Add(file.Kind, (file.Size.Value / 1048576.0).ToString("0.00"), file.Path);
                foreach (var item in snapshot.Connections) connections.Rows.Add(item.SessionId, item.Login, item.Host, item.Program, item.State, item.OpenTransactions);
                queryTabs.Text = documentSummary?.Invoke(snapshot) ?? "Uygulama içi sorgu oturumu yok.";
                preview.Text = AttachDetachService.DetachSql(database) + "\r\n\r\n-- KILL, SINGLE_USER veya ROLLBACK IMMEDIATE uygulanmaz.\r\n-- Dosyalar silinmez; erişim modu değiştirilmez.";
                Details.Text = "Sunucu: " + options.Server + "\r\nVeritabanı: " + database + " • " + snapshot.State + " • " + snapshot.AccessMode + "\r\nAktif bağlantı: " + snapshot.Connections.Count + ". Dış oturumlar zorla kapatılmaz. Uygulama oturumları ancak ayrı onayla kapatılır; sorgu metinleri korunur.";
            }
            catch (Exception error) { if (!IsDisposed && version == loadVersion) { snapshot = null; Details.Text = AttachDetachService.DescribeError(error); } }
            finally { if (!IsDisposed && version == loadVersion) { loading = false; ActionButton.Enabled = snapshot != null && snapshot.DatabaseId > 4; } }
        }
        private async Task DetachAsync()
        {
            if (Running || loading || service.IsBusy || snapshot == null) return;
            if (Confirmation("DETACH\r\nSunucu: " + options.Server + "\r\nVeritabanı: " + snapshot.Database + "\r\nFiziksel dosyalar korunacak. Aktif dış bağlantılar zorla sonlandırılmayacak. İşlemi onaylıyor musunuz?", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            Cancellation = new CancellationTokenSource(); SetRunning(true);
            try
            {
                if (prepare != null && !await prepare(snapshot)) { Details.Text = "Sorgu oturumlarını kapatma onayı verilmedi veya oturumlar henüz kapanmadı. Detach çalıştırılmadı."; return; }
                ShowResult(await service.DetachAsync(options, snapshot.Database, true, ProgressReporter(), Cancellation.Token));
                if (LastResult.Status == ManagementStatus.Succeeded) { connections.Rows.Clear(); queryTabs.Text = "Detach doğrulandı. Onaylanan uygulama oturumları kapatıldı; sorgu metinleri sekmelerde korundu. Bu listede artık eski aktif bağlantı bilgisi gösterilmez."; }
                if (completed != null) await completed(LastResult);
            }
            catch (Exception error) { Details.Text = AttachDetachService.DescribeError(error); }
            finally { SetRunning(false); Cancellation.Dispose(); Cancellation = null; if (LastResult?.Status == ManagementStatus.Succeeded || LastResult?.Status == ManagementStatus.Unknown) ActionButton.Enabled = false; }
        }
        private async Task VerifyAsync()
        {
            if (LastResult == null || Running) return; SetRunning(true);
            try { ShowResult(await service.VerifyAsync(options, LastResult, false)); if (completed != null) await completed(LastResult); }
            finally { SetRunning(false); if (LastResult?.Status == ManagementStatus.Succeeded || LastResult?.Status == ManagementStatus.Unknown) ActionButton.Enabled = false; }
        }
    }
}
