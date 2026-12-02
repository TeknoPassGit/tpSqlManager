using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TpSqlManager.Models;
using TpSqlManager.Services;

namespace TpSqlManager.Forms
{
    public partial class MainForm
    {
        private readonly AttachDetachService managementService = new AttachDetachService();
        private readonly BackupRestoreService backupRestoreService = new BackupRestoreService();
        private ServerInfo activeServerInfo;
        private bool managementDialogOpen;

        private void InitializeManagement()
        {
            attachButton.Click += (s, e) => OpenAttach(); detachButton.Click += (s, e) => OpenDetach();
            backupButton.Click += (s, e) => OpenBackup(); restoreButton.Click += (s, e) => OpenRestore();
        }
        private void UpdateManagementControls()
        {
            bool enabled = session != null && !busy && !managementDialogOpen && !managementService.IsBusy;
            attachButton.Enabled = detachButton.Enabled = backupButton.Enabled = restoreButton.Enabled = healthButton.Enabled = enabled;
            if (managementDialogOpen || managementService.IsBusy) { disconnectButton.Enabled = false; refreshButton.Enabled = false; }
        }
        private void OpenAttach()
        {
            if (session == null || busy || managementDialogOpen || managementService.IsBusy) return;
            managementDialogOpen = true; UpdateManagementControls();
            try { using (var form = new AttachForm(session, activeServerInfo, managementService, ManagementCompletedAsync, appSettings.AttachFolder) { Logger = logService }) form.ShowDialog(this); }
            finally { managementDialogOpen = false; UpdateControls(); }
        }
        private void OpenDetach()
        {
            if (session == null || busy || managementDialogOpen || managementService.IsBusy) return;
            var databases = explorer.Nodes.Cast<TreeNode>().SelectMany(n => n.Nodes.Cast<TreeNode>()).SelectMany(n => n.Nodes.Cast<TreeNode>()).Select(n => n.Tag as DatabaseInfo).Where(d => d != null && !d.IsSystem).ToArray();
            if (databases.Length == 0) { ShowMessage("Ayrılabilecek kullanıcı veritabanı yok."); return; }
            string selected = FindDatabase(explorer.SelectedNode)?.Name ?? databaseBox.SelectedItem?.ToString();
            managementDialogOpen = true; UpdateManagementControls();
            try { using (var form = new DetachForm(session, activeServerInfo, managementService, databases, selected, PrepareDatabaseDetachAsync, ManagementCompletedAsync, DescribeDatabaseDocuments) { Logger = logService }) form.ShowDialog(this); }
            finally { managementDialogOpen = false; UpdateControls(); }
        }
        private QueryDocument[] DatabaseDocuments(DetachInfo info)
        {
            var ids = info.Connections.Select(c => c.SessionId).ToArray();
            return Documents.Where(d => !d.Invalidated && d.ServerSession == serverSession &&
                (String.Equals(d.Database, info.Database, StringComparison.Ordinal) || String.Equals(d.Execution.Database, info.Database, StringComparison.Ordinal) || (d.Execution.SessionId.HasValue && ids.Contains(d.Execution.SessionId.Value)))).ToArray();
        }
        private string DescribeDatabaseDocuments(DetachInfo info)
        {
            var documents = DatabaseDocuments(info);
            return documents.Length == 0 ? "Bu veritabanına ait uygulama içi sorgu sekmesi yok." : String.Join("\r\n", documents.Select(d => d.Name + " • " + d.Database + (d.Running ? " • ÇALIŞIYOR" : " • Bekliyor") + " • Transaction: " + (d.Execution.TransactionCount?.ToString() ?? "Bilinmiyor") + (d.Dirty ? " • Kaydedilmemiş metin var" : "")));
        }
        private Task<bool> PrepareDatabaseDetachAsync(DetachInfo info) { return PrepareDatabaseSessionsAsync(info, "DETACH"); }
        private async Task<bool> PrepareDatabaseSessionsAsync(DetachInfo info, string operation)
        {
            var documents = DatabaseDocuments(info);
            if (documents.Length == 0) return true;
            if (ask(operation + "\r\nSunucu: " + session.Server + "\r\nVeritabanı: " + info.Database + "\r\n" + DescribeDatabaseDocuments(info) + "\r\n\r\nYalnızca bu veritabanına ait sorgu oturumları kapatılsın mı? Çalışan sorgular iptal edilir; açık transaction'lar SQL Server tarafından geri alınabilir. Tamamlanmış işlemler geri alınmaz. Kaydedilmemiş metinler dahil sekmeler korunur, eski oturumda tekrar çalıştırılamaz. Diğer veritabanlarının oturumlarına dokunulmaz.", MessageBoxButtons.YesNo) != DialogResult.Yes) return false;
            foreach (var document in documents) { document.Invalidated = true; document.Cancellation?.Cancel(); document.Execution.Dispose(); }
            foreach (TabPage page in editorTabs.TabPages) page.Text = ((QueryDocument)page.Tag).Title;
            UpdateQueryControls();
            var deadline = DateTime.UtcNow.AddSeconds(8);
            while (documents.Any(d => d.Execution.IsRunning) && DateTime.UtcNow < deadline) await Task.Delay(50);
            if (documents.Any(d => d.Execution.IsRunning)) { ShowMessage("İlgili sorgu henüz kapanmadı. Yönetim işlemi denenmedi; sorgu tamamlandıktan sonra yeniden inceleyin."); return false; }
            return true;
        }
        private async Task ManagementCompletedAsync(ManagementResult result)
        {
            if (session == null) return;
            switchingDocument = true;
            try
            {
            await RefreshAsync();
            if (result.Status == ManagementStatus.Succeeded)
            {
                var node = explorer.Nodes.Cast<TreeNode>().SelectMany(n => n.Nodes.Cast<TreeNode>()).SelectMany(n => n.Nodes.Cast<TreeNode>()).FirstOrDefault(n => (n.Tag as DatabaseInfo)?.Name == result.Database);
                if (node != null) { explorer.SelectedNode = node; node.EnsureVisible(); }
                else
                {
                    foreach (var document in Documents.Where(d => d.ServerSession == serverSession && !d.Invalidated && String.Equals(d.Database, result.Database, StringComparison.Ordinal)))
                    { document.Invalidated = true; document.Cancellation?.Cancel(); document.Execution.Dispose(); }
                    foreach (TabPage page in editorTabs.TabPages) page.Text = ((QueryDocument)page.Tag).Title;
                }
            }
            }
            finally { switchingDocument = false; }
            if (ActiveDocument != null) SelectDocument();
            UpdateQueryControls(); ShowMessage("Yönetim sonucu: " + result.Status + " • " + result.Database + "\r\n" + result.Detail);
        }
        private DatabaseInfo[] ManagementDatabases()
        { return explorer.Nodes.Cast<TreeNode>().SelectMany(n => n.Nodes.Cast<TreeNode>()).SelectMany(n => n.Nodes.Cast<TreeNode>()).Select(n => n.Tag as DatabaseInfo).Where(d => d != null).ToArray(); }
        private void OpenBackup()
        {
            if (session == null || busy || managementDialogOpen || ManagementOperationGate.IsBusy) return;
            managementDialogOpen = true; UpdateManagementControls();
            try { using (var form = new BackupForm(session, activeServerInfo, backupRestoreService, ManagementDatabases(), FindDatabase(explorer.SelectedNode)?.Name ?? databaseBox.SelectedItem?.ToString(), appSettings.BackupFolder) { Logger = logService }) form.ShowDialog(this); }
            finally { managementDialogOpen = false; UpdateControls(); }
        }
        private void OpenRestore()
        {
            if (session == null || busy || managementDialogOpen || ManagementOperationGate.IsBusy) return;
            managementDialogOpen = true; UpdateManagementControls();
            try
            {
                using (var form = new RestoreForm(session, activeServerInfo, backupRestoreService, info => PrepareDatabaseSessionsAsync(info, "RESTORE"), ManagementCompletedAsync, database => NewQuery("DBCC CHECKDB (" + TpSqlManager.Helpers.SqlNames.Quote(database) + ") WITH NO_INFOMSGS;", database)) { Logger = logService }) form.ShowDialog(this);
            }
            finally { managementDialogOpen = false; UpdateControls(); }
        }
    }
}
