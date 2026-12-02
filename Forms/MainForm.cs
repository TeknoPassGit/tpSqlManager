using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TpSqlManager.Helpers;
using TpSqlManager.Models;
using TpSqlManager.Services;

namespace TpSqlManager.Forms
{
    public partial class MainForm : Form
    {
        private readonly SqlConnectionService connectionService = new SqlConnectionService();
        private readonly DatabaseService databaseService = new DatabaseService();
        private readonly SettingsService settingsService;
        private CancellationTokenSource lifetime = new CancellationTokenSource();
        private ConnectionOptions session;
        private bool busy;

        public MainForm() : this(new SettingsService()) { }

        public MainForm(SettingsService settings)
        {
            settingsService = settings ?? throw new ArgumentNullException(nameof(settings));
            appSettings = settingsService.LoadOptions();
            logService = new LogService(System.IO.Path.Combine(settingsService.DataDirectory, "Logs")) { RetentionDays = appSettings.LogRetentionDays };
            InitializeComponent();
            authenticationBox.SelectedIndexChanged += (s, e) => UpdateControls();
            connectButton.Click += async (s, e) => await ConnectAsync(false);
            testButton.Click += async (s, e) => await ConnectAsync(true);
            disconnectButton.Click += (s, e) => Disconnect();
            refreshButton.Click += async (s, e) => await RefreshAsync();
            explorer.BeforeExpand += async (s, e) => await ExpandNodeAsync(e.Node);
            explorer.AfterSelect += (s, e) =>
            {
                var node = e.Node;
                while (node != null && !(node.Tag is DatabaseInfo)) node = node.Parent;
                if (node != null) databaseBox.SelectedItem = (DatabaseInfo)node.Tag;
            };
            databaseBox.SelectedIndexChanged += (s, e) => DatabaseSelectionChanged();
            Shown += async (s, e) => await DiscoverAsync();
            InitializeQueryWorkspace();
            InitializeManagement();
            InitializeExtras();
            FormClosing += (s, e) =>
            {
                if (managementDialogOpen || managementService.IsBusy) { MessageBox.Show(this, "Attach/Detach/Backup/Restore işlemi veya penceresi açık. Önce yönetim penceresinde işlemin sonucunu doğrulayın ve pencereyi kapatın.", "Yönetim işlemi", MessageBoxButtons.OK, MessageBoxIcon.Warning); e.Cancel = true; return; }
                if (!ConfirmAllDocuments()) { e.Cancel = true; return; }
                DisposeQuerySessions(); lifetime.Cancel(); if (session != null) session.Password = null; passwordBox.Clear();
                SavePlacement();
            };
            UpdateControls();
        }

        private async Task DiscoverAsync()
        {
            try
            {
                foreach (var server in settingsService.Load()) serverBox.Items.Add(server);
            }
            catch (Exception error) { ShowMessage("Sunucu geçmişi okunamadı: " + error.Message); }
            try
            {
                var names = await new SqlServerDiscoveryService().DiscoverLocalAsync();
                if (IsDisposed) return;
                foreach (var name in names) if (!serverBox.Items.Contains(name)) serverBox.Items.Add(name);
                if (String.IsNullOrWhiteSpace(serverBox.Text) && serverBox.Items.Count > 0) serverBox.SelectedIndex = 0;
                ShowMessage(names.Length + " yerel SQL Server örneği bulundu. Manuel sunucu adresi de girebilirsiniz.");
            }
            catch (Exception error) { if (!IsDisposed) ShowMessage("Yerel örnekler bulunamadı: " + error.Message); }
        }

        private ConnectionOptions ReadOptions()
        {
            return new ConnectionOptions { Server = serverBox.Text.Trim(), WindowsAuthentication = authenticationBox.SelectedIndex == 0, UserName = userBox.Text, Password = passwordBox.Text, Timeout = (int)timeoutBox.Value, Encrypt = encryptBox.Checked, TrustServerCertificate = trustBox.Checked };
        }

        private async Task ConnectAsync(bool testOnly)
        {
            if (busy || session != null) return;
            var options = ReadOptions();
            var connectionWatch = Stopwatch.StartNew();
            await RunAsync(async token =>
            {
                var info = await connectionService.TestAsync(options, token);
                logService.Write(LogOperation.Connection, options.Server, null, connectionWatch.Elapsed, LogOutcome.Success);
                token.ThrowIfCancellationRequested();
                if (!testOnly)
                {
                    var databases = await databaseService.GetDatabasesAsync(options, token);
                    token.ThrowIfCancellationRequested();
                    session = options;
                    activeServerInfo = info;
                    serverSession = Guid.NewGuid();
                    PopulateDatabases(databases, info.Name);
                    versionLabel.Text = "SQL Server " + info.Version + " • " + info.Edition;
                    connectionStatus.Text = "● Bağlı";
                    serverStatus.Text = "Sunucu: " + options.Server;
                    passwordBox.Clear();
                    NewQuery();
                    try { settingsService.Remember(options.Server); }
                    catch (Exception error) { ShowMessage("Sunucu geçmişi kaydedilemedi: " + error.Message); }
                }
                ShowMessage((testOnly ? "Bağlantı testi başarılı: " : "Bağlantı kuruldu: ") + info.Name + " • " + info.Version + " • " + info.Edition + "\r\nNesneler SQL Server kullanıcısının yetkileri kapsamında listelenir.");
            }, LogOperation.Connection);
            if (testOnly || session != options) options.Password = null;
        }

        private void PopulateDatabases(System.Collections.Generic.List<DatabaseInfo> databases, string name)
        {
            var selected = databaseBox.SelectedItem as DatabaseInfo;
            explorer.BeginUpdate();
            try
            {
                explorer.Nodes.Clear(); databaseBox.Items.Clear();
                var root = explorer.Nodes.Add(name);
                var group = root.Nodes.Add("Veritabanları (" + databases.Count + ")");
                foreach (var database in databases)
                {
                    var node = group.Nodes.Add(database.Name + (database.IsSystem ? " [Sistem]" : "") + " • " + database.State + (database.CanAccess ? "" : " • Erişim yok"));
                    node.Tag = database;
                    if (database.State == "ONLINE" && database.CanAccess) { node.Nodes.Add("Yüklemek için açın…"); databaseBox.Items.Add(database); }
                }
                root.Expand(); group.Expand();
                if (databaseBox.Items.Count > 0)
                    databaseBox.SelectedItem = databaseBox.Items.Cast<DatabaseInfo>().FirstOrDefault(d => selected != null && d.Name == selected.Name) ?? databaseBox.Items.Cast<DatabaseInfo>().FirstOrDefault(d => d.Name == "master") ?? databaseBox.Items[0];
            }
            finally { explorer.EndUpdate(); }
        }

        private async Task ExpandDatabaseAsync(TreeNode node)
        {
            var database = node.Tag as DatabaseInfo;
            if (database == null || session == null || busy || node.Nodes.Count != 1 || node.Nodes[0].Tag != null || node.Nodes[0].Text != "Yüklemek için açın…") return;
            await RunAsync(async token =>
            {
                var tables = await databaseService.GetTablesAsync(session, database.Name, token);
                token.ThrowIfCancellationRequested();
                node.Nodes.Clear();
                var folder = node.Nodes.Add("Tablolar (" + tables.Count + ")");
                foreach (var table in tables)
                {
                    var tableNode = new TreeNode(table.ToString()) { Tag = table };
                    tableNode.Nodes.Add("Yüklemek için açın…"); folder.Nodes.Add(tableNode);
                }
                foreach (var kind in new[] { "V", "P" })
                {
                    var objectFolder = node.Nodes.Add(kind == "V" ? "Views" : "Stored Procedures");
                    objectFolder.Tag = new ObjectFolder { Database = database.Name, Kind = kind };
                    objectFolder.Nodes.Add("Yüklemek için açın…");
                }
                folder.Expand(); node.Expand();
                ShowMessage(database.Name + ": " + tables.Count + " kullanıcı tablosu listelendi.");
            });
        }

        private async Task RefreshAsync()
        {
            if (session == null || busy) return;
            await RunAsync(async token =>
            {
                var databases = await databaseService.GetDatabasesAsync(session, token);
                token.ThrowIfCancellationRequested(); PopulateDatabases(databases, session.Server);
                ShowMessage("Veritabanı listesi yenilendi.");
            });
        }

        private async Task RunAsync(Func<CancellationToken, Task> operation, LogOperation logOperation = LogOperation.AppError)
        {
            if (busy) return;
            busy = true; UpdateControls();
            var watch = Stopwatch.StartNew();
            try { await operation(lifetime.Token); }
            catch (OperationCanceledException) { logService.Write(logOperation, session?.Server ?? serverBox.Text, null, watch.Elapsed, LogOutcome.Cancelled); if (!IsDisposed) ShowMessage("İşlem iptal edildi."); }
            catch (Exception error) { logService.Write(logOperation, session?.Server ?? serverBox.Text, null, watch.Elapsed, LogOutcome.Failure, (error as System.Data.SqlClient.SqlException)?.Number); if (!IsDisposed) ShowMessage(SqlErrorFormatter.Format(error)); }
            finally
            {
                busy = false;
                if (!IsDisposed) { durationStatus.Text = "Süre: " + watch.Elapsed.TotalSeconds.ToString("0.00") + " sn"; UpdateControls(); }
            }
        }

        private void Disconnect()
        {
            if (managementDialogOpen || managementService.IsBusy) { ShowMessage("Yönetim işlemi/penceresi açıkken bağlantı kesilemez."); return; }
            if (busy) { lifetime.Cancel(); ShowMessage("İptal ediliyor…"); return; }
            if (!ConfirmDisconnect()) return;
            if (session != null) logService.Write(LogOperation.Connection, session.Server, null, TimeSpan.Zero, LogOutcome.Success);
            InvalidateQuerySessions();
            lifetime.Cancel(); lifetime.Dispose(); lifetime = new CancellationTokenSource();
            if (session != null) session.Password = null;
            session = null; passwordBox.Clear(); explorer.Nodes.Clear(); explorer.Nodes.Add("Sunucuya bağlanın"); databaseBox.Items.Clear();
            connectionStatus.Text = "● Bağlı değil"; serverStatus.Text = "Sunucu: —"; databaseStatus.Text = "Veritabanı: —";
            versionLabel.Text = "SQL Server • Bağlantı bekleniyor"; ShowMessage("Bağlantı kapatıldı."); UpdateControls();
        }
        private void UpdateControls()
        {
            if (!busy && lifetime.IsCancellationRequested) { lifetime.Dispose(); lifetime = new CancellationTokenSource(); }
            bool editable = !busy && session == null;
            serverBox.Enabled = authenticationBox.Enabled = timeoutBox.Enabled = encryptBox.Enabled = trustBox.Enabled = editable;
            userBox.Enabled = passwordBox.Enabled = editable && authenticationBox.SelectedIndex == 1;
            connectButton.Enabled = testButton.Enabled = editable;
            disconnectButton.Enabled = busy || session != null; disconnectButton.Text = busy ? "İptal et" : "Bağlantıyı kes";
            refreshButton.Enabled = databaseBox.Enabled = session != null && !busy;
            explorer.Enabled = !busy; UseWaitCursor = busy;
            UpdateQueryControls();
            UpdateManagementControls();
        }
        private void ShowMessage(string message) { messages.AppendText(Environment.NewLine + DateTime.Now.ToString("HH:mm:ss") + "  " + message + Environment.NewLine); }
    }
}
