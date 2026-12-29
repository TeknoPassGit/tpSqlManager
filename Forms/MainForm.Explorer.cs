using System;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using TpSqlManager.Models;
using TpSqlManager.Services;

namespace TpSqlManager.Forms
{
    public partial class MainForm
    {
        private async Task ExpandNodeAsync(TreeNode node)
        {
            if (node.Tag is DatabaseInfo) { await ExpandDatabaseAsync(node); return; }
            if (session == null || busy || node.Nodes.Count != 1 || node.Nodes[0].Text != "Yüklemek için açın…") return;
            var folder = node.Tag as ObjectFolder;
            if (folder != null)
            {
                await RunAsync(async token =>
                {
                    var objects = await databaseService.GetObjectsAsync(session, folder.Database, folder.Kind, token);
                    token.ThrowIfCancellationRequested(); node.Nodes.Clear();
                    foreach (var item in objects) node.Nodes.Add(new TreeNode(item.ToString()) { Tag = item });
                    node.Expand();
                });
                return;
            }
            var table = node.Tag as TableInfo;
            var database = FindDatabase(node);
            if (table == null || table.Kind != "U" || database == null) return;
            await RunAsync(async token =>
            {
                var columns = await databaseService.GetColumnsAsync(session, database.Name, table, token);
                token.ThrowIfCancellationRequested(); node.Nodes.Clear();
                foreach (var column in columns)
                    node.Nodes.Add(column.Name + " · " + column.DataType + (column.Nullable ? " · NULL" : " · NOT NULL") + (column.PrimaryKey ? " · PK" : "") + (column.Identity ? " · IDENTITY" : ""));
                node.Expand();
            });
        }
        private static DatabaseInfo FindDatabase(TreeNode node)
        {
            while (node != null) { if (node.Tag is DatabaseInfo) return (DatabaseInfo)node.Tag; node = node.Parent; }
            return null;
        }
        private void InitializeExplorerMenu()
        {
            var menu = new ContextMenuStrip(components);
            foreach (var pair in new[] { new[] { "İlk 100 kaydı göster", "100" }, new[] { "İlk 1000 kaydı göster", "1000" }, new[] { "Kayıt sayısı", "COUNT" }, new[] { "Tablo yapısı", "STRUCTURE" }, new[] { "SELECT sorgusu oluştur", "SELECT" }, new[] { "INSERT sorgusu oluştur", "INSERT" }, new[] { "UPDATE sorgusu oluştur", "UPDATE" }, new[] { "DELETE sorgusu oluştur", "DELETE" }, new[] { "Tablo adını kopyala", "COPY" } })
            {
                string action = pair[1]; menu.Items.Add(pair[0], null, async (s, e) => await TableActionAsync(action));
            }
            var createItem = menu.Items.Add("CREATE SQL kodunu aç", null, async (s, e) => await ObjectScriptAsync(false));
            var editItem = menu.Items.Add("Düzenleme SQL kodunu aç (ALTER)", null, async (s, e) => await ObjectScriptAsync(true));
            var detachItem = menu.Items.Add("Detach…", null, (s, e) => OpenDetach());
            var backupItem = menu.Items.Add("Yedek Al…", null, (s, e) => OpenBackup());
            var propertiesItem = menu.Items.Add("Özellikler…", null, (s, e) => OpenProperties());
            var healthItem = menu.Items.Add("Veritabanı Bütünlük Kontrolü…", null, (s, e) => OpenHealth());
            menu.Opening += (s, e) =>
            {
                var selectedObject = explorer.SelectedNode?.Tag as TableInfo;
                bool table = selectedObject != null && selectedObject.Kind == "U";
                bool scriptable = selectedObject != null && (selectedObject.Kind == "U" || selectedObject.Kind == "V");
                var database = explorer.SelectedNode?.Tag as DatabaseInfo;
                foreach (ToolStripItem item in menu.Items) item.Visible = item == createItem || item == editItem ? scriptable : item == propertiesItem || item == healthItem ? database != null : item == detachItem ? database != null && !database.IsSystem : item == backupItem ? database != null && database.Name != "tempdb" && database.State == "ONLINE" : table;
                e.Cancel = session == null || busy || managementDialogOpen || (!scriptable && database == null);
            };
            explorer.ContextMenuStrip = menu;
            explorer.NodeMouseClick += (s, e) => { if (e.Button == MouseButtons.Right) explorer.SelectedNode = e.Node; };
        }
        private async Task ObjectScriptAsync(bool edit)
        {
            var node = explorer.SelectedNode; var item = node?.Tag as TableInfo; var database = FindDatabase(node);
            if (item == null || database == null || session == null || busy || managementDialogOpen) return;
            await RunAsync(async token =>
            {
                string sql = await new ObjectScriptService().BuildAsync(session, database.Name, item, edit, token);
                token.ThrowIfCancellationRequested();
                NewQuery(sql, database.Name);
            });
        }
        private async Task TableActionAsync(string action)
        {
            var node = explorer.SelectedNode; var table = node?.Tag as TableInfo; var database = FindDatabase(node);
            if (table == null || table.Kind != "U" || database == null || session == null || busy) return;
            if (action == "COPY") { try { Clipboard.SetText(QueryTemplateService.FullName(table)); } catch (Exception error) { ShowMessage(error.Message); } return; }
            QueryDocument document = null;
            await RunAsync(async token =>
            {
                var columns = await databaseService.GetColumnsAsync(session, database.Name, table, token);
                token.ThrowIfCancellationRequested();
                if (action == "STRUCTURE")
                {
                    var structure = new DataTable(); structure.Columns.Add("Kolon"); structure.Columns.Add("Veri tipi"); structure.Columns.Add("NULL"); structure.Columns.Add("PK");
                    foreach (var column in columns) structure.Rows.Add(column.Name, column.DataType, column.Nullable ? "Evet" : "Hayır", column.PrimaryKey ? "Evet" : "Hayır");
                    document = NewQuery("", database.Name); if (document == null) return;
                    document.Result = new QueryResult { Finished = DateTime.Now, Status = "Başarılı", Database = database.Name, ReadRows = columns.Count, DisplayedRows = columns.Count };
                    document.Result.Tables.Add(structure); RenderResult(document.Result);
                }
                else document = NewQuery(QueryTemplateService.Build(action, table, columns), database.Name);
            });
            // Only these explicitly selected read-only actions may execute immediately.
            if (document != null && (action == "100" || action == "1000" || action == "COUNT")) await ExecuteActiveAsync();
        }
    }
}
