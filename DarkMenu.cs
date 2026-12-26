using System;
using System.Drawing;
using System.Windows.Forms;

class DarkMenu : ContextMenuStrip
{
    public DarkMenu(Theme theme)
    {
        Renderer = new DarkMenuRenderer(theme);
        ShowImageMargin = true;
        ShowCheckMargin = false;
        BackColor = Color.FromArgb(21, 21, 25);
        ForeColor = Color.FromArgb(232, 233, 238);
        Font = new Font("Segoe UI", 9f);
    }
}

class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    readonly Theme theme;

    public DarkMenuRenderer(Theme theme) : base(new DarkColorTable())
    {
        this.theme = theme;
        RoundedEdges = false;
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        Rectangle r = new Rectangle(3, 1, e.Item.Width - 6, e.Item.Height - 2);
        if (e.Item.Selected)
        {
            Color sel = ControlPaint.Dark(theme.Accent, 0.72f);
            using (SolidBrush b = new SolidBrush(sel))
                e.Graphics.FillRectangle(b, r);
        }
        else
        {
            using (SolidBrush b = new SolidBrush(Color.FromArgb(21, 21, 25)))
                e.Graphics.FillRectangle(b, new Rectangle(Point.Empty, e.Item.Size));
        }
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Selected ? theme.Accent : Color.FromArgb(230, 231, 236);
        base.OnRenderItemText(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        Rectangle r = new Rectangle(e.ImageRectangle.X + 2, e.ImageRectangle.Y + 2, e.ImageRectangle.Width - 4, e.ImageRectangle.Height - 4);
        using (SolidBrush b = new SolidBrush(theme.Accent))
            e.Graphics.FillEllipse(b, r);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        int y = e.Item.Height / 2;
        using (Pen p = new Pen(Color.FromArgb(38, 38, 46)))
            e.Graphics.DrawLine(p, 10, y, e.Item.Width - 10, y);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using (Pen p = new Pen(Color.FromArgb(48, 48, 58)))
            e.Graphics.DrawRectangle(p, 0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
    }
}

class DarkColorTable : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground { get { return Color.FromArgb(21, 21, 25); } }
    public override Color ImageMarginGradientBegin { get { return Color.FromArgb(21, 21, 25); } }
    public override Color ImageMarginGradientMiddle { get { return Color.FromArgb(21, 21, 25); } }
    public override Color ImageMarginGradientEnd { get { return Color.FromArgb(21, 21, 25); } }
    public override Color MenuBorder { get { return Color.FromArgb(48, 48, 58); } }
}
