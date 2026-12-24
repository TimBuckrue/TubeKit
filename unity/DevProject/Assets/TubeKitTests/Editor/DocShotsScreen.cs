// The screen as Windows has it, for DocShots: a grab of physical pixels through GDI (BitBlt from the desktop), the
// working area (the screen less the taskbar), and the outer frame of the window in front. Windows only, editor only.
// UnityEditorInternal.InternalEditorUtility.ReadScreenPixel is not used: it reads on the grid of GUI points, so at a UI
// scale above 100 percent a picture would come out at point resolution (DocShotsGeometry.cs says how that showed).
using System;
using System.Runtime.InteropServices;

namespace TubeKit.Unity.DevTests
{
    internal static class DocShotsScreen
    {
        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth, biHeight;
            public ushort biPlanes, biBitCount;
            public uint biCompression, biSizeImage;
            public int biXPelsPerMeter, biYPelsPerMeter;
            public uint biClrUsed, biClrImportant;
        }

        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, ref RECT rect, uint ini);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, System.Text.StringBuilder text, int max);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, int rop);
        [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr bmp, uint start, uint lines, [Out] byte[] bits, ref BITMAPINFOHEADER bmi, uint usage);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);

        const int SRCCOPY = 0x00CC0020, CAPTUREBLT = 0x40000000;

        /// <summary>the whole virtual screen, in physical pixels</summary>
        internal static PxRect Virtual() => new PxRect(GetSystemMetrics(76), GetSystemMetrics(77), GetSystemMetrics(78), GetSystemMetrics(79));

        /// <summary>the main screen's working area: the screen less the taskbar</summary>
        internal static PxRect WorkArea()
        {
            var r = new RECT();
            if (!SystemParametersInfo(0x30, 0, ref r, 0)) return new PxRect(0, 0, GetSystemMetrics(0), GetSystemMetrics(1));
            return new PxRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
        }

        /// <summary>
        /// the mouse pointer to the bottom right corner of the working area, beside the taskbar: a pointer resting on a
        /// window highlights the control under it, and the window's two grabs, 40 pixels apart, then differ there
        /// (level-first-levels-list's big button in the fourth trial)
        /// </summary>
        internal static void ParkCursor()
        {
            var a = WorkArea();
            try { SetCursorPos(a.X + a.W - 1, a.Y + a.H - 1); } catch (Exception) { }
        }

        /// <summary>the outer frame of the window in front, or an empty rect</summary>
        internal static PxRect Foreground()
        {
            var h = GetForegroundWindow();
            return h != IntPtr.Zero && GetWindowRect(h, out var r) ? new PxRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top) : new PxRect(0, 0, 0, 0);
        }

        /// <summary>
        /// whether the window in front belongs to this Unity: a window of another program in front (a game started on the
        /// desktop, a message) covers every editor window, and a grab then shows it
        /// </summary>
        internal static bool ForegroundIsOurs()
        {
            var h = GetForegroundWindow();
            if (h == IntPtr.Zero) return true;
            // a minimized window may keep the foreground, but it covers nothing: RETUBED minimized at -32000 stopped a shot
            if (IsIconic(h)) return true;
            GetWindowThreadProcessId(h, out uint pid);
            return pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        }

        /// <summary>the window in front: its title, its program, and its frame, for a note</summary>
        internal static string ForegroundWindow()
        {
            var h = GetForegroundWindow();
            if (h == IntPtr.Zero) return "none";
            var sb = new System.Text.StringBuilder(256);
            GetWindowText(h, sb, sb.Capacity);
            GetWindowThreadProcessId(h, out uint pid);
            string program;
            try { program = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName; } catch (Exception) { program = "process " + pid; }
            bool ours = pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            return $"\"{sb}\" of {program}{(ours ? " (this Unity)" : " (another program)")} at {Foreground()}";
        }

        /// <summary>the screen's pixels in a rect, BGRA, rows top-down. Null when Windows gives none</summary>
        internal static byte[] Grab(PxRect r)
        {
            if (r.Empty) return null;
            IntPtr screen = GetDC(IntPtr.Zero), mem = IntPtr.Zero, bmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                mem = CreateCompatibleDC(screen);
                bmp = CreateCompatibleBitmap(screen, r.W, r.H);
                old = SelectObject(mem, bmp);
                if (!BitBlt(mem, 0, 0, r.W, r.H, screen, r.X, r.Y, SRCCOPY | CAPTUREBLT)) return null;
                SelectObject(mem, old);
                old = IntPtr.Zero;
                var bmi = new BITMAPINFOHEADER { biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER)), biWidth = r.W, biHeight = -r.H, biPlanes = 1, biBitCount = 32 };
                var bits = new byte[r.W * r.H * 4];
                return GetDIBits(mem, bmp, 0, (uint)r.H, bits, ref bmi, 0) == r.H ? bits : null;
            }
            finally
            {
                if (old != IntPtr.Zero) SelectObject(mem, old);
                if (bmp != IntPtr.Zero) DeleteObject(bmp);
                if (mem != IntPtr.Zero) DeleteDC(mem);
                ReleaseDC(IntPtr.Zero, screen);
            }
        }
    }
}
