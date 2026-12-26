using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

class Theme
{
    public Color Bg = Color.FromArgb(32, 34, 40);
    public Color Header = Color.FromArgb(23, 25, 30);
    public Color Border = Color.FromArgb(90, 96, 115);
    public Color Accent = Color.FromArgb(243, 166, 200);
    public double Opacity = 0.82;
    public int IconSize = 32;
    public int HotkeyMod = 2; // 1=Alt, 2=Ctrl, 4=Shift, 8=Win
    public int HotkeyKey = 0x20; // Space
    public event EventHandler Changed;

    readonly string file;

    public Theme(string dir)
    {
        file = Path.Combine(dir, "theme.txt");
        Load();
    }

    public void Notify()
    {
        Save();
        if (Changed != null) Changed(this, EventArgs.Empty);
    }

    public string HotkeyText()
    {
        string mod = HotkeyMod == 1 ? "Alt" : HotkeyMod == 4 ? "Shift" : HotkeyMod == 8 ? "Win" : "Ctrl";
        string key = ((Keys)HotkeyKey).ToString();
        if (HotkeyKey == 0x20) key = "Space";
        return mod + " + " + key;
    }

    public void ApplyPreset(int index)
    {
        if (index == 0)
        {
            Bg = Color.FromArgb(14, 14, 17);
            Header = Color.FromArgb(21, 21, 25);
            Border = Color.FromArgb(35, 35, 42);
            Accent = Color.FromArgb(243, 166, 200);
        }
        else if (index == 1)
        {
            Bg = Color.FromArgb(32, 34, 40);
            Header = Color.FromArgb(23, 25, 30);
            Border = Color.FromArgb(90, 96, 115);
            Accent = Color.FromArgb(243, 166, 200);
        }
        else if (index == 2)
        {
            Bg = Color.FromArgb(18, 22, 30);
            Header = Color.FromArgb(13, 16, 22);
            Border = Color.FromArgb(52, 68, 92);
            Accent = Color.FromArgb(130, 185, 255);
        }
        else if (index == 3)
        {
            Bg = Color.FromArgb(26, 18, 24);
            Header = Color.FromArgb(18, 12, 17);
            Border = Color.FromArgb(88, 52, 70);
            Accent = Color.FromArgb(230, 115, 145);
        }
        Notify();
    }

    public void Load()
    {
        if (!File.Exists(file)) return;
        try
        {
            foreach (string line in File.ReadAllLines(file))
            {
                string[] p = line.Split(new char[] { '=' }, 2);
                if (p.Length != 2) continue;
                string k = p[0].Trim(), v = p[1].Trim();
                if (k == "bg") Bg = ParseColor(v, Bg);
                else if (k == "header") Header = ParseColor(v, Header);
                else if (k == "border") Border = ParseColor(v, Border);
                else if (k == "accent") Accent = ParseColor(v, Accent);
                else if (k == "opacity")
                {
                    int pct;
                    if (int.TryParse(v, out pct)) Opacity = Math.Max(0.35, Math.Min(1.0, pct / 100.0));
                }
                else if (k == "icon")
                {
                    int sz;
                    if (int.TryParse(v, out sz) && (sz == 24 || sz == 32 || sz == 40)) IconSize = sz;
                }
                else if (k == "hk_mod") int.TryParse(v, out HotkeyMod);
                else if (k == "hk_key") int.TryParse(v, out HotkeyKey);
            }
        }
        catch { }
    }

    public void Save()
    {
        try
        {
            string[] lines = {
                "bg=" + ToHex(Bg),
                "header=" + ToHex(Header),
                "border=" + ToHex(Border),
                "accent=" + ToHex(Accent),
                "opacity=" + (int)Math.Round(Opacity * 100),
                "icon=" + IconSize,
                "hk_mod=" + HotkeyMod,
                "hk_key=" + HotkeyKey
            };
            File.WriteAllLines(file, lines);
        }
        catch { }
    }

    public static string ToHex(Color c) { return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B); }

    public static Color ParseColor(string hex, Color fallback)
    {
        try { return ColorTranslator.FromHtml(hex.StartsWith("#") ? hex : "#" + hex); }
        catch { return fallback; }
    }
}
