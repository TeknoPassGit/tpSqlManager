using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;

namespace TpSqlManager.Controls
{
    // Native disabled checkbox text ignores ForeColor and is unreadable on dark forms.
    public sealed class DarkCheckBox : CheckBox
    {
        public DarkCheckBox()
        {
            // Keep the background and caption in one opaque, managed paint path.
            FlatStyle = FlatStyle.Flat;
            UseVisualStyleBackColor = false;
            BackColor = Color.FromArgb(17, 24, 39);
            ForeColor = Color.FromArgb(225, 232, 242);
            SetStyle(ControlStyles.UserPaint | ControlStyles.Opaque | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            CheckBoxState state = CheckState == CheckState.Indeterminate
                ? (Enabled ? CheckBoxState.MixedNormal : CheckBoxState.MixedDisabled)
                : Checked ? (Enabled ? CheckBoxState.CheckedNormal : CheckBoxState.CheckedDisabled)
                : (Enabled ? CheckBoxState.UncheckedNormal : CheckBoxState.UncheckedDisabled);
            Size glyph = CheckBoxRenderer.GetGlyphSize(e.Graphics, state);
            CheckBoxRenderer.DrawCheckBox(e.Graphics, new Point(0, (ClientSize.Height - glyph.Height) / 2), state);
            var bounds = new Rectangle(glyph.Width + 5, 0, System.Math.Max(0, ClientSize.Width - glyph.Width - 5), ClientSize.Height);
            Color ink = Enabled ? ForeColor : Color.FromArgb(174, 187, 205);
            var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            if (!ShowKeyboardCues) flags |= TextFormatFlags.HidePrefix;
            TextRenderer.DrawText(e.Graphics, Text, Font, bounds, ink, flags);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, bounds, ink, BackColor);
        }
    }
}
