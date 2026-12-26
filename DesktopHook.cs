using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class DesktopHook : IDisposable
{
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point pt);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr hWnd);
    [DllImport("user32.dll")] static extern uint GetDoubleClickTime();
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);

    readonly List<Block> blocks;
    readonly Action onDesktopDoubleClick;
    readonly Action<Point> onDesktopRightClick;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly Dictionary<Block, long> leaveAt = new Dictionary<Block, long>();
    readonly Dictionary<Block, int> targetHeight = new Dictionary<Block, int>();
    long lastClickTick;
    Point lastClickPt;
    Point downPt;
    Point rightDownPt;
    bool downOnDesktop;
    bool rightDownOnDesktop;
    bool prevLeftDown;
    bool prevRightDown;
    bool menuOpen;

    public bool MenuOpen
    {
        get { return menuOpen; }
        set { menuOpen = value; }
    }

    public DesktopHook(List<Block> blocks, Action onDesktopDoubleClick, Action<Point> onDesktopRightClick)
    {
        this.blocks = blocks;
        this.onDesktopDoubleClick = onDesktopDoubleClick;
        this.onDesktopRightClick = onDesktopRightClick;
        timer.Interval = 25;
        timer.Tick += delegate { Tick(); };
        timer.Start();
    }

    static bool IsDesktopSurface(Point pt)
    {
        IntPtr under = WindowFromPoint(pt);
        if (under == IntPtr.Zero) return false;
        IntPtr desktop = Native.DesktopIcons();
        if (under == desktop) return true;
        IntPtr view = desktop != IntPtr.Zero ? GetParent(desktop) : IntPtr.Zero;
        if (view != IntPtr.Zero && (under == view || under == GetParent(view))) return true;
        IntPtr progman = Native.FindWindow("Progman", null);
        return progman != IntPtr.Zero && under == progman;
    }

    void CheckDesktopMouse(Point cursor, bool leftDown, bool rightDown, long now)
    {
        if (leftDown && !prevLeftDown)
        {
            downPt = cursor;
            downOnDesktop = IsDesktopSurface(cursor);
            if (!downOnDesktop) lastClickTick = 0;
        }
        else if (!leftDown && prevLeftDown)
        {
            int dragX = Math.Abs(cursor.X - downPt.X);
            int dragY = Math.Abs(cursor.Y - downPt.Y);
            bool dragged = dragX > SystemInformation.DragSize.Width || dragY > SystemInformation.DragSize.Height;

            if (downOnDesktop && !dragged && IsDesktopSurface(cursor))
            {
                int dx = Math.Abs(cursor.X - lastClickPt.X);
                int dy = Math.Abs(cursor.Y - lastClickPt.Y);
                if (now - lastClickTick <= GetDoubleClickTime() && dx <= SystemInformation.DoubleClickSize.Width && dy <= SystemInformation.DoubleClickSize.Height)
                {
                    lastClickTick = 0;
                    onDesktopDoubleClick();
                }
                else
                {
                    lastClickTick = now;
                    lastClickPt = cursor;
                }
            }
            else
            {
                lastClickTick = 0;
            }
            downOnDesktop = false;
        }
        prevLeftDown = leftDown;

        if (rightDown && !prevRightDown)
        {
            rightDownPt = cursor;
            rightDownOnDesktop = IsDesktopSurface(cursor);
        }
        else if (!rightDown && prevRightDown)
        {
            int dragX = Math.Abs(cursor.X - rightDownPt.X);
            int dragY = Math.Abs(cursor.Y - rightDownPt.Y);
            bool dragged = dragX > SystemInformation.DragSize.Width || dragY > SystemInformation.DragSize.Height;
            if (rightDownOnDesktop && !dragged && IsDesktopSurface(cursor) && onDesktopRightClick != null)
                onDesktopRightClick(cursor);
            rightDownOnDesktop = false;
        }
        prevRightDown = rightDown;
    }

    void Tick()
    {
        Point cursor = Cursor.Position;
        long now = Environment.TickCount;
        bool leftDown = (GetAsyncKeyState(0x01) & 0x8000) != 0;
        bool rightDown = (GetAsyncKeyState(0x02) & 0x8000) != 0;
        CheckDesktopMouse(cursor, leftDown, rightDown, now);

        if (menuOpen) return;
        bool mouseDown = leftDown || rightDown || Control.MouseButtons != MouseButtons.None;

        for (int i = 0; i < blocks.Count; i++)
        {
            Block b = blocks[i];
            if (!b.Visible) continue;

            if (b.AutoRollup && !mouseDown)
            {
                if (b.Bounds.Contains(cursor))
                {
                    leaveAt.Remove(b);
                    int full = Math.Max(b.S(120), b.FullHeight);
                    if (b.Collapsed || b.Height < full)
                    {
                        if (b.Collapsed) b.SetCollapsed(false, true);
                        targetHeight[b] = full;
                    }
                }
                else if (!b.Collapsed || targetHeight.ContainsKey(b))
                {
                    long left;
                    if (!leaveAt.TryGetValue(b, out left))
                        leaveAt[b] = now;
                    else if (now - left >= 300)
                        targetHeight[b] = b.S(32);
                }
            }
            else if (!b.AutoRollup)
            {
                leaveAt.Remove(b);
                targetHeight.Remove(b);
            }

            int goal;
            if (targetHeight.TryGetValue(b, out goal))
            {
                int diff = goal - b.Height;
                if (Math.Abs(diff) <= 3)
                {
                    targetHeight.Remove(b);
                    if (goal <= b.S(32))
                    {
                        leaveAt.Remove(b);
                        b.SetCollapsed(true);
                    }
                    else
                    {
                        b.Height = goal;
                        b.Invalidate();
                    }
                }
                else
                {
                    int step = (int)Math.Round(diff * 0.42);
                    if (step == 0) step = diff > 0 ? 3 : -3;
                    b.Height += step;
                    b.Invalidate();
                }
            }
        }
    }

    public void Dispose()
    {
        timer.Stop();
        timer.Dispose();
    }
}
