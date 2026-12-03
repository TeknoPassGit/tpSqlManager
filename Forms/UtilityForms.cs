using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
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
    public class UtilityForm : Form
    {
        protected readonly TableLayoutPanel Root;
        protected readonly FlowLayoutPanel Actions;
        protected static readonly Color Surface = Color.FromArgb(27, 37, 53), Background = Color.FromArgb(17, 24, 39), Ink = Color.FromArgb(225, 232, 242);
        protected UtilityForm(string title)
        {
            Text = ProductInfo.Name + " • " + title; Icon = ProductInfo.CreateIcon(); Size = new Size(900, 650); MinimumSize = new Size(720, 520); StartPosition = FormStartPosition.CenterParent; AutoScaleMode = AutoScaleMode.Dpi; Font = new Font("Segoe UI", 10); BackColor = Background; ForeColor = Ink;
            Root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(14) }; Root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38)); Root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); Root.RowStyles.Add(new RowStyle(SizeType.Absolute, 45)); Controls.Add(Root);
            Root.Controls.Add(new Label { Text = title, Dock = DockStyle.Fill, Font = new Font("Segoe UI Semibold", 13) }, 0, 0); Actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, AutoScroll = true }; Root.Controls.Add(Actions, 0, 2); var close = Button("Kapat"); close.Click += (s, e) => Close(); Actions.Controls.Add(close); CancelButton = close;
            Shown += (s, e) => Bounds = WindowPlacement.Fit(Bounds, Screen.AllScreens.Select(screen => screen.WorkingArea).ToArray(), MinimumSize);
        }
        protected static Button Button(string text) { return new Button { Text = text, AutoSize = true, MinimumSize = new Size(90, 32), BackColor = Color.FromArgb(35, 104, 206), ForeColor = Ink, FlatStyle = FlatStyle.Flat, Margin = new Padding(4) }; }
        protected static TextBox Area(bool readOnly = false) { return new TextBox { Multiline = true, ReadOnly = readOnly, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, BackColor = Surface, ForeColor = Ink }; }
        protected void Error(Exception error) { MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    public sealed class LogForm : UtilityForm
    {
        private readonly LogService logger; private readonly ListBox files; private readonly TextBox text;
        public LogForm(LogService service) : base("İşlem günlükleri")
        {
            logger = service; var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 }; layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 90)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); Root.Controls.Add(layout, 0, 1);
            files = new ListBox { Dock = DockStyle.Fill, BackColor = Surface, ForeColor = Ink, DisplayMember = "Name" }; text = Area(true); layout.Controls.Add(files, 0, 0); layout.Controls.Add(text, 0, 1);
            var refresh = Button("Yenile"); var folder = Button("Log klasörünü aç"); Actions.Controls.AddRange(new Control[] { refresh, folder }); refresh.Click += async (s, e) => await RefreshAsync(); Shown += async (s, e) => await RefreshAsync();
            files.SelectedIndexChanged += async (s, e) => { var file = files.SelectedItem as FileInfo; if (file != null) { string path = file.FullName; string value = await logger.ReadAsync(path); if (!IsDisposed && (files.SelectedItem as FileInfo)?.FullName == path) text.Text = value; } };
            folder.Click += (s, e) => { try { Directory.CreateDirectory(logger.DirectoryPath); Process.Start(new ProcessStartInfo(logger.DirectoryPath) { UseShellExecute = true }); } catch (Exception error) { Error(error); } };
        }
        private async Task RefreshAsync() { await logger.FlushAsync(); if (IsDisposed) return; files.Items.Clear(); files.Items.AddRange(logger.Files().Select(p => (object)new FileInfo(p)).ToArray()); if (files.Items.Count > 0) files.SelectedIndex = 0; else text.Text = logger.WriteFailed ? "Log klasörüne yazılamadı. Uygulama çalışmaya devam eder." : "Henüz günlük yok."; }
    }
    public sealed class CsvForm : UtilityForm
    {
        private readonly IList<DataTable> tables; private readonly ComboBox sets, separator; private readonly CheckBox headers, safe; private readonly TextBox nullText; private readonly Label status; private readonly Button export;
        private bool running; private CancellationTokenSource cancellation;
        public CsvForm(IList<DataTable> results, string defaultSeparator, int selected = 0) : base("CSV olarak kaydet")
        {
            tables = results; var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 8 }; foreach (int height in new[] { 58, 38, 38, 38, 38, 38 }) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46)); Root.Controls.Add(layout, 0, 1);
            layout.Controls.Add(new Label { Text = "Yalnızca uygulamada görüntülenen satırlar aktarılır. Sorgu tekrar çalıştırılmaz.\r\nKodlama: UTF-8 BOM. Tarihler ISO biçiminde, sayılar tr-TR biçimindedir.", Dock = DockStyle.Fill }, 0, 0);
            sets = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Surface, ForeColor = Ink }; for (int i = 0; i < tables.Count; i++) sets.Items.Add("Sonuç " + (i + 1) + " • " + tables[i].Rows.Count + " satır • " + tables[i].Columns.Count + " kolon"); if (sets.Items.Count > 0) sets.SelectedIndex = Math.Max(0, Math.Min(selected, sets.Items.Count - 1)); layout.Controls.Add(sets, 0, 1);
            separator = new ComboBox { Dock = DockStyle.Left, Width = 240, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Surface, ForeColor = Ink }; separator.Items.AddRange(new object[] { "Noktalı virgül ( ; )", "Virgül ( , )" }); separator.SelectedIndex = defaultSeparator == "," ? 1 : 0; layout.Controls.Add(separator, 0, 2);
            headers = new TpSqlManager.Controls.DarkCheckBox { Text = "Kolon başlıklarını dahil et", Checked = true, AutoSize = true }; safe = new TpSqlManager.Controls.DarkCheckBox { Text = "Excel için güvenli dışa aktarma", Checked = true, AutoSize = true }; layout.Controls.Add(headers, 0, 3); layout.Controls.Add(safe, 0, 4);
            var nullRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false }; nullRow.Controls.Add(new Label { Text = "NULL gösterimi:", Width = 135 }); nullText = new TextBox { Text = "\\N", Width = 240, BackColor = Surface, ForeColor = Ink }; nullRow.Controls.Add(nullText); layout.Controls.Add(nullRow, 0, 5);
            layout.Controls.Add(new Label { Text = "Güvenli seçenek, formül gibi yorumlanabilecek metinlere tek tırnak ekler ve AKTARILAN VERİYİ DEĞİŞTİRİR. Sayısal değerler değiştirilmez. NULL gösterimi boş seçilirse NULL ile boş metin ayırt edilemez.\r\nİptal veya yazma hatasında kısmi dosya kalabilir; dosya otomatik silinmez.", Dock = DockStyle.Fill }, 0, 6);
            status = new Label { Dock = DockStyle.Fill, Text = "Hazır" }; layout.Controls.Add(status, 0, 7); export = Button("CSV kaydet…"); Actions.Controls.Add(export); export.Click += async (s, e) => await ExportAsync(); FormClosing += (s, e) => { if (running) { cancellation.Cancel(); status.Text = "İptal ediliyor…"; e.Cancel = true; } };
        }
        private async Task ExportAsync()
        {
            if (running || sets.SelectedIndex < 0) return; var table = tables[sets.SelectedIndex];
            using (var dialog = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", DefaultExt = "csv", AddExtension = true, OverwritePrompt = false, FileName = "sonuc-" + (sets.SelectedIndex + 1) + ".csv" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                bool existed = File.Exists(dialog.FileName);
                if (existed && MessageBox.Show(this, "Mevcut dosyanın üzerine yazılsın mı?\r\n" + dialog.FileName, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                var options = new CsvOptions { Headers = headers.Checked, ExcelSafe = safe.Checked, Separator = separator.SelectedIndex == 0 ? ';' : ',', NullText = nullText.Text };
                running = true; export.Enabled = false; Root.GetControlFromPosition(0, 1).Enabled = false; cancellation = new CancellationTokenSource(); status.Text = "Aktarılıyor…";
                try { await CsvExportService.ExportAsync(table, dialog.FileName, options, existed, cancellation.Token); status.Text = table.Rows.Count + " satır kaydedildi."; }
                catch (OperationCanceledException) { status.Text = "İptal edildi; kısmi dosya kalabilir."; }
                catch (Exception error) { status.Text = "Aktarım tamamlanamadı; kısmi dosya kalabilir."; Error(error); }
                finally { running = false; export.Enabled = true; Root.GetControlFromPosition(0, 1).Enabled = true; cancellation.Dispose(); cancellation = null; }
            }
        }
    }
    public sealed class SettingsForm : UtilityForm
    {
        private readonly SettingsService service; private readonly PropertyGrid grid; private readonly TextBox servers; public AppSettings Saved { get; private set; }
        private sealed class Editable
        {
            [System.ComponentModel.DisplayName("Bağlantı zaman aşımı (1–120 sn)")] public int ConnectionTimeout { get; set; }
            [System.ComponentModel.DisplayName("Sorgu zaman aşımı (0=sınırsız)")] public int QueryTimeout { get; set; }
            [System.ComponentModel.DisplayName("Görüntülenecek kayıt (1–100000)")] public int RowLimit { get; set; }
            [System.ComponentModel.DisplayName("Editör yazı boyutu (8–24)")] public int EditorFontSize { get; set; }
            [System.ComponentModel.DisplayName("CSV ayırıcı (; veya ,)")] public string CsvSeparator { get; set; }
            [System.ComponentModel.DisplayName("Backup klasörü (SUNUCUDA)")] public string BackupFolder { get; set; }
            [System.ComponentModel.DisplayName("Attach kopya klasörü (SUNUCUDA)")] public string AttachFolder { get; set; }
            [System.ComponentModel.DisplayName("Log saklama (1–3650 gün)")] public int LogRetentionDays { get; set; }
            [System.ComponentModel.DisplayName("Pencere X")] public int WindowX { get; set; }
            [System.ComponentModel.DisplayName("Pencere Y")] public int WindowY { get; set; }
            [System.ComponentModel.DisplayName("Pencere genişliği")] public int WindowWidth { get; set; }
            [System.ComponentModel.DisplayName("Pencere yüksekliği")] public int WindowHeight { get; set; }
            [System.ComponentModel.DisplayName("Gezgin paneli genişliği")] public int ExplorerWidth { get; set; }
            [System.ComponentModel.DisplayName("Editör paneli yüksekliği")] public int EditorHeight { get; set; }
            public Editable(AppSettings value) { foreach (var property in GetType().GetProperties()) property.SetValue(this, typeof(AppSettings).GetProperty(property.Name).GetValue(value)); }
            public AppSettings Value() { var value = new AppSettings { HasPlacement = true }; foreach (var property in GetType().GetProperties()) typeof(AppSettings).GetProperty(property.Name).SetValue(value, property.GetValue(this)); return value; }
        }
        public SettingsForm(SettingsService settings, AppSettings current) : base("Ayarlar")
        {
            service = settings; var tabs = new TabControl { Dock = DockStyle.Fill }; Root.Controls.Add(tabs, 0, 1); var general = new TabPage("Genel / pencere / paneller"); var recent = new TabPage("Son sunucular (her satıra bir adres)"); tabs.TabPages.AddRange(new[] { general, recent });
            grid = new PropertyGrid { Dock = DockStyle.Fill, SelectedObject = new Editable(current), HelpVisible = false, ToolbarVisible = false, ViewBackColor = Surface, ViewForeColor = Ink, CategoryForeColor = Ink, BackColor = Background, SelectedItemWithFocusBackColor = Color.FromArgb(38, 90, 155), SelectedItemWithFocusForeColor = Color.White, PropertySort = PropertySort.Alphabetical }; general.Controls.Add(grid); servers = Area(); servers.Lines = service.Load().ToArray(); recent.Controls.Add(servers);
            var save = Button("Kaydet"); var reset = Button("Varsayılanlara dön"); Actions.Controls.AddRange(new Control[] { save, reset });
            reset.Click += (s, e) => { grid.SelectedObject = new Editable(new AppSettings()); servers.Clear(); };
            save.Click += (s, e) => { try { grid.Focus(); var value = ((Editable)grid.SelectedObject).Value(); value.Normalize(); service.SaveOptions(value, servers.Lines.ToList()); Saved = value; DialogResult = DialogResult.OK; Close(); } catch (Exception error) { Error(error); } };
        }
    }
}
