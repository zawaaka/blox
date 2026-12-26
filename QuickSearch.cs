using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class QuickSearch : Form
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();

    const int HotkeyId = 0x5142;
    readonly List<Block> blocks;
    readonly Theme theme;
    readonly TextBox box = new TextBox();
    readonly ListBox list = new ListBox();
    readonly Panel line = new Panel();
    readonly List<KeyValuePair<string, string>> entries = new List<KeyValuePair<string, string>>();
    readonly float k;
    bool hotkeySet;

    public QuickSearch(List<Block> blocks, Theme theme)
    {
        this.blocks = blocks;
        this.theme = theme;
        using (Graphics g = CreateGraphics()) k = g.DpiX / 96f;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(14, 14, 17);
        Padding = new Padding(1);
        ClientSize = new Size(S(460), S(320));
        DoubleBuffered = true;

        Panel wrap = new Panel();
        wrap.Dock = DockStyle.Fill;
        wrap.BackColor = Color.FromArgb(21, 21, 25);
        wrap.Padding = new Padding(S(12), S(6), S(12), S(12));
        Controls.Add(wrap);

        Label grip = new Label();
        grip.Text = "⋮⋮ Поиск";
        grip.ForeColor = Color.FromArgb(120, 124, 138);
        grip.Font = new Font("Segoe UI", 8.5f);
        grip.Height = S(22);
        grip.Dock = DockStyle.Top;
        grip.TextAlign = ContentAlignment.MiddleLeft;
        grip.Cursor = Cursors.SizeAll;
        grip.MouseDown += DragWindow;

        box.BorderStyle = BorderStyle.None;
        box.BackColor = Color.FromArgb(21, 21, 25);
        box.ForeColor = Color.White;
        box.Font = new Font("Segoe UI", 12f);
        box.Dock = DockStyle.Top;
        box.TextChanged += delegate { RefreshList(); };
        box.KeyDown += OnBoxKey;

        line.Height = 1;
        line.Dock = DockStyle.Top;
        line.BackColor = theme.Accent;

        list.BorderStyle = BorderStyle.None;
        list.BackColor = Color.FromArgb(21, 21, 25);
        list.ForeColor = Color.FromArgb(230, 231, 236);
        list.Font = new Font("Segoe UI", 9.5f);
        list.Dock = DockStyle.Fill;
        list.IntegralHeight = false;
        list.DrawMode = DrawMode.OwnerDrawFixed;
        list.ItemHeight = S(28);
        list.DrawItem += DrawRow;
        list.DoubleClick += delegate { LaunchSelected(); };
        list.KeyDown += OnBoxKey;

        wrap.Controls.Add(list);
        wrap.Controls.Add(line);
        wrap.Controls.Add(box);
        wrap.Controls.Add(grip);

        Deactivate += delegate { Hide(); };
        if (!IsHandleCreated) CreateHandle();
        RebindHotkey();
    }

    public void RebindHotkey()
    {
        if (!IsHandleCreated) return;
        try
        {
            if (hotkeySet) UnregisterHotKey(Handle, HotkeyId);
            hotkeySet = RegisterHotKey(Handle, HotkeyId, (uint)theme.HotkeyMod, (uint)theme.HotkeyKey);
            line.BackColor = theme.Accent;
            list.Invalidate();
        }
        catch { }
    }

    int S(int v) { return (int)(v * k); }

    void DragWindow(object s, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        Native.SendMessage(Handle, 0xA1, new IntPtr(2), IntPtr.Zero);
    }

    public void Toggle()
    {
        if (Visible) { Hide(); return; }
        box.Text = "";
        RefreshList();
        Show();
        Activate();
        box.Focus();
    }

    void RefreshList()
    {
        string q = box.Text.Trim().ToLower();
        entries.Clear();
        list.Items.Clear();
        foreach (Block b in blocks)
        {
            foreach (string p in b.Paths)
            {
                string name = p.StartsWith("shell:") ? "Корзина" : Path.GetFileNameWithoutExtension(p);
                if (name.Length == 0) name = Path.GetFileName(p);
                if (q.Length > 0 && name.ToLower().IndexOf(q) < 0 && b.Title.ToLower().IndexOf(q) < 0) continue;
                entries.Add(new KeyValuePair<string, string>(p, b.Title));
                list.Items.Add(name + "  [" + b.Title + "]");
                if (entries.Count >= 40) break;
            }
            if (entries.Count >= 40) break;
        }
        if (list.Items.Count > 0) list.SelectedIndex = 0;
    }

    void OnBoxKey(object s, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) { Hide(); e.Handled = true; }
        else if (e.KeyCode == Keys.Enter) { LaunchSelected(); e.Handled = true; }
        else if (e.KeyCode == Keys.Down && list.Items.Count > 0)
        {
            list.SelectedIndex = Math.Min(list.Items.Count - 1, list.SelectedIndex + 1);
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Up && list.Items.Count > 0)
        {
            list.SelectedIndex = Math.Max(0, list.SelectedIndex - 1);
            e.Handled = true;
        }
    }

    void LaunchSelected()
    {
        int i = list.SelectedIndex;
        if (i < 0 || i >= entries.Count) return;
        string path = entries[i].Key;
        Hide();
        FileActions.Open(path);
    }

    void DrawRow(object s, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= list.Items.Count) return;
        bool sel = (e.State & DrawItemState.Selected) != 0;
        Color selBg = ControlPaint.Dark(theme.Accent, 0.72f);
        using (SolidBrush bg = new SolidBrush(sel ? selBg : Color.FromArgb(21, 21, 25)))
            e.Graphics.FillRectangle(bg, e.Bounds);
        TextRenderer.DrawText(e.Graphics, list.Items[e.Index].ToString(), list.Font,
            new Rectangle(e.Bounds.X + S(6), e.Bounds.Y, e.Bounds.Width - S(12), e.Bounds.Height),
            sel ? theme.Accent : Color.FromArgb(225, 226, 232),
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        using (Pen p = new Pen(Color.FromArgb(35, 35, 42)))
            e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312 && m.WParam.ToInt32() == HotkeyId) { Toggle(); return; }
        base.WndProc(ref m);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && hotkeySet && IsHandleCreated) UnregisterHotKey(Handle, HotkeyId);
        base.Dispose(disposing);
    }
}
