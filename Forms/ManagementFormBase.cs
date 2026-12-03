using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using TpSqlManager.Models;
using TpSqlManager.Services;
using System.Linq;
using TpSqlManager.Helpers;

namespace TpSqlManager.Forms
{
    public class ManagementFormBase : Form
    {
        protected readonly TableLayoutPanel LayoutRoot;
        protected readonly TabControl ContentTabs;
        protected readonly TextBox Details;
        protected readonly ProgressBar Progress;
        protected readonly Button ActionButton, CancelButtonControl, VerifyButton;
        protected readonly Label ProgressText;
        protected bool Running;
        protected CancellationTokenSource Cancellation;
        protected ManagementResult LastResult;
        private readonly System.Windows.Forms.Timer elapsedTimer;
        private readonly System.Diagnostics.Stopwatch elapsed = new System.Diagnostics.Stopwatch();
        private string progressMessage = "Hazır";
        private readonly Button logsButton;
        private LogService logger;
        public LogService Logger { get { return logger; } set { logger = value; logsButton.Enabled = value != null; } }
        public Func<string, MessageBoxButtons, DialogResult> Confirmation { get; set; }
        protected static readonly Color Surface = Color.FromArgb(27, 37, 53), Background = Color.FromArgb(17, 24, 39), Ink = Color.FromArgb(225, 232, 242);
        protected ManagementFormBase(string title, string server, string version)
        {
            logServer = server;
            Text = ProductInfo.Name + " • " + title; Icon = ProductInfo.CreateIcon(); ClientSize = new Size(1060, 680); MinimumSize = new Size(920, 620);
            StartPosition = FormStartPosition.CenterParent; BackColor = Background; ForeColor = Ink; Font = new Font("Segoe UI", 10F); AutoScaleMode = AutoScaleMode.Dpi;
            Confirmation = (message, buttons) => MessageBox.Show(this, message, Text, buttons, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            LayoutRoot = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), RowCount = 5, ColumnCount = 1 };
            LayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 58)); LayoutRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            LayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 112)); LayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 35)); LayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
            Controls.Add(LayoutRoot);
            LayoutRoot.Controls.Add(new Label { Dock = DockStyle.Fill, Text = title.ToUpperInvariant() + "  /  " + server + "\r\nSQL Server " + version, AutoEllipsis = true, Font = new Font("Segoe UI Semibold", 11F) }, 0, 0);
            ContentTabs = new TabControl { Dock = DockStyle.Fill }; LayoutRoot.Controls.Add(ContentTabs, 0, 1);
            Details = TextArea(); Details.Text = "Dosya yolları SQL Server hizmetinin çalıştığı bilgisayara aittir. Yetkiler otomatik değiştirilmez."; LayoutRoot.Controls.Add(Details, 0, 2);
            var progressPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 }; progressPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); progressPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 240));
            ProgressText = new Label { Dock = DockStyle.Fill, Text = "Hazır", AutoEllipsis = true }; Progress = new ProgressBar { Dock = DockStyle.Fill, Visible = false, MarqueeAnimationSpeed = 25 };
            progressPanel.Controls.Add(ProgressText, 0, 0); progressPanel.Controls.Add(Progress, 1, 0); LayoutRoot.Controls.Add(progressPanel, 0, 3);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Margin = Padding.Empty };
            CancelButtonControl = ButtonFor("İptal / Kapat"); ActionButton = ButtonFor(title); VerifyButton = ButtonFor("Durumu yeniden sorgula"); VerifyButton.Visible = false;
            CancelButton = CancelButtonControl;
            logsButton = ButtonFor("Loglar"); logsButton.Enabled = false;
            logsButton.Click += (s, e) => { if (Logger != null) new LogForm(Logger).Show(this); };
            actions.Controls.AddRange(new Control[] { CancelButtonControl, ActionButton, VerifyButton, logsButton }); LayoutRoot.Controls.Add(actions, 0, 4);
            actions.WrapContents = false; actions.AutoScroll = true;
            Shown += (s, e) => Bounds = WindowPlacement.Fit(Bounds, Screen.AllScreens.Select(screen => screen.WorkingArea).ToArray(), MinimumSize);
            CancelButtonControl.Click += (s, e) => { if (Running) { Cancellation?.Cancel(); progressMessage = "İptal talebi gönderildi; sunucu sonucu doğrulanacak…"; ProgressText.Text = progressMessage; } else Close(); };
            elapsedTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            elapsedTimer.Tick += (s, e) => { if (Running) ProgressText.Text = progressMessage + " • " + elapsed.Elapsed.TotalSeconds.ToString("0") + " sn"; };
            FormClosing += (s, e) =>
            {
                if (!Running) return;
                e.Cancel = true;
                if (Confirmation("Yönetim işlemi sürüyor. İptal isteği gönderilsin mi? Sunucu işlemi tamamlamış olabilir. Sonuç doğrulanana kadar bu pencere açık kalacak.", MessageBoxButtons.YesNo) == DialogResult.Yes) Cancellation?.Cancel();
            };
        }
        protected static Button ButtonFor(string text)
        { var button = new Button { Text = text, AutoSize = true, MinimumSize = new Size(90, 32), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(35, 104, 206), ForeColor = Ink, Margin = new Padding(4) }; button.FlatAppearance.BorderSize = 0; return button; }
        protected static TextBox TextArea(bool readOnly = true) { return new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = readOnly, ScrollBars = ScrollBars.Both, WordWrap = false, BackColor = Surface, ForeColor = Ink, BorderStyle = BorderStyle.FixedSingle }; }
        protected static DataGridView Grid()
        {
            return new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Surface, EnableHeadersVisualStyles = false, BorderStyle = BorderStyle.None, RowHeadersVisible = false, DefaultCellStyle = new DataGridViewCellStyle { BackColor = Surface, ForeColor = Ink, SelectionBackColor = Color.FromArgb(38, 90, 155), SelectionForeColor = Color.White }, ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(38, 60, 86), ForeColor = Ink }, ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = true };
        }
        protected IProgress<ManagementProgress> ProgressReporter()
        {
            return new Progress<ManagementProgress>(value =>
            {
                if (IsDisposed || !Running) return;
                progressMessage = value.Message; ProgressText.Text = value.Message;
                if (value.PercentComplete.HasValue)
                { Progress.Style = ProgressBarStyle.Blocks; Progress.Value = (int)Math.Max(0, Math.Min(100, value.PercentComplete.Value)); }
                else if (value.Copying && value.TotalBytes > 0)
                {
                    Progress.Style = ProgressBarStyle.Blocks; Progress.Value = (int)Math.Min(100, value.CopiedBytes * 100.0 / value.TotalBytes);
                    ProgressText.Text += "  " + (value.CopiedBytes / 1048576.0).ToString("0.0") + "/" + (value.TotalBytes / 1048576.0).ToString("0.0") + " MiB";
                }
                else Progress.Style = ProgressBarStyle.Marquee;
            });
        }
        protected void SetRunning(bool value)
        {
            Running = value; ActionButton.Enabled = !value; ContentTabs.Enabled = !value; VerifyButton.Enabled = !value;
            if (value) { elapsed.Restart(); elapsedTimer.Start(); progressMessage = "İşlem sürüyor…"; ProgressText.Text = progressMessage; } else { elapsedTimer.Stop(); elapsed.Stop(); }
            Progress.Visible = value; if (value) Progress.Style = ProgressBarStyle.Marquee;
            if (!value && LastResult == null) ProgressText.Text = "Hazır";
            CancelButtonControl.Text = value ? "İptal iste" : "Kapat";
        }
        protected void ShowResult(ManagementResult result)
        {
            LogOperation operation = Text.Contains("Yedek Al") ? LogOperation.Backup : Text.Contains("Restore") ? LogOperation.Restore : Text.Contains("Detach") ? LogOperation.Detach : LogOperation.Attach;
            Logger?.Write(operation, logServer, result.Database, result.Duration, LogService.Outcome(result.Status), result.ErrorNumber);
            LastResult = result;
            string status = result.Status == ManagementStatus.Succeeded ? "BAŞARILI" : result.Status == ManagementStatus.Failed ? "BAŞARISIZ" : result.Status == ManagementStatus.Cancelled ? "İPTAL EDİLDİ" : "BELİRSİZ — OTOMATİK TEKRAR YOK";
            Details.Text = status + " • " + result.Database + " • " + result.Duration.TotalSeconds.ToString("0.00") + " sn\r\n" + result.Detail + "\r\nDosyalar:\r\n" + String.Join("\r\n", result.EffectiveFiles.ConvertAll(f => f.Path));
            ProgressText.Text = status; VerifyButton.Visible = result.Status == ManagementStatus.Unknown;
        }
        private string logServer;
        protected void ShowFailure(Exception error)
        {
            Details.Text = AttachDetachService.DescribeError(error);
            Logger?.Write(LogOperation.AppError, logServer, null, elapsed.Elapsed, LogOutcome.Failure, (error as System.Data.SqlClient.SqlException)?.Number);
        }
        protected override void Dispose(bool disposing) { if (disposing) elapsedTimer?.Dispose(); base.Dispose(disposing); }
    }
}
