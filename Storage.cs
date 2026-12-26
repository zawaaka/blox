using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

class Storage
{
    public static readonly string[] Names = { "Игры", "Разработка", "Сеть и ИБ", "Интернет и общение", "Медиа и офис", "Папки и файлы" };
    static readonly string[][] Words = {
        new string[] { "hearts of iron", "binding of isaac", "supraland", "getting over", "blue archive", "yunyun", "rimworld", "steam", "my summer car", "paradox", "s.t.a.l.k.e.r", "factorio", "the forest", "vortex", "mumu", "tlauncher", "fear and hunger" },
        new string[] { "antigravity", "visual studio", "docker", "laragon", "git", "pycharm", "lm studio", "cherry studio", "pinokio", "virtualbox", "starwind" },
        new string[] { "nmap", "suricata", "i2p", "v2rayn", "happ", "synctrayzor", "pikpak" },
        new string[] { "firefox", "chrome", "edge", "brave", "telegram", "discord", "vk ", "gemini", "airi" },
        new string[] { "wallpaper", "capcut", "planmaker", "textmaker", "presentations", "word", "obsidian", "obs studio", "moises", "paint", "mpc-hc", "calibre", "4k video", "nvidia" }
    };

    public const int FilesId = 5;
    public const int PortalBase = 10000;
    public readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Blocks");
    public readonly Dictionary<string, int> Moved = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    public Storage() { Directory.CreateDirectory(Dir); }

    public string PosFile(int id) { return Path.Combine(Dir, "pos2_" + id + ".txt"); }

    public void SavePos(Block b)
    {
        if (b == null) return;
        try
        {
            int h = b.Collapsed ? b.FullHeight : b.Height;
            bool collapsed = b.Collapsed && !b.AutoRollup;
            File.WriteAllText(PosFile(b.Id), b.Left + "," + b.Top + "," + b.Width + "," + Math.Max(h, b.S(60)) + "," + collapsed);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public void RestorePos(Block b)
    {
        if (b == null || !File.Exists(PosFile(b.Id))) return;
        try
        {
            string[] p = File.ReadAllText(PosFile(b.Id)).Split(',');
            if (p.Length < 5) return;
            int x, y, w, h;
            bool collapsed;
            if (!int.TryParse(p[0], out x) || !int.TryParse(p[1], out y) || !int.TryParse(p[2], out w) || !int.TryParse(p[3], out h) || !bool.TryParse(p[4], out collapsed))
                return;
            w = Math.Max(w, b.S(140));
            h = Math.Max(h, b.S(60));
            Rectangle r = new Rectangle(x, y, w, h);
            if (!SystemInformation.VirtualScreen.IntersectsWith(r)) return;
            b.Bounds = r;
            b.FullHeight = h;
            b.SetCollapsed(b.AutoRollup || collapsed);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public void SaveCustom(List<Block> blocks)
    {
        List<string> lines = new List<string>();
        foreach (Block b in blocks)
            if (b.Id >= Names.Length && !b.IsPortal) lines.Add(b.Id + "|" + b.Title);
        File.WriteAllLines(Path.Combine(Dir, "custom.txt"), lines.ToArray());
    }

    public void SavePortals(List<Block> blocks)
    {
        List<string> lines = new List<string>();
        foreach (Block b in blocks)
            if (b.IsPortal) lines.Add(b.Id + "|" + b.Root);
        File.WriteAllLines(Path.Combine(Dir, "portals.txt"), lines.ToArray());
    }

    public void SaveTabs(List<Block> blocks)
    {
        List<string> lines = new List<string>();
        foreach (Block b in blocks)
            if (b.Tabs && !b.IsPortal && b.Id != FilesId) lines.Add(b.Id.ToString());
        File.WriteAllLines(Path.Combine(Dir, "tabs.txt"), lines.ToArray());
    }

    public void SaveCompact(List<Block> blocks)
    {
        List<string> lines = new List<string>();
        foreach (Block b in blocks)
            if (b.HideLabels) lines.Add(b.Id.ToString());
        File.WriteAllLines(Path.Combine(Dir, "compact.txt"), lines.ToArray());
    }

    public void SaveRollup(List<Block> blocks)
    {
        List<string> lines = new List<string>();
        foreach (Block b in blocks)
            if (b.AutoRollup) lines.Add(b.Id.ToString());
        File.WriteAllLines(Path.Combine(Dir, "rollup.txt"), lines.ToArray());
    }

    public void SaveListModes(List<Block> blocks)
    {
        List<string> lines = new List<string>();
        foreach (Block b in blocks)
            lines.Add(b.Id + "|" + (b.ListMode ? "1" : "0"));
        File.WriteAllLines(Path.Combine(Dir, "listmode.txt"), lines.ToArray());
    }

    public void SaveGroups(List<Block> blocks)
    {
        List<string> lines = new List<string>();
        foreach (Block b in blocks)
        {
            if (b.Merged.Count == 0) continue;
            List<string> ids = new List<string>();
            foreach (Block m in b.Merged) ids.Add(m.Id.ToString());
            lines.Add(b.Id + "|" + string.Join(",", ids.ToArray()));
        }
        File.WriteAllLines(Path.Combine(Dir, "groups.txt"), lines.ToArray());
    }

    public bool IsLocked() { return File.Exists(Path.Combine(Dir, "locked.txt")); }

    public void SetLocked(bool value)
    {
        string f = Path.Combine(Dir, "locked.txt");
        try
        {
            if (value) File.WriteAllText(f, "1");
            else if (File.Exists(f)) File.Delete(f);
        }
        catch { }
    }

    public bool IsAutostart()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
                return k != null && k.GetValue("Blocks") != null;
        }
        catch { return false; }
    }

    public void SetAutostart(bool enable)
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (k == null) return;
                if (enable) k.SetValue("Blocks", "\"" + Application.ExecutablePath + "\"");
                else k.DeleteValue("Blocks", false);
            }
        }
        catch { }
    }

    public void SaveMoved()
    {
        StringBuilder sb = new StringBuilder();
        foreach (KeyValuePair<string, int> kv in Moved) sb.AppendLine(kv.Key + "|" + kv.Value);
        File.WriteAllText(Path.Combine(Dir, "moved.txt"), sb.ToString());
    }

    public int Category(string path, Func<int, Block> find)
    {
        int n;
        if (Moved.TryGetValue(path, out n) && find(n) != null) return n;
        if (Directory.Exists(path)) return FilesId;
        string ext = Path.GetExtension(path).ToLower();
        if (ext != ".lnk" && ext != ".url" && ext != ".exe") return FilesId;
        string name = Path.GetFileNameWithoutExtension(path).ToLower() + " ";
        for (int i = 0; i < Words.Length; i++)
            foreach (string word in Words[i])
                if (name.Contains(word)) return i;
        if (ext == ".url")
        {
            try { if (File.ReadAllText(path).Contains("steam://")) return 0; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return FilesId;
    }

    public static void Arrange(List<Block> blocks, Func<int, Block> find)
    {
        Rectangle area = Screen.PrimaryScreen.WorkingArea;
        int[][] columns = { new int[] { 0, 1, 3 }, new int[] { 4, 2, 5 } };
        for (int c = 0; c < 2; c++)
        {
            int cols = c == 0 ? 5 : 6, y = area.Y + 8;
            foreach (int i in columns[c])
            {
                Block b = find(i);
                if (b == null) continue;
                b.SetCollapsed(false);
                int cw = b.HideLabels ? 56 : 74, ch = b.HideLabels ? 52 : 62;
                int width = b.S(cols * cw + 36);
                int rows = Math.Max(1, (b.List.Items.Count + cols - 1) / cols);
                int wanted = b.S(rows * ch + (b.Tabs ? 84 : 44));
                int height = Math.Min(wanted, Math.Max(b.S(120), area.Bottom - y - 8));
                int x = c == 0 ? area.X + 8 : area.Right - width - 8;
                b.Bounds = new Rectangle(x, y, width, height);
                b.FullHeight = height;
                if (b.AutoRollup) b.SetCollapsed(true);
                y += (b.AutoRollup ? b.S(32) : height) + 8;
            }
        }
        foreach (Block b in blocks)
            if (b != null && b.Id >= Names.Length) ArrangeCustom(blocks, b);
    }

    public static void ArrangeCustom(List<Block> blocks, Block b)
    {
        if (b == null) return;
        Rectangle area = Screen.PrimaryScreen.WorkingArea;
        int n = 0;
        foreach (Block x in blocks)
        {
            if (x == b) break;
            if (x != null && x.Id >= Names.Length) n++;
        }
        int width = b.S(4 * 74 + 36), cell = b.S(2 * 62 + 84);
        int rows = Math.Max(1, (area.Height - 8) / (cell + 8));
        int left = area.X + 16 + b.S(5 * 74 + 36);
        b.SetCollapsed(false);
        int h = b.Tabs ? cell : b.S(2 * 62 + 44);
        b.Bounds = new Rectangle(left + n / rows * (width + 8), area.Y + 8 + n % rows * (cell + 8), width, h);
        b.FullHeight = h;
        if (b.AutoRollup) b.SetCollapsed(true);
    }
}
