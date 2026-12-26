using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

class DragDrop
{
    const string ItemFormat = "Blocks.Item";
    readonly Storage store;
    readonly Theme theme;
    readonly List<Block> blocks;
    readonly Func<int, Block> find;
    readonly Action fill;
    readonly Action<string> addPortal;
    readonly Action<string> rename;
    readonly Action<string> recycle;
    readonly Action<ContextMenuStrip, Point> showMenu;
    Block dragSource;

    public DragDrop(Storage store, Theme theme, List<Block> blocks, Func<int, Block> find, Action fill,
        Action<string> addPortal, Action<string> rename, Action<string> recycle, Action<ContextMenuStrip, Point> showMenu)
    {
        this.store = store;
        this.theme = theme;
        this.blocks = blocks;
        this.find = find;
        this.fill = fill;
        this.addPortal = addPortal;
        this.rename = rename;
        this.recycle = recycle;
        this.showMenu = showMenu;
    }

    static List<string> PortalFolders(DragEventArgs e)
    {
        if ((e.KeyState & 32) == 0 || !e.Data.GetDataPresent(DataFormats.FileDrop)) return null;
        string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
        if (files == null) return null;
        List<string> folders = new List<string>();
        foreach (string f in files) if (Directory.Exists(f)) folders.Add(f);
        return folders.Count == 0 ? null : folders;
    }

    DragDropEffects EffectFor(Block b, DragEventArgs e)
    {
        Block target = b.ActiveBlock;
        if (PortalFolders(e) != null)
            return (e.AllowedEffect & DragDropEffects.Link) != 0 ? DragDropEffects.Link
                 : (e.AllowedEffect & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : DragDropEffects.Move;
        if (e.Data.GetDataPresent(ItemFormat))
        {
            bool categoryOnly = !target.IsPortal && (dragSource == null || !dragSource.IsPortal);
            if (categoryOnly || dragSource == target) return DragDropEffects.Move;
        }
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return DragDropEffects.None;
        bool canCopy = (e.AllowedEffect & DragDropEffects.Copy) != 0, canMove = (e.AllowedEffect & DragDropEffects.Move) != 0;
        bool ctrl = (e.KeyState & 8) != 0;
        if (canCopy && (ctrl || !canMove)) return DragDropEffects.Copy;
        return canMove ? DragDropEffects.Move : DragDropEffects.None;
    }

    void Drop(Block b, DragEventArgs e)
    {
        b.Highlight = false;
        Block target = b.ActiveBlock;
        DragDropEffects effect = EffectFor(b, e);
        e.Effect = effect;
        if (effect == DragDropEffects.None) return;

        List<string> folders = PortalFolders(e);
        if (folders != null)
        {
            e.Effect = DragDropEffects.None;
            blocks[0].BeginInvoke(new MethodInvoker(delegate { foreach (string f in folders) addPortal(f); }));
            return;
        }

        string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
        string inner = e.Data.GetData(ItemFormat) as string;
        if (inner != null && dragSource == target) { e.Effect = DragDropEffects.None; return; }

        if (inner != null && !target.IsPortal && (dragSource == null || !dragSource.IsPortal))
        {
            if (files != null && files.Length > 0)
            {
                foreach (string f in files) store.Moved[f] = target.Id;
            }
            else
            {
                store.Moved[inner] = target.Id;
            }
        }
        else
        {
            if (files == null) return;
            string folder = target.IsPortal ? target.Current : FileActions.Desktops()[0];
            foreach (string file in files)
            {
                string imported = FileActions.Import(file, folder, effect == DragDropEffects.Copy, !target.IsPortal);
                if (imported == null) continue;
                if (!target.IsPortal) store.Moved[imported] = target.Id;
                else if (effect == DragDropEffects.Move && !Block.Same(file, imported)) store.Moved.Remove(file);
            }
            if (effect == DragDropEffects.Move) e.Effect = DragDropEffects.None;
        }
        store.SaveMoved();
        blocks[0].BeginInvoke(new MethodInvoker(fill));
    }

    static List<string> DragPaths(ListView v, ListViewItem primary)
    {
        List<string> list = new List<string>();
        foreach (ListViewItem item in v.SelectedItems)
            if (item != primary) list.Add((string)item.Tag);
        list.Insert(0, (string)primary.Tag);
        return list;
    }

    public void Wire(Block b, Action<Block, string> go)
    {
        ListView v = b.List;
        v.MouseDoubleClick += delegate(object s, MouseEventArgs e)
        {
            ListViewItem item = v.GetItemAt(e.X, e.Y);
            Block cur = b.ActiveBlock;
            if (e.Button == MouseButtons.Left && item != null)
            {
                string path = (string)item.Tag;
                if (cur.IsPortal && Directory.Exists(path)) b.BeginInvoke(new MethodInvoker(delegate { go(cur, path); }));
                else FileActions.Open(path);
            }
        };
        v.KeyDown += delegate(object s, KeyEventArgs e)
        {
            Block cur = b.ActiveBlock;
            if (e.KeyCode == Keys.Enter && v.SelectedItems.Count > 0)
            {
                string path = (string)v.SelectedItems[0].Tag;
                if (cur.IsPortal && Directory.Exists(path)) b.BeginInvoke(new MethodInvoker(delegate { go(cur, path); }));
                else FileActions.Open(path);
            }
        };
        v.MouseUp += delegate(object s, MouseEventArgs e)
        {
            ListViewItem item = v.GetItemAt(e.X, e.Y);
            if (e.Button != MouseButtons.Right || item == null) return;
            string path = (string)item.Tag;
            DarkMenu m = new DarkMenu(theme);
            m.Items.Add("Открыть", null, delegate { FileActions.Run(path, ""); });
            if (FileActions.CanElevate(path))
                m.Items.Add("Запуск от имени администратора", null, delegate { FileActions.Run(path, "", true); });
            if (!path.StartsWith("shell:"))
            {
                m.Items.Add("Показать в проводнике", null, delegate { FileActions.Run("explorer.exe", "/select,\"" + path + "\""); });
                m.Items.Add("Переименовать", null, delegate { rename(path); });
                m.Items.Add("Удалить в корзину", null, delegate { recycle(path); });
            }
            showMenu(m, v.PointToScreen(e.Location));
        };
        v.ItemDrag += delegate(object s, ItemDragEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            List<string> dragged = DragPaths(v, (ListViewItem)e.Item);
            DataObject data = new DataObject();
            data.SetData(ItemFormat, dragged[0]);
            List<string> files = new List<string>();
            foreach (string p in dragged) if (!p.StartsWith("shell:")) files.Add(p);
            if (files.Count > 0) data.SetData(DataFormats.FileDrop, files.ToArray());
            dragSource = b.ActiveBlock;
            try { v.DoDragDrop(data, DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link); }
            finally { dragSource = null; }
        };
        foreach (Control c in new Control[] { b, v })
        {
            c.AllowDrop = true;
            c.DragEnter += delegate(object s, DragEventArgs e) { e.Effect = EffectFor(b, e); b.Highlight = e.Effect != DragDropEffects.None; };
            c.DragOver += delegate(object s, DragEventArgs e) { e.Effect = EffectFor(b, e); };
            c.DragLeave += delegate { b.Highlight = false; };
            c.DragDrop += delegate(object s, DragEventArgs e) { Drop(b, e); };
        }
    }
}
