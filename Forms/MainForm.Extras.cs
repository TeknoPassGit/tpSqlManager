using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using TpSqlManager.Helpers;
using TpSqlManager.Models;
using TpSqlManager.Services;
namespace TpSqlManager.Forms
{
    public partial class MainForm
    {
        private AppSettings appSettings; private readonly LogService logService; private bool extrasDisposed;
        private void InitializeExtras()
        {
            ApplySettings(false); logService.Write(LogOperation.Startup, null, null, TimeSpan.Zero, LogOutcome.Success);
            healthButton.Click += (s, e) => OpenHealth(); logsButton.Click += (s, e) => new LogForm(logService).Show(this);
            settingsButton.Click += (s, e) => { CapturePlacement(); using (var form = new SettingsForm(settingsService, appSettings)) if (form.ShowDialog(this) == DialogResult.OK) { appSettings = form.Saved; ApplySettings(true); serverBox.Items.Clear(); serverBox.Items.AddRange(settingsService.Load().Cast<object>().ToArray()); } };
            csvButton.Click += (s, e) => { var doc = ActiveDocument; if (doc?.Running == false && doc.Result?.Tables.Count > 0) using (var form = new CsvForm(doc.Result.Tables, appSettings.CsvSeparator, resultSets.SelectedIndex)) form.ShowDialog(this); };
            Shown += (s, e) => ApplySettings(true);
        }
        private void ApplySettings(bool placement)
        {
            appSettings.Normalize(); timeoutBox.Value = appSettings.ConnectionTimeout; queryTimeoutBox.Value = appSettings.QueryTimeout; rowLimitBox.Value = appSettings.RowLimit; logService.RetentionDays = appSettings.LogRetentionDays;
            foreach (var document in Documents) document.Editor.TextBox.Font = new Font("Consolas", appSettings.EditorFontSize);
            if (!placement) return;
            if (appSettings.HasPlacement) { WindowState = FormWindowState.Normal; StartPosition = FormStartPosition.Manual; Bounds = WindowPlacement.Fit(new Rectangle(appSettings.WindowX, appSettings.WindowY, appSettings.WindowWidth, appSettings.WindowHeight), Screen.AllScreens.Select(s => s.WorkingArea).ToArray(), MinimumSize); }
            else Bounds = WindowPlacement.Fit(Bounds, Screen.AllScreens.Select(s => s.WorkingArea).ToArray(), MinimumSize);
            mainSplit.SplitterDistance = WindowPlacement.Splitter(appSettings.ExplorerWidth, mainSplit.Width, mainSplit.Panel1MinSize, mainSplit.Panel2MinSize, mainSplit.SplitterWidth);
            workSplit.SplitterDistance = WindowPlacement.Splitter(appSettings.EditorHeight, workSplit.Height, workSplit.Panel1MinSize, workSplit.Panel2MinSize, workSplit.SplitterWidth);
        }
        private void CapturePlacement()
        {
            Rectangle bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            appSettings.HasPlacement = true; appSettings.WindowX = bounds.X; appSettings.WindowY = bounds.Y; appSettings.WindowWidth = bounds.Width; appSettings.WindowHeight = bounds.Height;
            appSettings.ExplorerWidth = mainSplit.SplitterDistance; appSettings.EditorHeight = workSplit.SplitterDistance;
        }
        private void SavePlacement() { try { CapturePlacement(); settingsService.SaveOptions(appSettings); } catch (Exception) { ReportAppError(null); } }
        internal void ReportAppError(Exception error) { logService?.Write(LogOperation.AppError, session?.Server, ActiveDocument?.Database, TimeSpan.Zero, LogOutcome.Failure, (error as System.Data.SqlClient.SqlException)?.Number); }
        private void DisposeExtras() { if (extrasDisposed) return; extrasDisposed = true; logService?.Write(LogOperation.Shutdown, session?.Server, null, TimeSpan.Zero, LogOutcome.Success); logService?.Dispose(); }
        private void OpenProperties()
        {
            var database = FindDatabase(explorer.SelectedNode); if (session == null || database == null || busy || managementDialogOpen) return;
            using (var form = new PropertiesForm(session, database.Name) { Logger = logService }) form.ShowDialog(this);
        }
        private void OpenHealth()
        {
            if (session == null || busy || managementDialogOpen || ManagementOperationGate.IsBusy) return;
            managementDialogOpen = true; UpdateManagementControls();
            try { using (var form = new HealthForm(session, ManagementDatabases(), FindDatabase(explorer.SelectedNode)?.Name ?? databaseBox.SelectedItem?.ToString()) { Logger = logService }) form.ShowDialog(this); }
            finally { managementDialogOpen = false; UpdateControls(); }
        }
    }
}
