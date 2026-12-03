using System.Drawing;
using System.Windows.Forms;

namespace TpSqlManager.Forms
{
    partial class MainForm
    {
        private System.ComponentModel.IContainer components;
        private ComboBox serverBox, authenticationBox, databaseBox;
        private TextBox userBox, passwordBox, messages;
        private NumericUpDown timeoutBox;
        private CheckBox encryptBox, trustBox;
        private Button connectButton, testButton, disconnectButton, refreshButton;
        private TreeView explorer;
        private Label versionLabel;
        private PictureBox brandLogo;
        private ToolStripStatusLabel connectionStatus, serverStatus, databaseStatus, durationStatus;
        private SplitContainer mainSplit, workSplit;
        private TabControl editorTabs, results, resultSets;
        private Button newQueryButton, executeButton, cancelQueryButton;
        private Button attachButton, detachButton;
        private Button backupButton, restoreButton;
        private Button healthButton, settingsButton, logsButton, csvButton;
        private NumericUpDown queryTimeoutBox, rowLimitBox;
        private ToolStripStatusLabel rowStatus;

        protected override void Dispose(bool disposing)
        {
            if (disposing) { brandLogo?.Image?.Dispose(); DisposeExtras(); DisposeQuerySessions(); if (lifetime != null) lifetime.Cancel(); if (components != null) components.Dispose(); }
            base.Dispose(disposing);
        }

        private static readonly Color Surface = Color.FromArgb(27, 37, 53);
        private static readonly Color Background = Color.FromArgb(17, 24, 39);
        private static readonly Color TextColor = Color.FromArgb(225, 232, 242);
        private static Button MakeButton(string text, bool active = true)
        {
            var button = new Button { Text = text, AutoSize = true, Height = 32, MinimumSize = new Size(85, 32), FlatStyle = FlatStyle.Flat, BackColor = active ? Color.FromArgb(35, 104, 206) : Surface, ForeColor = TextColor, Enabled = active, Margin = new Padding(4) };
            button.FlatAppearance.BorderSize = 0;
            return button;
        }
        private static void Field(FlowLayoutPanel parent, string title, Control control, int width)
        {
            var panel = new Panel { Width = width, Height = 61, Margin = new Padding(0, 0, 12, 0) };
            var label = new Label { Text = title, Dock = DockStyle.Top, Height = 24, ForeColor = Color.FromArgb(158, 178, 206) };
            control.Dock = DockStyle.Bottom; control.Height = 30;
            control.BackColor = Surface; control.ForeColor = TextColor;
            panel.Controls.Add(control); panel.Controls.Add(label); parent.Controls.Add(panel);
        }
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            Text = TpSqlManager.Helpers.ProductInfo.Title; Icon = TpSqlManager.Helpers.ProductInfo.CreateIcon(); ClientSize = new Size(1260, 740); MinimumSize = new Size(1000, 660);
            StartPosition = FormStartPosition.CenterScreen; Font = new Font("Segoe UI", 10F);
            BackColor = Background; ForeColor = TextColor; AutoScaleMode = AutoScaleMode.Dpi;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(18, 10, 18, 0) };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 47));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
            Controls.Add(layout);
            var heading = new Label { Text = "TEKNOPASS  /  SQL Manager", Font = new Font("Segoe UI Semibold", 19F), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
            heading.Margin = Padding.Empty;
            brandLogo = new PictureBox { Dock = DockStyle.Fill, Image = TpSqlManager.Helpers.ProductInfo.CreateLogo(), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White, Margin = new Padding(8, 4, 0, 4), TabStop = false, AccessibleName = "TeknoPass logosu" };
            header.Controls.Add(heading, 0, 0); header.Controls.Add(brandLogo, 1, 0);
            layout.Controls.Add(header, 0, 0);
            var fields = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
            serverBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, FlatStyle = FlatStyle.Flat };
            authenticationBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
            authenticationBox.Items.AddRange(new object[] { "Windows kimlik doğrulaması", "SQL Server kimlik doğrulaması" });
            authenticationBox.SelectedIndex = 0;
            userBox = new TextBox(); passwordBox = new TextBox { UseSystemPasswordChar = true };
            timeoutBox = new NumericUpDown { Minimum = 1, Maximum = 120, Value = 15 };
            Field(fields, "Sunucu / örnek / IP,port", serverBox, 240);
            Field(fields, "Kimlik doğrulama", authenticationBox, 258);
            Field(fields, "Kullanıcı adı", userBox, 170); Field(fields, "Parola · kaydedilmez", passwordBox, 170);
            Field(fields, "Süre (sn)", timeoutBox, 85); layout.Controls.Add(fields, 0, 1);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
            connectButton = MakeButton("Bağlan"); testButton = MakeButton("Bağlantıyı test et"); disconnectButton = MakeButton("Bağlantıyı kes"); disconnectButton.Enabled = false;
            encryptBox = new TpSqlManager.Controls.DarkCheckBox { Text = "Şifrele", AutoSize = true, Margin = new Padding(16, 10, 4, 0) };
            trustBox = new TpSqlManager.Controls.DarkCheckBox { Text = "Sunucu sertifikasına güven", AutoSize = true, Margin = new Padding(8, 10, 4, 0) };
            actions.Controls.AddRange(new Control[] { connectButton, testButton, disconnectButton, encryptBox, trustBox });
            var aboutButton = MakeButton("Hakkında"); aboutButton.Click += (s, e) => { using (var form = new AboutForm()) form.ShowDialog(this); }; actions.Controls.Add(aboutButton);
            layout.Controls.Add(actions, 0, 2);
            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
            newQueryButton = MakeButton("Yeni Sorgu"); toolbar.Controls.Add(newQueryButton);
            attachButton = MakeButton("Attach", false); detachButton = MakeButton("Detach", false); toolbar.Controls.Add(attachButton); toolbar.Controls.Add(detachButton);
            backupButton = MakeButton("Backup", false); restoreButton = MakeButton("Restore", false); toolbar.Controls.Add(backupButton); toolbar.Controls.Add(restoreButton);
            refreshButton = MakeButton("Yenile", false); toolbar.Controls.Add(refreshButton);
            healthButton = MakeButton("Veritabanı Kontrolü", false); settingsButton = MakeButton("Ayarlar"); logsButton = MakeButton("Loglar");
            toolbar.Controls.AddRange(new Control[] { healthButton, settingsButton, logsButton });
            layout.Controls.Add(toolbar, 0, 3);
            mainSplit = new SplitContainer { Dock = DockStyle.Fill, BackColor = Background, SplitterWidth = 7, Size = new Size(1200, 460), SplitterDistance = 285, Panel1MinSize = 210, Panel2MinSize = 380 };
            explorer = new TreeView { Dock = DockStyle.Fill, BackColor = Surface, ForeColor = TextColor, BorderStyle = BorderStyle.None, HideSelection = false, ItemHeight = 29, ShowLines = false, FullRowSelect = true };
            explorer.Nodes.Add("Sunucuya bağlanın"); mainSplit.Panel1.Controls.Add(explorer);
            workSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 7, Size = new Size(800, 460), SplitterDistance = 230, Panel1MinSize = 100, Panel2MinSize = 100 };
            mainSplit.Panel2.Controls.Add(workSplit);
            var editorLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, BackColor = Surface, Padding = new Padding(12) };
            editorLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26)); editorLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44)); editorLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            versionLabel = new Label { Text = "SQL Server • Bağlantı bekleniyor", Dock = DockStyle.Fill, AutoEllipsis = true };
            databaseBox = new ComboBox { Width = 190, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Surface, ForeColor = TextColor, Enabled = false, Margin = new Padding(0, 4, 4, 0) };
            executeButton = MakeButton("Çalıştır · F5"); cancelQueryButton = MakeButton("İptal");
            queryTimeoutBox = new NumericUpDown { Minimum = 0, Maximum = 86400, Value = 30, Width = 58, BackColor = Surface, ForeColor = TextColor, Margin = new Padding(0, 4, 4, 0) };
            rowLimitBox = new NumericUpDown { Minimum = 1, Maximum = 100000, Value = 10000, Width = 76, BackColor = Surface, ForeColor = TextColor, Margin = new Padding(0, 4, 0, 0) };
            var queryBar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true, Margin = Padding.Empty };
            queryBar.Controls.AddRange(new Control[] { databaseBox, executeButton, cancelQueryButton, new Label { Text = "Süre/sn", AutoSize = true, Margin = new Padding(4, 8, 2, 0) }, queryTimeoutBox, new Label { Text = "Satır sınırı", AutoSize = true, Margin = new Padding(4, 8, 2, 0) }, rowLimitBox });
            new ToolTip(components).SetToolTip(queryTimeoutBox, "0 = sınırsız sorgu süresi. Bağlantı zaman aşımı üst bölümde ayrıdır.");
            editorLayout.Controls.Add(versionLabel, 0, 0); editorLayout.Controls.Add(queryBar, 0, 1);
            editorTabs = new TabControl { Dock = DockStyle.Fill };
            editorLayout.Controls.Add(editorTabs, 0, 2); workSplit.Panel1.Controls.Add(editorLayout);
            results = new TabControl { Dock = DockStyle.Fill };
            var messagesTab = new TabPage("Mesajlar");
            messages = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, BackColor = Surface, ForeColor = TextColor, BorderStyle = BorderStyle.None, Text = "Hazır. Sunucu adresini girin veya bulunan yerel örneklerden birini seçin." };
            messagesTab.Controls.Add(messages); results.TabPages.Add(messagesTab);
            var resultTab = new TabPage("Sonuçlar");
            resultSets = new TabControl { Dock = DockStyle.Fill }; resultTab.Controls.Add(resultSets);
            csvButton = MakeButton("CSV olarak kaydet…"); csvButton.Dock = DockStyle.Top; resultTab.Controls.Add(csvButton);
            results.TabPages.Add(resultTab); workSplit.Panel2.Controls.Add(results); layout.Controls.Add(mainSplit, 0, 4);
            var status = new StatusStrip { Dock = DockStyle.Fill, BackColor = Background, ForeColor = TextColor, SizingGrip = true };
            connectionStatus = new ToolStripStatusLabel("● Bağlı değil"); serverStatus = new ToolStripStatusLabel("Sunucu: —"); databaseStatus = new ToolStripStatusLabel("Veritabanı: —"); durationStatus = new ToolStripStatusLabel("Süre: —");
            rowStatus = new ToolStripStatusLabel("Kayıt: —");
            status.Items.AddRange(new ToolStripItem[] { connectionStatus, serverStatus, databaseStatus, durationStatus, rowStatus }); layout.Controls.Add(status, 0, 5);
        }
    }
}
