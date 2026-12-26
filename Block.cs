using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class SmoothListView : ListView
{
    public SmoothListView()
    {
        DoubleBuffered = true;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x020A && IsHandleCreated)
        {
            int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
            int dy = -(delta * 48) / 120;
            Native.SendMessage(Handle, 0x1014, IntPtr.Zero, new IntPtr(dy));
            m.Result = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
    }
}

class Block : Form
{
    static readonly string[] TabNames = { "Все", "Папки", "Документы", "Архивы", "Скрипты", "Разное" };
    static readonly string[] ShortTabs = { "Все", "Папки", "Док.", "Арх.", "Код", "Другое" };
    static readonly string[] Documents = { ".pdf", ".doc", ".docx", ".txt", ".md", ".xlsx", ".pptx", ".rtf", ".csv" };
    static readonly string[] Archives = { ".zip", ".rar", ".7z", ".zlib", ".tar", ".gz", ".iso" };
    static readonly string[] Scripts = { ".bat", ".cmd", ".py", ".cs", ".ps1", ".sh", ".json", ".xml", ".js", ".html" };
    static readonly Dictionary<string, Bitmap> IconCache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

    static readonly Font TabFont = new Font("Segoe UI", 8.5f);
    static readonly Font InfoFont = new Font("Segoe UI", 8.5f);
    static readonly Font TitleFont = new Font("Segoe UI Semibold", 10.5f);
    static readonly Font NavFont = new Font("Segoe UI", 11f);
    static readonly Pen HeaderLinePen = new Pen(Color.FromArgb(62, 66, 80));

    public readonly int Id;
    public readonly string Root;
    public string Title { get; private set; }
    public string Current { get; private set; }
    public FileSystemWatcher Watcher;
    public readonly List<string> Paths = new List<string>();
    public readonly ListView List = new SmoothListView();
    public readonly List<Block> Merged = new List<Block>();
    public int ActiveMerged;
    public Block Host;
    public bool Tabs { get; private set; }
    public bool HideLabels { get; private set; }
    public bool AutoRollup { get; private set; }
    public bool ListMode { get; private set; }
    public bool Locked;
    readonly Theme theme;
    int filter;
    int hoverTab = -1;
    string shown;
    readonly float k;
    bool highlight;
    public event EventHandler HeaderMenu;
    public event EventHandler Back;
    public event EventHandler OpenFolder;
    public event EventHandler<int> SplitMerged;

    public bool IsPortal { get { return Root != null; } }
    public bool HasGroup { get { return Merged.Count > 0; } }
    public Block ActiveBlock { get { return HasGroup && ActiveMerged > 0 && ActiveMerged <= Merged.Count ? Merged[ActiveMerged - 1] : this; } }
    bool CanGoUp { get { return IsPortal && !Same(Current, Root); } }

    public bool Highlight
    {
        set { if (highlight != value) { highlight = value; Invalidate(); } }
    }

    public Block(int id, string title, string root, Theme theme)
    {
        Id = id;
        Title = title;
        Root = root;
        Current = root;
        this.theme = theme;
        using (Graphics g = CreateGraphics()) k = g.DpiX / 96f;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Padding = new Padding(S(7), S(32), S(7), S(7));
        MinimumSize = new Size(S(180), S(32));
        DoubleBuffered = true;
        ResizeRedraw = true;

        List.Dock = DockStyle.Fill;
        List.View = View.LargeIcon;
        List.BorderStyle = BorderStyle.None;
        List.ForeColor = Color.FromArgb(232, 233, 238);
        List.Font = new Font("Segoe UI", 8.5f);
        List.MultiSelect = true;
        List.ShowItemToolTips = true;
        List.LargeImageList = new ImageList();
        List.LargeImageList.ColorDepth = ColorDepth.Depth32Bit;
        List.LargeImageList.ImageSize = new Size(S(32), S(32));
        List.SmallImageList = new ImageList();
        List.SmallImageList.ColorDepth = ColorDepth.Depth32Bit;
        List.SmallImageList.ImageSize = new Size(S(18), S(18));
        Controls.Add(List);
        List.HandleCreated += delegate
        {
            Native.SetWindowTheme(List.Handle, "DarkMode_Explorer", null);
            Native.SendMessage(List.Handle, 0x1036, new IntPtr(0x10000), new IntPtr(0x10000));
            ApplySpacing();
        };
        ApplyTheme();
    }

    public void ApplyTheme()
    {
        BackColor = theme.Bg;
        List.BackColor = theme.Bg;
        Opacity = theme.Opacity;
        Invalidate();
    }

    void ApplySpacing()
    {
        if (!List.IsHandleCreated) return;
        if (ListMode)
        {
            List.View = View.List;
            return;
        }
        List.View = View.LargeIcon;
        int w = S(HideLabels ? 56 : 74);
        int h = S(HideLabels ? 52 : 62);
        Native.SendMessage(List.Handle, 0x1035, IntPtr.Zero, new IntPtr((h << 16) | w));
    }

    public void SetListMode(bool value)
    {
        if (ListMode == value) return;
        ListMode = value;
        shown = null;
        ApplySpacing();
        Render();
    }

    public void SetHideLabels(bool value)
    {
        if (HideLabels == value) return;
        HideLabels = value;
        shown = null;
        ApplySpacing();
        Render();
    }

    public void SetAutoRollup(bool value)
    {
        if (AutoRollup == value) return;
        AutoRollup = value;
        if (!value) SetCollapsed(false);
        else if (IsHandleCreated) SetCollapsed(true);
        Invalidate();
    }

    public void SyncPadding()
    {
        bool showBar = HasGroup || Tabs;
        Padding = new Padding(S(7), S(showBar ? 72 : 32), S(7), S(7));
        Invalidate();
    }

    public static bool Same(string a, string b)
    {
        if (a == null || b == null) return a == b;
        return string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
    }

    public static string NameOf(string path)
    {
        string name = Path.GetFileName(path.TrimEnd('\\'));
        return name.Length == 0 ? path : name;
    }

    public void Navigate(string path)
    {
        Current = path;
        Title = NameOf(path);
        shown = null;
        Invalidate();
    }

    public void SetTabs(bool value)
    {
        Tabs = value;
        if (!value && filter != 0) { filter = 0; shown = null; }
        SyncPadding();
    }

    static int Kind(string path)
    {
        if (path.StartsWith("shell:") || Directory.Exists(path)) return 1;
        string ext = Path.GetExtension(path).ToLower();
        if (Array.IndexOf(Documents, ext) >= 0) return 2;
        if (Array.IndexOf(Archives, ext) >= 0) return 3;
        if (Array.IndexOf(Scripts, ext) >= 0) return 4;
        return 5;
    }

    public void Render()
    {
        if (Host != null) { Host.Render(); return; }
        Block src = ActiveBlock;
        List<string> visible = new List<string>();
        foreach (string p in src.Paths)
            if (HasGroup || filter == 0 || Kind(p) == filter) visible.Add(p);
        string signature = src.Id + "|" + (ListMode ? "L|" : "G|") + (HideLabels ? "H|" : "S|") + string.Join("|", visible.ToArray());
        if (signature == shown) return;

        bool keepScroll = shown != null && List.IsHandleCreated;
        shown = signature;
        Point before = Point.Empty, after = Point.Empty;
        if (keepScroll) Native.SendMessage(List.Handle, 0x1029, IntPtr.Zero, ref before);

        List.BeginUpdate();
        try
        {
            List.Items.Clear();
            List.LargeImageList.Images.Clear();
            List.SmallImageList.Images.Clear();
            foreach (string p in visible)
            {
                Bitmap image;
                if (!IconCache.TryGetValue(p, out image)) IconCache[p] = image = Native.IconFor(p);
                List.LargeImageList.Images.Add(image);
                List.SmallImageList.Images.Add(image);
                string ext = Path.GetExtension(p).ToLower();
                string full = p.StartsWith("shell:") ? "Корзина"
                    : ext == ".lnk" || ext == ".url" ? Path.GetFileNameWithoutExtension(p) : Path.GetFileName(p);
                string label = ListMode ? full : (HideLabels ? "" : (full.Length > 12 ? full.Substring(0, 11) + "…" : full));
                ListViewItem item = new ListViewItem(label, List.LargeImageList.Images.Count - 1);
                item.Tag = p;
                item.ToolTipText = full;
                List.Items.Add(item);
            }
        }
        finally { List.EndUpdate(); }

        if (keepScroll && List.Items.Count > 0)
        {
            Native.SendMessage(List.Handle, 0x1029, IntPtr.Zero, ref after);
            Native.SendMessage(List.Handle, 0x1014, IntPtr.Zero, new IntPtr(before.Y - after.Y));
        }
        Invalidate();
    }

    public void ForceRender() { shown = null; Render(); }

    public static void PruneIcons()
    {
        List<string> dead = new List<string>();
        foreach (string p in IconCache.Keys)
            if (!p.StartsWith("shell:") && !File.Exists(p) && !Directory.Exists(p)) dead.Add(p);
        foreach (string p in dead)
        {
            Bitmap bmp;
            if (IconCache.TryGetValue(p, out bmp) && bmp != null) bmp.Dispose();
            IconCache.Remove(p);
        }
    }

    public int S(int v) { return (int)(v * k); }
    public int FullHeight;
    public bool Collapsed;
    public event EventHandler Changed;
    protected override bool ShowWithoutActivation { get { return true; } }

    public void SetCollapsed(bool value, bool keepHeight = false)
    {
        if (value == Collapsed) return;
        if (value && Height > S(60)) FullHeight = Height;
        Collapsed = value;
        List.Visible = !value;
        if (!keepHeight) Height = value ? S(32) : Math.Max(S(120), FullHeight);
        Invalidate();
    }

    protected override CreateParams CreateParams
    {
        get { CreateParams p = base.CreateParams; p.ExStyle |= 0x80; return p; }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        int round = 2;
        Native.DwmSetWindowAttribute(Handle, 33, ref round, 4);
        Native.SetOwner(Handle, Native.FindWindow("Progman", null));
        Native.SetWindowPos(Handle, new IntPtr(1), 0, 0, 0, 0, 0x13);
    }

    Rectangle BackButton { get { return new Rectangle(S(8), S(6), S(20), S(20)); } }
    Rectangle OpenButton { get { return new Rectangle(Width - S(28), S(6), S(20), S(20)); } }
    Rectangle CollapseButton { get { return new Rectangle((IsPortal ? OpenButton.Left : Width - S(8)) - S(22), S(6), S(20), S(20)); } }

    string[] ActiveLabels()
    {
        if (!HasGroup) return Width < S(360) ? ShortTabs : TabNames;
        string[] labels = new string[Merged.Count + 1];
        labels[0] = Title;
        for (int i = 0; i < Merged.Count; i++) labels[i + 1] = Merged[i].Title;
        return labels;
    }

    Rectangle[] TabRects()
    {
        string[] labels = ActiveLabels();
        int[] widths = new int[labels.Length];
        int total = 0;
        for (int i = 0; i < labels.Length; i++)
        {
            widths[i] = TextRenderer.MeasureText(labels[i], TabFont).Width + S(8);
            total += widths[i];
        }
        Rectangle[] rects = new Rectangle[labels.Length];
        int left = S(7), space = Math.Max(0, Width - S(14)), sum = 0;
        for (int i = 0; i < labels.Length; i++)
        {
            int x = left + space * sum / total;
            sum += widths[i];
            rects[i] = new Rectangle(x, S(34), left + space * sum / total - x, S(30));
        }
        return rects;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if ((!Tabs && !HasGroup) || Collapsed) return;
        int found = -1;
        Rectangle[] rects = TabRects();
        for (int i = 0; i < rects.Length; i++)
            if (rects[i].Contains(e.Location)) { found = i; break; }
        if (found != hoverTab) { hoverTab = found; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (hoverTab != -1) { hoverTab = -1; Invalidate(); }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && CollapseButton.Contains(e.Location))
        {
            if (AutoRollup) AutoRollup = false;
            SetCollapsed(!Collapsed);
            if (Changed != null) Changed(this, EventArgs.Empty);
            return;
        }
        if ((!Tabs && !HasGroup) || Collapsed) return;
        Rectangle[] rects = TabRects();
        for (int i = 0; i < rects.Length; i++)
        {
            if (!rects[i].Contains(e.Location)) continue;
            if (e.Button == MouseButtons.Middle && HasGroup && i > 0 && SplitMerged != null)
            {
                SplitMerged(this, i - 1);
                return;
            }
            if (e.Button == MouseButtons.Left)
            {
                int cur = HasGroup ? ActiveMerged : filter;
                if (i != cur)
                {
                    if (HasGroup) ActiveMerged = i;
                    else filter = i;
                    shown = null;
                    Render();
                }
            }
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        if (CanGoUp && BackButton.Contains(e.Location) && Back != null) Back(this, EventArgs.Empty);
        else if (IsPortal && OpenButton.Contains(e.Location) && OpenFolder != null) OpenFolder(this, EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        int header = S(32);
        using (SolidBrush hb = new SolidBrush(theme.Header))
            e.Graphics.FillRectangle(hb, 0, 0, Width, header);
        e.Graphics.DrawLine(HeaderLinePen, 0, header - 1, Width, header - 1);

        int left = S(10), right = CollapseButton.Left - S(4);
        TextFormatFlags center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        if (CanGoUp)
        {
            TextRenderer.DrawText(e.Graphics, "←", NavFont, BackButton, theme.Accent, center);
            left = BackButton.Right + S(2);
        }
        if (IsPortal)
            TextRenderer.DrawText(e.Graphics, "↗", NavFont, OpenButton, Color.FromArgb(170, 175, 190), center);

        string glyph = AutoRollup ? "⊟" : (Collapsed ? "▸" : "▾");
        TextRenderer.DrawText(e.Graphics, glyph, InfoFont, CollapseButton, AutoRollup ? theme.Accent : Color.FromArgb(150, 155, 170), center);

        string count = List.Items.Count.ToString();
        int info = TextRenderer.MeasureText(count, InfoFont).Width;
        TextRenderer.DrawText(e.Graphics, count, InfoFont, new Rectangle(right - info, 0, info, header),
            Color.FromArgb(130, 135, 150), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

        TextRenderer.DrawText(e.Graphics, ActiveBlock.Title, TitleFont, new Rectangle(left, 0, Math.Max(0, right - info - left - S(6)), header),
            Color.White, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        if ((Tabs || HasGroup) && !Collapsed)
        {
            int active = HasGroup ? ActiveMerged : filter;
            string[] labels = ActiveLabels();
            Rectangle[] rects = TabRects();
            Color tabAct = ControlPaint.Dark(theme.Accent, 0.72f);
            Color tabHov = ControlPaint.Light(theme.Bg, 0.08f);
            using (SolidBrush ab = new SolidBrush(tabAct))
            using (SolidBrush hb = new SolidBrush(tabHov))
            using (SolidBrush ac = new SolidBrush(theme.Accent))
            {
                for (int i = 0; i < rects.Length; i++)
                {
                    Rectangle r = new Rectangle(rects[i].X + S(2), rects[i].Y + S(2), Math.Max(0, rects[i].Width - S(4)), rects[i].Height - S(4));
                    if (i == active) e.Graphics.FillRectangle(ab, r);
                    else if (i == hoverTab) e.Graphics.FillRectangle(hb, r);
                    TextRenderer.DrawText(e.Graphics, labels[i], TabFont, r,
                        i == active ? theme.Accent : i == hoverTab ? Color.White : Color.FromArgb(155, 160, 175), center | TextFormatFlags.EndEllipsis);
                    if (i == active)
                        e.Graphics.FillRectangle(ac, r.X + S(4), r.Bottom - S(2), Math.Max(0, r.Width - S(8)), S(2));
                }
            }
            e.Graphics.DrawLine(HeaderLinePen, S(7), S(67), Width - S(7), S(67));
        }

        using (Pen p = new Pen(highlight ? theme.Accent : theme.Border))
        {
            e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            if (highlight) e.Graphics.DrawRectangle(p, 1, 1, Width - 3, Height - 3);
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x46)
        {
            Native.WINDOWPOS w = (Native.WINDOWPOS)Marshal.PtrToStructure(m.LParam, typeof(Native.WINDOWPOS));
            if ((w.flags & 0x4) == 0) { w.after = new IntPtr(1); Marshal.StructureToPtr(w, m.LParam, false); }
        }
        if (m.Msg == 0xA3)
        {
            if (AutoRollup) AutoRollup = false;
            SetCollapsed(!Collapsed);
            if (Changed != null) Changed(this, EventArgs.Empty);
            return;
        }
        if (m.Msg == 0xA5 && HeaderMenu != null)
        {
            HeaderMenu(this, EventArgs.Empty);
            return;
        }
        base.WndProc(ref m);
        if (m.Msg != 0x84) return;
        long l = m.LParam.ToInt64();
        Point c = PointToClient(new Point((short)(l & 0xFFFF), (short)((l >> 16) & 0xFFFF)));
        if ((CanGoUp && BackButton.Contains(c)) || (IsPortal && OpenButton.Contains(c)) || CollapseButton.Contains(c))
        {
            m.Result = new IntPtr(1);
            return;
        }
        if (Locked)
        {
            m.Result = new IntPtr(1);
            return;
        }
        int edge = S(7);
        bool left = c.X < edge, right = c.X >= Width - edge, top = c.Y < edge, bottom = c.Y >= Height - edge;
        int hit = top && left ? 13 : top && right ? 14 : bottom && left ? 16 : bottom && right ? 17
                : left ? 10 : right ? 11 : top ? 12 : bottom ? 15 : c.Y < S(32) ? 2 : 1;
        m.Result = new IntPtr(hit);
    }
}
