using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using TpSqlManager.Helpers;

namespace TpSqlManager.Controls
{
    public sealed class SqlEditor : UserControl
    {
        public RichTextBox TextBox { get; }
        private readonly Panel gutter;
        private readonly Timer highlightTimer;
        private bool coloring, restoring;
        private string previous = "";
        private readonly List<string> undo = new List<string>();
        private readonly List<string> redo = new List<string>();
        private static readonly HashSet<string> Keywords = new HashSet<string>(("SELECT FROM WHERE JOIN INNER LEFT RIGHT FULL OUTER ON AS INSERT INTO VALUES UPDATE SET DELETE CREATE ALTER DROP TABLE DATABASE VIEW PROCEDURE EXEC EXECUTE DBCC GO BEGIN END TRAN TRANSACTION COMMIT ROLLBACK DECLARE NULL NOT IS AND OR IN EXISTS CASE WHEN THEN ELSE ORDER BY GROUP HAVING TOP DISTINCT UNION ALL WITH PRINT USE IF RETURN COUNT COUNT_BIG SUM CAST CONVERT TRUNCATE PRIMARY KEY DEFAULT INT NVARCHAR VARCHAR DATETIME DECIMAL BIT IDENTITY NOCOUNT WAITFOR DELAY").Split(' '), StringComparer.OrdinalIgnoreCase);
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", EntryPoint = "SendMessageW")] private static extern IntPtr ScrollMessage(IntPtr handle, int message, IntPtr wParam, ref Point point);
        public SqlEditor()
        {
            BackColor = Color.FromArgb(20, 29, 44);
            TextBox = new RichTextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, Font = new Font("Consolas", 11F), BackColor = BackColor, ForeColor = Color.FromArgb(222, 230, 242), AcceptsTab = true, WordWrap = false, DetectUrls = false, HideSelection = false, MaxLength = 4 * 1024 * 1024, ScrollBars = RichTextBoxScrollBars.Both, ShortcutsEnabled = true };
            gutter = new Panel { Dock = DockStyle.Left, Width = 52, BackColor = Color.FromArgb(25, 36, 53) };
            gutter.Paint += PaintNumbers;
            Controls.Add(TextBox); Controls.Add(gutter);
            highlightTimer = new Timer { Interval = 300 };
            highlightTimer.Tick += (s, e) => { highlightTimer.Stop(); Highlight(); };
            TextBox.TextChanged += (s, e) =>
            {
                if (coloring) return;
                string value = TextBox.Text;
                if (!restoring && value != previous) { undo.Add(previous); TrimHistory(undo); redo.Clear(); }
                previous = value;
                TextBox.ClearUndo(); gutter.Invalidate(); highlightTimer.Stop(); highlightTimer.Start();
                ContentChanged?.Invoke(this, EventArgs.Empty);
            };
            TextBox.VScroll += (s, e) => gutter.Invalidate();
            TextBox.Resize += (s, e) => gutter.Invalidate();
            TextBox.KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.Z) { UndoText(); e.SuppressKeyPress = true; }
                if (e.Control && e.KeyCode == Keys.Y) { RedoText(); e.SuppressKeyPress = true; }
                if (e.Control && e.KeyCode == Keys.A) { TextBox.SelectAll(); e.SuppressKeyPress = true; }
                if (e.Control && e.KeyCode == Keys.V) { TextBox.Paste(DataFormats.GetFormat(DataFormats.UnicodeText)); e.SuppressKeyPress = true; }
            };
            var menu = new ContextMenuStrip();
            menu.Items.Add("Geri al", null, (s, e) => UndoText()); menu.Items.Add("Yinele", null, (s, e) => RedoText());
            menu.Items.Add("Kes", null, (s, e) => TextBox.Cut()); menu.Items.Add("Kopyala", null, (s, e) => TextBox.Copy());
            menu.Items.Add("Yapıştır", null, (s, e) => TextBox.Paste(DataFormats.GetFormat(DataFormats.UnicodeText)));
            menu.Items.Add("Tümünü seç", null, (s, e) => TextBox.SelectAll()); TextBox.ContextMenuStrip = menu;
        }
        public event EventHandler ContentChanged;
        public string Sql { get { return TextBox.Text; } set { TextBox.Text = value; } }
        public string ExecutionSql { get { return SqlText.ExecutionText(Sql, TextBox.SelectionStart, TextBox.SelectionLength); } }
        public int ExecutionLineOffset { get { return TextBox.SelectionLength > 0 ? TextBox.GetLineFromCharIndex(TextBox.SelectionStart) : 0; } }
        private static void TrimHistory(List<string> history)
        {
            long chars = history.Sum(s => (long)s.Length);
            while (history.Count > 100 || (chars > 8 * 1024 * 1024 && history.Count > 1)) { chars -= history[0].Length; history.RemoveAt(0); }
        }
        public void UndoText() { Restore(undo, redo); }
        public void RedoText() { Restore(redo, undo); }
        private void Restore(List<string> source, List<string> target)
        {
            if (source.Count == 0 || TextBox.ReadOnly) return;
            target.Add(Sql); TrimHistory(target); string text = source[source.Count - 1]; source.RemoveAt(source.Count - 1);
            int position = TextBox.SelectionStart; restoring = true;
            try { Sql = text; TextBox.SelectionStart = Math.Min(position, text.Length); }
            finally { restoring = false; }
        }
        public void Highlight()
        {
            if (IsDisposed || Sql.Length > 262144) return;
            int start = TextBox.SelectionStart, length = TextBox.SelectionLength;
            Point scroll = Point.Empty; ScrollMessage(TextBox.Handle, 0x04DD, IntPtr.Zero, ref scroll);
            coloring = true; SendMessage(TextBox.Handle, 0x000B, IntPtr.Zero, IntPtr.Zero);
            try
            {
                TextBox.SelectAll(); TextBox.SelectionColor = Color.FromArgb(222, 230, 242);
                foreach (var token in SqlText.Tokenize(Sql))
                {
                    Color color;
                    if (token.Kind == SqlTokenKind.Comment) color = Color.FromArgb(106, 168, 129);
                    else if (token.Kind == SqlTokenKind.String) color = Color.FromArgb(227, 177, 126);
                    else if (token.Kind == SqlTokenKind.Word && Keywords.Contains(token.Text)) color = Color.FromArgb(100, 180, 255);
                    else continue;
                    TextBox.Select(token.Start, token.Length); TextBox.SelectionColor = color;
                }
                TextBox.Select(start, length); TextBox.ClearUndo();
            }
            finally
            {
                ScrollMessage(TextBox.Handle, 0x04DE, IntPtr.Zero, ref scroll);
                SendMessage(TextBox.Handle, 0x000B, new IntPtr(1), IntPtr.Zero); TextBox.Invalidate(); coloring = false; gutter.Invalidate();
            }
        }
        private void PaintNumbers(object sender, PaintEventArgs e)
        {
            int first = TextBox.GetLineFromCharIndex(TextBox.GetCharIndexFromPosition(new Point(0, 0)));
            using (var brush = new SolidBrush(Color.FromArgb(120, 143, 172)))
            {
                for (int line = first; ; line++)
                {
                    int index = TextBox.GetFirstCharIndexFromLine(line); if (index < 0) break;
                    int y = TextBox.GetPositionFromCharIndex(index).Y; if (y > Height) break;
                    e.Graphics.DrawString((line + 1).ToString(), TextBox.Font, brush, new RectangleF(0, y, gutter.Width - 7, TextBox.Font.Height + 2), new StringFormat { Alignment = StringAlignment.Far });
                }
            }
        }
        protected override void Dispose(bool disposing)
        { if (disposing) { highlightTimer.Dispose(); TextBox.ContextMenuStrip.Dispose(); } base.Dispose(disposing); }
    }
}
