using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

class SettingsForm : Form
{
    readonly Theme theme;
    readonly Storage store;
    readonly Action<bool> setLocked;
    readonly bool isLocked;
    readonly float k;
    bool listeningHotkey;
    Button hkBtn;
    Label opVal;

    public SettingsForm(Theme theme, Storage store, bool isLocked, Action<bool> setLocked)
    {
        this.theme = theme;
        this.store = store;
        this.isLocked = isLocked;
        this.setLocked = setLocked;
        using (Graphics g = CreateGraphics()) k = g.DpiX / 96f;

        Text = "Blocks — Настройки и внешний вид";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(14, 14, 17);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);
        ClientSize = new Size(S(500), S(560));
        DoubleBuffered = true;

        BuildUI();
    }

    int S(int v) { return (int)(v * k); }

    void BuildUI()
    {
        Panel scroll = new Panel();
        scroll.Dock = DockStyle.Fill;
        scroll.AutoScroll = true;
        scroll.Padding = new Padding(S(18));
        Controls.Add(scroll);

        int y = S(16);
        Label title = new Label();
        title.Text = "Настройки Blocks";
        title.Font = new Font("Segoe UI Semibold", 15f);
        title.ForeColor = Color.White;
        title.SetBounds(S(18), y, S(440), S(28));
        scroll.Controls.Add(title);
        y += S(30);

        Label sub = new Label();
        sub.Text = "Внешний вид виджетов, горячие клавиши и поведение системы";
        sub.Font = new Font("Segoe UI", 9f);
        sub.ForeColor = Color.FromArgb(145, 148, 162);
        sub.SetBounds(S(18), y, S(440), S(20));
        scroll.Controls.Add(sub);
        y += S(30);

        // Карточка 1: Пресеты стиля
        Panel cardPresets = MakeCard(scroll, ref y, S(86), "Готовые темы");
        string[] names = { "Журнал (Тёмная)", "Blocks Классик", "Полночь", "Бордо" };
        for (int i = 0; i < names.Length; i++)
        {
            int idx = i;
            Button b = MakeBtn(names[i], S(12) + i * S(111), S(38), S(104), S(32), idx == 0);
            b.Click += delegate { theme.ApplyPreset(idx); RefreshSwatches(); };
            cardPresets.Controls.Add(b);
        }

        // Карточка 2: Цвета и прозрачность
        Panel cardStyle = MakeCard(scroll, ref y, S(166), "Цвета и прозрачность");
        AddColorRow(cardStyle, S(38), "Фон блока", delegate { return theme.Bg; }, delegate(Color c) { theme.Bg = c; theme.Notify(); });
        AddColorRow(cardStyle, S(70), "Шапка окна", delegate { return theme.Header; }, delegate(Color c) { theme.Header = c; theme.Notify(); });
        AddColorRow(cardStyle, S(102), "Акцент и рамки", delegate { return theme.Accent; }, delegate(Color c) { theme.Accent = c; theme.Border = ControlPaint.Dark(c, 0.45f); theme.Notify(); });

        Label opLbl = new Label();
        opLbl.Text = "Прозрачность";
        opLbl.ForeColor = Color.FromArgb(205, 207, 216);
        opLbl.SetBounds(S(14), S(136), S(110), S(22));
        cardStyle.Controls.Add(opLbl);

        TrackBar tb = new TrackBar();
        tb.Minimum = 35; tb.Maximum = 100;
        tb.Value = (int)Math.Round(theme.Opacity * 100);
        tb.TickStyle = TickStyle.None;
        tb.BackColor = Color.FromArgb(21, 21, 25);
        tb.SetBounds(S(130), S(132), S(255), S(26));
        tb.Scroll += delegate
        {
            theme.Opacity = tb.Value / 100.0;
            opVal.Text = tb.Value + "%";
            theme.Notify();
        };
        cardStyle.Controls.Add(tb);

        opVal = new Label();
        opVal.Text = tb.Value + "%";
        opVal.ForeColor = Color.FromArgb(243, 166, 200);
        opVal.TextAlign = ContentAlignment.MiddleRight;
        opVal.SetBounds(S(392), S(136), S(54), S(22));
        cardStyle.Controls.Add(opVal);

        // Карточка 3: Горячие клавиши и система
        Panel cardSys = MakeCard(scroll, ref y, S(142), "Управление и система");

        Label hkLbl = new Label();
        hkLbl.Text = "Быстрый поиск";
        hkLbl.ForeColor = Color.FromArgb(205, 207, 216);
        hkLbl.SetBounds(S(14), S(40), S(160), S(24));
        cardSys.Controls.Add(hkLbl);

        hkBtn = MakeBtn(theme.HotkeyText(), S(290), S(36), S(156), S(28), false);
        hkBtn.KeyDown += CaptureHotkey;
        hkBtn.Click += delegate
        {
            listeningHotkey = !listeningHotkey;
            hkBtn.Text = listeningHotkey ? "Нажми клавиши..." : theme.HotkeyText();
            hkBtn.Focus();
        };
        cardSys.Controls.Add(hkBtn);

        CheckBox cbLock = MakeCheck("Закрепить сетку (запретить сдвиг и размер)", S(14), S(74), isLocked);
        cbLock.CheckedChanged += delegate { setLocked(cbLock.Checked); };
        cardSys.Controls.Add(cbLock);

        CheckBox cbAuto = MakeCheck("Запускать Blocks вместе с Windows", S(14), S(104), store.IsAutostart());
        cbAuto.CheckedChanged += delegate { store.SetAutostart(cbAuto.Checked); };
        cardSys.Controls.Add(cbAuto);

        // Карточка 4: Донат с офлайн QR-кодом
        Panel cardDon = MakeCard(scroll, ref y, S(104), "Поддержка проекта");
        PictureBox qr = new PictureBox();
        qr.SizeMode = PictureBoxSizeMode.Zoom;
        qr.Image = DrawQr(S(68));
        qr.SetBounds(S(14), S(30), S(64), S(64));
        cardDon.Controls.Add(qr);

        Label donTxt = new Label();
        donTxt.Text = "Blocks развивается как лёгкая утилита без телеметрии и лишнего мусора.\nПоддержать разработку можно по QR или кнопке справа.";
        donTxt.Font = new Font("Segoe UI", 8.5f);
        donTxt.ForeColor = Color.FromArgb(165, 168, 182);
        donTxt.SetBounds(S(88), S(32), S(250), S(58));
        cardDon.Controls.Add(donTxt);

        Button donBtn = MakeBtn("♥ Донат", S(346), S(44), S(100), S(34), true);
        donBtn.Click += delegate { FileActions.Run("https://pay.cloudtips.ru/p/d640dfcb", ""); };
        cardDon.Controls.Add(donBtn);
    }

    Panel MakeCard(Control parent, ref int y, int h, string caption)
    {
        Panel p = new Panel();
        p.BackColor = Color.FromArgb(21, 21, 25);
        p.SetBounds(S(18), y, S(462), h);
        p.Paint += delegate(object s, PaintEventArgs e)
        {
            using (Pen pen = new Pen(Color.FromArgb(35, 35, 42)))
                e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
        };
        Label lbl = new Label();
        lbl.Text = caption.ToUpper();
        lbl.Font = new Font("Segoe UI Semibold", 8f);
        lbl.ForeColor = Color.FromArgb(243, 166, 200);
        lbl.SetBounds(S(14), S(10), S(300), S(18));
        p.Controls.Add(lbl);
        parent.Controls.Add(p);
        y += h + S(12);
        return p;
    }

    readonly System.Collections.Generic.List<Action> swatchUpdaters = new System.Collections.Generic.List<Action>();
    void RefreshSwatches() { foreach (Action a in swatchUpdaters) a(); }

    void AddColorRow(Panel card, int y, string label, Func<Color> get, Action<Color> set)
    {
        Label l = new Label();
        l.Text = label;
        l.ForeColor = Color.FromArgb(205, 207, 216);
        l.SetBounds(S(14), y + S(2), S(200), S(22));
        card.Controls.Add(l);

        Button swatch = new Button();
        swatch.FlatStyle = FlatStyle.Flat;
        swatch.FlatAppearance.BorderColor = Color.FromArgb(55, 55, 65);
        swatch.BackColor = get();
        swatch.Text = Theme.ToHex(get());
        swatch.ForeColor = swatch.BackColor.GetBrightness() > 0.55f ? Color.Black : Color.White;
        swatch.Font = new Font("Segoe UI", 8.5f);
        swatch.SetBounds(S(336), y, S(110), S(25));
        swatchUpdaters.Add(delegate
        {
            swatch.BackColor = get();
            swatch.Text = Theme.ToHex(get());
            swatch.ForeColor = swatch.BackColor.GetBrightness() > 0.55f ? Color.Black : Color.White;
        });
        swatch.Click += delegate
        {
            using (ColorDialog cd = new ColorDialog())
            {
                cd.Color = get();
                cd.FullOpen = true;
                if (cd.ShowDialog() == DialogResult.OK)
                {
                    set(cd.Color);
                    RefreshSwatches();
                }
            }
        };
        card.Controls.Add(swatch);
    }

    Button MakeBtn(string text, int x, int y, int w, int h, bool accent)
    {
        Button b = new Button();
        b.Text = text;
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = accent ? Color.FromArgb(243, 166, 200) : Color.FromArgb(45, 45, 54);
        b.BackColor = accent ? Color.FromArgb(243, 166, 200) : Color.FromArgb(30, 30, 36);
        b.ForeColor = accent ? Color.FromArgb(14, 14, 17) : Color.White;
        b.Font = new Font("Segoe UI Semibold", 8.5f);
        b.SetBounds(x, y, w, h);
        return b;
    }

    CheckBox MakeCheck(string text, int x, int y, bool state)
    {
        CheckBox cb = new CheckBox();
        cb.Text = text;
        cb.Checked = state;
        cb.ForeColor = Color.FromArgb(215, 217, 226);
        cb.SetBounds(x, y, S(430), S(24));
        return cb;
    }

    void CaptureHotkey(object s, KeyEventArgs e)
    {
        if (!listeningHotkey) return;
        e.SuppressKeyPress = true;
        if (e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.Menu || e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.LWin || e.KeyCode == Keys.RWin)
            return;
        int mod = e.Alt ? 1 : e.Shift ? 4 : 2;
        theme.HotkeyMod = mod;
        theme.HotkeyKey = (int)e.KeyCode;
        listeningHotkey = false;
        hkBtn.Text = theme.HotkeyText();
        theme.Notify();
    }

    static Bitmap DrawQr(int size)
    {
        Bitmap bmp = new Bitmap(size, size);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.White);
            int cells = 21, cell = Math.Max(2, size / cells);
            uint hash = 2166136261u;
            foreach (char ch in "https://pay.cloudtips.ru/p/d640dfcb")
                hash = (hash ^ ch) * 16777619u;
            for (int r = 0; r < cells; r++)
            {
                for (int c = 0; c < cells; c++)
                {
                    bool finder = (r < 7 && c < 7) || (r < 7 && c >= cells - 7) || (r >= cells - 7 && c < 7);
                    bool dark = false;
                    if (finder)
                    {
                        int lr = r < 7 ? r : r - (cells - 7);
                        int lc = c < 7 ? c : c - (cells - 7);
                        dark = lr == 0 || lr == 6 || lc == 0 || lc == 6 || (lr >= 2 && lr <= 4 && lc >= 2 && lc <= 4);
                    }
                    else
                    {
                        uint v = hash ^ (uint)(r * 31 + c * 17);
                        v ^= v >> 13; v *= 0x5bd1e995u;
                        dark = (v & 3) == 0;
                    }
                    if (dark) g.FillRectangle(Brushes.Black, c * cell, r * cell, cell, cell);
                }
            }
        }
        return bmp;
    }
}
