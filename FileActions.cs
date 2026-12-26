using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

static class FileActions
{
    public static string[] Desktops()
    {
        return new string[] {
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory) };
    }

    public static bool OnDesktop(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        string parent = Path.GetDirectoryName(path) ?? "";
        foreach (string d in Desktops())
            if (Block.Same(parent, d)) return true;
        return false;
    }

    public static List<string> Entries(string folder)
    {
        List<string> result = new List<string>();
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return result;
        try
        {
            foreach (string p in Directory.GetFileSystemEntries(folder))
            {
                try { if ((File.GetAttributes(p) & FileAttributes.Hidden) == 0) result.Add(p); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return result;
    }

    public static int ByName(string a, string b)
    {
        return string.Compare(Path.GetFileName(a), Path.GetFileName(b), true);
    }

    public static void Run(string file, string args, bool admin = false)
    {
        if (string.IsNullOrEmpty(file)) return;
        try
        {
            ProcessStartInfo info = new ProcessStartInfo(file, args);
            info.UseShellExecute = true;
            if (admin) info.Verb = "runas";
            Process proc = Process.Start(info);
            if (proc != null) proc.Dispose();
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            if (ex.NativeErrorCode != 1223) MessageBox.Show(ex.Message, "Blocks");
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Blocks"); }
    }

    public static bool CanElevate(string path)
    {
        if (string.IsNullOrEmpty(path) || path.StartsWith("shell:") || Directory.Exists(path)) return false;
        string ext = Path.GetExtension(path).ToLower();
        return ext == ".lnk" || ext == ".exe" || ext == ".bat" || ext == ".cmd" || ext == ".msc";
    }

    public static void Open(string path)
    {
        Run(path, "", (Control.ModifierKeys & Keys.Control) != 0 && CanElevate(path));
    }

    public static string Prompt(string caption, string value)
    {
        using (Form f = new Form())
        {
            float k;
            using (Graphics g = f.CreateGraphics()) k = g.DpiX / 96f;
            f.Text = caption;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MinimizeBox = f.MaximizeBox = false;
            f.ShowInTaskbar = false;
            f.TopMost = true;
            f.StartPosition = FormStartPosition.CenterScreen;
            f.BackColor = Color.FromArgb(32, 34, 40);
            f.Font = new Font("Segoe UI", 9f);
            f.ClientSize = new Size((int)(280 * k), (int)(76 * k));

            TextBox box = new TextBox();
            box.Text = value;
            box.BorderStyle = BorderStyle.FixedSingle;
            box.BackColor = Color.FromArgb(23, 25, 30);
            box.ForeColor = Color.White;
            box.SetBounds((int)(10 * k), (int)(10 * k), (int)(260 * k), (int)(24 * k));

            Button ok = new Button(), cancel = new Button();
            ok.Text = "OK"; cancel.Text = "Отмена";
            ok.DialogResult = DialogResult.OK; cancel.DialogResult = DialogResult.Cancel;
            ok.FlatStyle = cancel.FlatStyle = FlatStyle.Flat;
            ok.ForeColor = cancel.ForeColor = Color.White;
            ok.SetBounds((int)(100 * k), (int)(42 * k), (int)(80 * k), (int)(26 * k));
            cancel.SetBounds((int)(190 * k), (int)(42 * k), (int)(80 * k), (int)(26 * k));

            f.Controls.AddRange(new Control[] { box, ok, cancel });
            f.AcceptButton = ok;
            f.CancelButton = cancel;
            f.Shown += delegate { f.Activate(); box.Focus(); box.SelectAll(); };
            if (f.ShowDialog() != DialogResult.OK) return null;
            string result = box.Text.Trim();
            return result.Length == 0 ? null : result;
        }
    }

    public static string Import(string source, string folder, bool copy, bool toDesktop)
    {
        if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(folder)) return null;
        source = source.TrimEnd('\\');
        string name = Path.GetFileName(source);
        if (name.Length == 0 || (!File.Exists(source) && !Directory.Exists(source))) return null;
        if (!copy)
        {
            if (toDesktop && OnDesktop(source)) return source;
            if (Block.Same(Path.GetDirectoryName(source) ?? "", folder)) return source;
        }

        bool isFolder = Directory.Exists(source);
        if (!Directory.Exists(folder)) return null;
        if (isFolder && (folder.TrimEnd('\\') + "\\").StartsWith(source + "\\", StringComparison.OrdinalIgnoreCase)) return null;
        string stem = isFolder ? name : Path.GetFileNameWithoutExtension(name), ext = isFolder ? "" : Path.GetExtension(name);
        string target = Path.Combine(folder, name);
        for (int i = 2; File.Exists(target) || Directory.Exists(target); i++)
            target = Path.Combine(folder, stem + " (" + i + ")" + ext);

        bool done = Native.FileOp(copy ? Native.FO_COPY : Native.FO_MOVE, source, target, 0x241);
        return done && (File.Exists(target) || Directory.Exists(target)) ? target : null;
    }
}
