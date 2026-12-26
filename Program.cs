using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

class App : ApplicationContext
{
    readonly Storage store = new Storage();
    readonly Theme theme;
    readonly List<Block> blocks = new List<Block>();
    readonly NotifyIcon tray = new NotifyIcon();
    readonly ToolStripMenuItem searchItem = new ToolStripMenuItem();
    readonly ToolStripMenuItem toggleAllItem = new ToolStripMenuItem("Скрыть все блоки");
    readonly ToolStripMenuItem lockItem = new ToolStripMenuItem("Закрепить сетку");
    readonly System.Windows.Forms.Timer delay = new System.Windows.Forms.Timer();
    readonly List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
    readonly DesktopHook hook;
    readonly QuickSearch search;
    readonly DragDrop dnd;
    readonly IntPtr icons;
    readonly bool iconsWereVisible;
    SettingsForm settingsForm;
    bool allHidden;
    bool locked;

    public App()
    {
        theme = new Theme(store.Dir);
        theme.Changed += delegate
        {
            foreach (Block b in blocks) b.ApplyTheme();
            if (search != null) search.RebindHotkey();
            searchItem.Text = "Быстрый поиск (" + theme.HotkeyText() + ")";
        };

        dnd = new DragDrop(store, theme, blocks, Find, Fill, AddPortal, Rename, Recycle, ShowContextMenu);
        for (int i = 0; i < Storage.Names.Length; i++) AddBlock(i, Storage.Names[i], null);

        LoadLines("custom.txt", delegate(string[] p)
        {
            int id;
            if (p.Length == 2 && int.TryParse(p[0], out id) && id >= Storage.Names.Length && id < Storage.PortalBase && Find(id) == null)
                AddBlock(id, p[1], null);
        });
        LoadLines("portals.txt", delegate(string[] p)
        {
            int id;
            if (p.Length == 2 && int.TryParse(p[0], out id) && id >= Storage.PortalBase && p[1].Length > 0 && Find(id) == null)
                AddBlock(id, Block.NameOf(p[1]), p[1]);
        });

        Find(Storage.FilesId).SetTabs(true);
        Find(Storage.FilesId).SetListMode(true);
        foreach (Block b in blocks) if (b.IsPortal) b.SetListMode(true);

        LoadFlags("tabs.txt", delegate(Block b) { b.SetTabs(true); });
        LoadFlags("compact.txt", delegate(Block b) { b.SetHideLabels(true); });
        LoadFlags("rollup.txt", delegate(Block b) { b.SetAutoRollup(true); });
        LoadLines("listmode.txt", delegate(string[] p)
        {
            int id; Block b;
            if (p.Length == 2 && int.TryParse(p[0], out id) && (b = Find(id)) != null)
                b.SetListMode(p[1] == "1");
        });
        LoadLines("moved.txt", delegate(string[] p)
        {
            int n;
            if (p.Length == 2 && int.TryParse(p[1], out n) && Find(n) != null) store.Moved[p[0]] = n;
        });

        SetLocked(store.IsLocked(), false);

        delay.Interval = 700;
        delay.Tick += delegate { delay.Stop(); Fill(); };

        Fill();
        Storage.Arrange(blocks, Find);
        foreach (Block b in blocks) store.RestorePos(b);
        LoadGroups();
        foreach (Block b in blocks) if (b.Host == null) b.Show();

        icons = Native.DesktopIcons();
        iconsWereVisible = Native.IsWindowVisible(icons);
        Native.ShowWindow(icons, 0);

        search = new QuickSearch(blocks, theme);
        hook = new DesktopHook(blocks, ToggleAllBlocks, ShowDesktopMenu);
        BuildTray();

        foreach (string d in FileActions.Desktops())
        {
            if (!Directory.Exists(d)) continue;
            FileSystemWatcher fw = new FileSystemWatcher(d);
            fw.SynchronizingObject = blocks[0];
            FileSystemEventHandler changed = delegate { Later(); };
            fw.Created += changed; fw.Deleted += changed;
            fw.Renamed += delegate { Later(); };
            fw.EnableRaisingEvents = true;
            watchers.Add(fw);
        }
    }

    void SetLocked(bool value, bool save)
    {
        locked = value;
        lockItem.Checked = value;
        foreach (Block b in blocks) b.Locked = value;
        if (save) store.SetLocked(value);
    }

    void OpenSettings()
    {
        if (settingsForm != null && !settingsForm.IsDisposed)
        {
            settingsForm.Activate();
            return;
        }
        settingsForm = new SettingsForm(theme, store, locked, delegate(bool v) { SetLocked(v, true); });
        settingsForm.Show();
    }

    DarkMenu CreateMainMenu(bool forTray)
    {
        DarkMenu menu = new DarkMenu(theme);
        ToolStripMenuItem sItem = new ToolStripMenuItem("Быстрый поиск (" + theme.HotkeyText() + ")");
        sItem.Click += delegate { search.Toggle(); };
        menu.Items.Add(sItem);
        menu.Items.Add("Настройки и внешний вид", null, delegate { OpenSettings(); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Создать блок", null, delegate { CreateBlock(); });
        menu.Items.Add("Создать портал папки", null, delegate { ChoosePortal(); });
        menu.Items.Add(new ToolStripSeparator());

        ToolStripMenuItem hItem = new ToolStripMenuItem(allHidden ? "Показать все блоки" : "Скрыть все блоки");
        hItem.Click += delegate { ToggleAllBlocks(); };
        menu.Items.Add(hItem);

        ToolStripMenuItem lItem = new ToolStripMenuItem("Закрепить сетку");
        lItem.Checked = locked;
        lItem.Click += delegate { SetLocked(!locked, true); };
        menu.Items.Add(lItem);

        menu.Items.Add("Обновить", null, delegate { Fill(); });
        menu.Items.Add("Выстроить заново", null, delegate
        {
            if (allHidden) ToggleAllBlocks();
            Storage.Arrange(blocks, Find);
            foreach (Block b in blocks)
                try { File.Delete(store.PosFile(b.Id)); } catch (IOException) { }
        });
        if (forTray)
        {
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Выход (вернуть значки)", null, delegate { ExitThread(); });
        }
        return menu;
    }

    void ShowDesktopMenu(Point pos)
    {
        DarkMenu menu = CreateMainMenu(false);
        ShowContextMenu(menu, pos);
    }

    void BuildTray()
    {
        Icon appIcon = null;
        try { appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        tray.Icon = appIcon ?? SystemIcons.Application;
        tray.Text = "Blocks";
        tray.MouseUp += delegate(object s, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) OpenSettings();
            else if (e.Button == MouseButtons.Right)
            {
                DarkMenu m = CreateMainMenu(true);
                ShowContextMenu(m, Cursor.Position);
            }
        };
        tray.Visible = true;
    }

    void LoadLines(string name, Action<string[]> parse)
    {
        string file = Path.Combine(store.Dir, name);
        if (!File.Exists(file)) return;
        foreach (string line in File.ReadAllLines(file))
            parse(line.Split(new char[] { '|' }, 2));
    }

    void LoadFlags(string name, Action<Block> apply)
    {
        LoadLines(name, delegate(string[] p)
        {
            int id; Block b;
            if (p.Length > 0 && int.TryParse(p[0], out id) && (b = Find(id)) != null) apply(b);
        });
    }

    void LoadGroups()
    {
        LoadLines("groups.txt", delegate(string[] p)
        {
            int hostId;
            if (p.Length != 2 || !int.TryParse(p[0], out hostId)) return;
            Block host = Find(hostId);
            if (host == null || host.Host != null) return;
            foreach (string raw in p[1].Split(','))
            {
                int childId;
                Block child;
                if (int.TryParse(raw, out childId) && (child = Find(childId)) != null && child != host && child.Host == null)
                    MergeBlocks(host, child, false);
            }
        });
    }

    void MergeBlocks(Block host, Block child, bool save)
    {
        if (host == null || child == null || host == child || host.Host != null || child.Host != null || child.HasGroup) return;
        child.Host = host;
        host.Merged.Add(child);
        host.ActiveMerged = host.Merged.Count;
        child.Hide();
        host.SyncPadding();
        host.ForceRender();
        if (save) store.SaveGroups(blocks);
    }

    void SplitChild(Block host, int index)
    {
        if (index < 0 || index >= host.Merged.Count) return;
        Block child = host.Merged[index];
        host.Merged.RemoveAt(index);
        child.Host = null;
        host.ActiveMerged = Math.Min(host.ActiveMerged, host.Merged.Count);
        host.SyncPadding();
        host.ForceRender();
        child.Bounds = new Rectangle(host.Left + host.S(24), host.Top + host.S(36), host.Width, host.Height);
        child.ForceRender();
        if (!allHidden) child.Show();
        store.SaveGroups(blocks);
        store.SavePos(child);
    }

    void TryDockOnRelease(Block moved)
    {
        if (moved.Host != null || moved.HasGroup) return;
        Point center = new Point(moved.Left + moved.Width / 2, moved.Top + moved.S(16));
        foreach (Block target in blocks)
        {
            if (target == moved || target.Host != null || !target.Visible) continue;
            Rectangle header = new Rectangle(target.Left, target.Top, target.Width, target.S(36));
            if (header.Contains(center))
            {
                MergeBlocks(target, moved, true);
                return;
            }
        }
    }

    void ToggleAllBlocks()
    {
        allHidden = !allHidden;
        toggleAllItem.Text = allHidden ? "Показать все блоки" : "Скрыть все блоки";
        foreach (Block b in blocks)
        {
            if (b.Host != null) continue;
            if (allHidden) b.Hide();
            else b.Show();
        }
    }

    void Later() { delay.Stop(); delay.Start(); }
    Block Find(int id) { return blocks.Find(delegate(Block b) { return b.Id == id; }); }

    Block AddBlock(int id, string title, string root)
    {
        Block b = new Block(id, title, root, theme);
        b.Locked = locked;
        b.ResizeEnd += delegate { store.SavePos(b); TryDockOnRelease(b); };
        b.Changed += delegate { store.SavePos(b); store.SaveRollup(blocks); };
        b.SplitMerged += delegate(object s, int idx) { SplitChild(b, idx); };
        if (b.IsPortal)
        {
            b.SetTabs(true);
            b.SetListMode(true);
            b.Back += delegate { Go(b, Path.GetDirectoryName(b.Current)); };
            b.OpenFolder += delegate { FileActions.Run(b.Current, ""); };
        }
        b.HeaderMenu += delegate { ShowHeaderMenu(b); };
        dnd.Wire(b, Go);
        blocks.Add(b);
        return b;
    }

    void ShowHeaderMenu(Block b)
    {
        Block cur = b.ActiveBlock;
        DarkMenu m = new DarkMenu(theme);
        ToolStripMenuItem listView = new ToolStripMenuItem("Вид: Список (полные имена)");
        listView.Checked = cur.ListMode;
        listView.Click += delegate
        {
            cur.SetListMode(!cur.ListMode);
            if (b != cur) b.SetListMode(cur.ListMode);
            store.SaveListModes(blocks);
        };
        m.Items.Add(listView);

        ToolStripMenuItem rollup = new ToolStripMenuItem("Авто-сворачивание");
        rollup.Checked = b.AutoRollup;
        rollup.Click += delegate { b.SetAutoRollup(!b.AutoRollup); store.SaveRollup(blocks); store.SavePos(b); };
        m.Items.Add(rollup);

        if (!cur.ListMode)
        {
            ToolStripMenuItem labels = new ToolStripMenuItem("Скрыть имена");
            labels.Checked = cur.HideLabels;
            labels.Click += delegate { cur.SetHideLabels(!cur.HideLabels); store.SaveCompact(blocks); };
            m.Items.Add(labels);
        }

        if (!b.HasGroup && !b.IsPortal && b.Id != Storage.FilesId)
        {
            ToolStripMenuItem toggle = new ToolStripMenuItem("Вкладки фильтров");
            toggle.Checked = b.Tabs;
            toggle.Click += delegate { b.SetTabs(!b.Tabs); b.Render(); store.SaveTabs(blocks); };
            m.Items.Add(toggle);
        }
        if (b.HasGroup)
            m.Items.Add("Разъединить все вкладки", null, delegate
            {
                while (b.Merged.Count > 0) SplitChild(b, b.Merged.Count - 1);
            });
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Настройки и внешний вид...", null, delegate { OpenSettings(); });
        if (b.Id >= Storage.Names.Length)
            m.Items.Add(b.IsPortal ? "Удалить портал" : "Удалить блок", null, delegate
            {
                blocks[0].BeginInvoke(new MethodInvoker(delegate { RemoveBlock(b); }));
            });
        ShowContextMenu(m, Cursor.Position);
    }

    void ShowContextMenu(ContextMenuStrip m, Point pos)
    {
        if (hook != null) hook.MenuOpen = true;
        m.Closed += delegate { if (hook != null) hook.MenuOpen = false; };
        m.Show(pos);
    }

    void CreateBlock()
    {
        string title = FileActions.Prompt("Создать блок", "");
        if (title == null) return;
        if (allHidden) ToggleAllBlocks();
        int id = Storage.Names.Length;
        foreach (Block x in blocks) if (!x.IsPortal) id = Math.Max(id, x.Id + 1);
        Block b = AddBlock(id, title, null);
        store.SaveCustom(blocks);
        Fill();
        Storage.ArrangeCustom(blocks, b);
        b.Show();
        store.SavePos(b);
    }

    void ChoosePortal()
    {
        using (FolderBrowserDialog d = new FolderBrowserDialog())
        {
            d.Description = "Папка для портала";
            d.ShowNewFolderButton = true;
            if (d.ShowDialog() == DialogResult.OK) AddPortal(d.SelectedPath);
        }
    }

    void AddPortal(string path)
    {
        if (!Directory.Exists(path)) return;
        if (allHidden) ToggleAllBlocks();
        path = Path.GetFullPath(path);
        int id = Storage.PortalBase;
        foreach (Block x in blocks) if (x.IsPortal) id = Math.Max(id, x.Id + 1);
        Block b = AddBlock(id, Block.NameOf(path), path);
        store.SavePortals(blocks);
        Fill();
        Storage.ArrangeCustom(blocks, b);
        b.Show();
        store.SavePos(b);
    }

    void RemoveBlock(Block b)
    {
        while (b.Merged.Count > 0) SplitChild(b, b.Merged.Count - 1);
        foreach (string path in new List<string>(store.Moved.Keys))
            if (store.Moved[path] == b.Id) store.Moved[path] = Storage.FilesId;
        store.SaveMoved();
        Unwatch(b);
        blocks.Remove(b);
        store.SaveCustom(blocks);
        store.SavePortals(blocks);
        store.SaveTabs(blocks);
        store.SaveCompact(blocks);
        store.SaveRollup(blocks);
        store.SaveListModes(blocks);
        store.SaveGroups(blocks);
        try { File.Delete(store.PosFile(b.Id)); } catch (IOException) { }
        b.Dispose();
        Fill();
    }

    static int ByDateDesc(string a, string b)
    {
        bool da = Directory.Exists(a), db = Directory.Exists(b);
        if (da != db) return da ? -1 : 1;
        DateTime ta = DateTime.MinValue, tb = DateTime.MinValue;
        try { ta = da ? Directory.GetLastWriteTime(a) : File.GetLastWriteTime(a); } catch { }
        try { tb = db ? Directory.GetLastWriteTime(b) : File.GetLastWriteTime(b); } catch { }
        int cmp = tb.CompareTo(ta);
        return cmp != 0 ? cmp : FileActions.ByName(a, b);
    }

    void Fill()
    {
        List<string> paths = new List<string> { "shell:RecycleBinFolder" };
        foreach (string d in FileActions.Desktops()) paths.AddRange(FileActions.Entries(d));
        paths.Sort(FileActions.ByName);

        foreach (Block b in blocks)
        {
            b.Paths.Clear();
            if (!b.IsPortal) continue;
            while (!Block.Same(b.Current, b.Root) && !Directory.Exists(b.Current))
            {
                string parent = Path.GetDirectoryName(b.Current);
                if (parent == null) break;
                b.Navigate(parent);
            }
            Watch(b);
            b.Paths.AddRange(FileActions.Entries(b.Current));
            b.Paths.Sort(ByDateDesc);
        }
        foreach (string p in paths)
        {
            Block target = Find(store.Category(p, Find)) ?? Find(Storage.FilesId);
            if (target != null) target.Paths.Add(p);
        }
        foreach (Block b in blocks) b.Render();
        Block.PruneIcons();
    }

    void Go(Block b, string folder)
    {
        if (folder == null || !Directory.Exists(folder)) { Fill(); return; }
        b.Navigate(folder);
        Fill();
    }

    void Watch(Block b)
    {
        bool exists = Directory.Exists(b.Current);
        if (exists && b.Watcher != null && b.Watcher.Path == b.Current) return;
        Unwatch(b);
        if (!exists) return;
        FileSystemWatcher fw = null;
        try
        {
            fw = new FileSystemWatcher(b.Current);
            fw.SynchronizingObject = b;
            FileSystemEventHandler changed = delegate { Later(); };
            fw.Created += changed; fw.Deleted += changed;
            fw.Renamed += delegate { Later(); };
            fw.Error += delegate { if (b.Watcher == fw) { Unwatch(b); Later(); } };
            fw.EnableRaisingEvents = true;
            b.Watcher = fw;
        }
        catch (Exception) { if (fw != null) fw.Dispose(); }
    }

    static void Unwatch(Block b) { if (b.Watcher != null) { b.Watcher.Dispose(); b.Watcher = null; } }

    void Rename(string path)
    {
        string name = Path.GetFileName(path), ext = Path.GetExtension(path).ToLower();
        string hidden = !Directory.Exists(path) && (ext == ".lnk" || ext == ".url") ? Path.GetExtension(path) : "";
        string value = FileActions.Prompt("Переименовать", name.Substring(0, name.Length - hidden.Length));
        if (value == null) return;
        if (value.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { MessageBox.Show("Недопустимые символы в имени", "Blocks"); return; }
        string target = Path.Combine(Path.GetDirectoryName(path), value + hidden);
        if (target == path) return;
        if (!string.Equals(target, path, StringComparison.OrdinalIgnoreCase) && (File.Exists(target) || Directory.Exists(target)))
        {
            MessageBox.Show("Такое имя уже занято", "Blocks");
            return;
        }
        int id = store.Category(path, Find);
        if (!Native.FileOp(Native.FO_RENAME, path, target, 0x40)) return;
        if (!File.Exists(target) && !Directory.Exists(target)) return;
        if (FileActions.OnDesktop(target)) { store.Moved.Remove(path); store.Moved[target] = id; store.SaveMoved(); }
        Fill();
    }

    void Recycle(string path)
    {
        if (!Native.FileOp(Native.FO_DELETE, path, null, 0x4040)) return;
        if (File.Exists(path) || Directory.Exists(path)) return;
        if (store.Moved.Remove(path)) store.SaveMoved();
        Fill();
    }

    protected override void ExitThreadCore()
    {
        if (settingsForm != null && !settingsForm.IsDisposed) settingsForm.Dispose();
        if (search != null) search.Dispose();
        if (hook != null) hook.Dispose();
        foreach (FileSystemWatcher fw in watchers) fw.Dispose();
        foreach (Block b in blocks) Unwatch(b);
        if (iconsWereVisible) Native.ShowWindow(icons, 5);
        tray.Visible = false;
        tray.Dispose();
        base.ExitThreadCore();
    }

    [STAThread]
    static void Main()
    {
        bool first;
        using (Mutex m = new Mutex(true, "BlocksDesktop", out first))
        {
            if (!first) return;
            Native.SetProcessDPIAware();
            Application.EnableVisualStyles();
            App app = null;
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
            {
                MessageBox.Show(e.Exception.ToString(), "Blocks");
            };
            try
            {
                app = new App();
                Application.Run(app);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "Blocks");
            }
            finally
            {
                Native.ShowWindow(Native.DesktopIcons(), 5);
            }
        }
    }
}
