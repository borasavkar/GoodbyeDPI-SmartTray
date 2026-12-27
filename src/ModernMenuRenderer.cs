using System.Drawing.Drawing2D;

namespace GoodbyeDPI.SmartTray;

/// <summary>
/// Modern koyu tema (Windows 11 uyumlu) sistem tepsisi sağ tık menü çizicisi.
/// </summary>
public sealed class ModernMenuRenderer : ToolStripProfessionalRenderer
{
    public ModernMenuRenderer() : base(new DarkColorTable())
    {
        RoundedEdges = true;
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        if (e.Item is not null)
        {
            if (!e.Item.Enabled)
            {
                e.TextColor = Color.FromArgb(145, 155, 170);
            }
            else if (e.Item.Tag is string tag && tag == "header")
            {
                e.TextColor = e.Item.ForeColor;
            }
            else
            {
                e.TextColor = Color.FromArgb(240, 244, 248);
            }
        }
        base.OnRenderItemText(e);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected || !e.Item.Enabled)
            return;

        var rect = new Rectangle(4, 2, e.Item.Width - 8, e.Item.Height - 4);
        using var brush = new SolidBrush(Color.FromArgb(48, 56, 70));
        using var pen = new Pen(Color.FromArgb(68, 80, 98));
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.FillRectangle(brush, rect);
        e.Graphics.DrawRectangle(pen, rect);
    }

    private sealed class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Color.FromArgb(28, 32, 40);
        public override Color ImageMarginGradientBegin => Color.FromArgb(28, 32, 40);
        public override Color ImageMarginGradientMiddle => Color.FromArgb(28, 32, 40);
        public override Color ImageMarginGradientEnd => Color.FromArgb(28, 32, 40);
        public override Color MenuBorder => Color.FromArgb(60, 68, 82);
        public override Color MenuItemBorder => Color.FromArgb(68, 80, 98);
        public override Color MenuItemSelected => Color.FromArgb(48, 56, 70);
        public override Color MenuItemSelectedGradientBegin => Color.FromArgb(48, 56, 70);
        public override Color MenuItemSelectedGradientEnd => Color.FromArgb(48, 56, 70);
        public override Color SeparatorDark => Color.FromArgb(55, 62, 74);
        public override Color SeparatorLight => Color.FromArgb(55, 62, 74);
        public override Color CheckBackground => Color.FromArgb(46, 117, 211);
        public override Color CheckSelectedBackground => Color.FromArgb(58, 134, 235);
        public override Color CheckPressedBackground => Color.FromArgb(46, 117, 211);
    }
}
