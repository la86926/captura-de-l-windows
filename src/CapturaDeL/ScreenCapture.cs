using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using SD = System.Drawing;
using WF = System.Windows.Forms;

namespace CapturaDeL
{
    /// <summary>Una pantalla: límites en píxeles físicos y su escala (100 %, 125 %, 150 %…).</summary>
    public class ScreenInfo
    {
        public WF.Screen Screen;
        public SD.Rectangle Bounds;      // píxeles físicos (coordenadas del escritorio virtual)
        public SD.Rectangle WorkArea;
        public double Scale = 1;
        public bool Primary;
        public string Id => Screen?.DeviceName ?? "";
    }

    public static class ScreenCapture
    {
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Native.POINT pt, uint dwFlags);

        [StructLayout(LayoutKind.Sequential)]
        struct CURSORINFO { public int cbSize; public int flags; public IntPtr hCursor; public Native.POINT ptScreenPos; }
        [StructLayout(LayoutKind.Sequential)]
        struct ICONINFO { public bool fIcon; public int xHotspot; public int yHotspot; public IntPtr hbmMask; public IntPtr hbmColor; }
        [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CURSORINFO pci);
        [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO piconinfo);
        [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr hdc, int x, int y, IntPtr hIcon, int cx, int cy, int step, IntPtr brush, int flags);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr hdc, int x, int y, int cx, int cy, IntPtr hdcSrc, int x1, int y1, uint rop);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        const uint SRCCOPY = 0x00CC0020, CAPTUREBLT = 0x40000000;

        public static List<ScreenInfo> Monitors()
        {
            var list = new List<ScreenInfo>();
            foreach (var s in WF.Screen.AllScreens)
            {
                var m = new ScreenInfo { Screen = s, Bounds = s.Bounds, WorkArea = s.WorkingArea, Primary = s.Primary };
                try
                {
                    var c = new Native.POINT { X = s.Bounds.X + s.Bounds.Width / 2, Y = s.Bounds.Y + s.Bounds.Height / 2 };
                    var h = MonitorFromPoint(c, 2);
                    if (GetDpiForMonitor(h, 0, out uint dx, out _) == 0 && dx > 0) m.Scale = dx / 96.0;
                }
                catch { }
                list.Add(m);
            }
            return list;
        }

        public static ScreenInfo MonitorAt(SD.Point p)
        {
            var all = Monitors();
            return all.FirstOrDefault(m => m.Bounds.Contains(p)) ?? all.FirstOrDefault(m => m.Primary) ?? all[0];
        }

        public static ScreenInfo CursorMonitor() => MonitorAt(Native.CursorPhysical());

        public static SD.Rectangle VirtualBounds()
        {
            var all = Monitors();
            var r = all[0].Bounds;
            foreach (var m in all) r = SD.Rectangle.Union(r, m.Bounds);
            return r;
        }

        /// <summary>Captura un rectángulo de la pantalla (píxeles físicos).</summary>
        public static BitmapSource Capture(SD.Rectangle r, bool cursor = false)
        {
            if (r.Width <= 0 || r.Height <= 0) return null;
            using var bmp = new SD.Bitmap(r.Width, r.Height, SD.Imaging.PixelFormat.Format32bppArgb);
            using (var g = SD.Graphics.FromImage(bmp))
            {
                // BitBlt con CAPTUREBLT (incluye ventanas con transparencia).
                IntPtr dst = g.GetHdc();
                IntPtr screenDc = GetDC(IntPtr.Zero);
                try { BitBlt(dst, 0, 0, r.Width, r.Height, screenDc, r.X, r.Y, SRCCOPY | CAPTUREBLT); }
                finally { ReleaseDC(IntPtr.Zero, screenDc); g.ReleaseHdc(dst); }
                if (cursor) DrawCursor(g, r.Location);
            }
            // CopyFromScreen deja el canal alfa en 0 en algunas tarjetas: se fuerza opaco.
            var src = Imaging.FromGdi(bmp);
            return ForceOpaque(src);
        }

        static BitmapSource ForceOpaque(BitmapSource src)
        {
            var px = Imaging.Pixels(src);
            bool any = false;
            for (int i = 3; i < px.Length; i += 4) if (px[i] != 255) { px[i] = 255; any = true; }
            return any ? Imaging.FromPixels(px, src.PixelWidth, src.PixelHeight) : src;
        }

        static void DrawCursor(SD.Graphics g, SD.Point origin)
        {
            try
            {
                var ci = new CURSORINFO { cbSize = Marshal.SizeOf(typeof(CURSORINFO)) };
                if (!GetCursorInfo(ref ci) || ci.flags != 1) return;
                int hx = 0, hy = 0;
                if (GetIconInfo(ci.hCursor, out var ii))
                {
                    hx = ii.xHotspot; hy = ii.yHotspot;
                    if (ii.hbmMask != IntPtr.Zero) DeleteObject(ii.hbmMask);
                    if (ii.hbmColor != IntPtr.Zero) DeleteObject(ii.hbmColor);
                }
                var hdc = g.GetHdc();
                DrawIconEx(hdc, ci.ptScreenPos.X - origin.X - hx, ci.ptScreenPos.Y - origin.Y - hy, ci.hCursor, 0, 0, 0, IntPtr.Zero, 3);
                g.ReleaseHdc(hdc);
            }
            catch { }
        }

        /// <summary>Foto de cada pantalla (para congelar la pantalla al seleccionar).</summary>
        public static Dictionary<string, BitmapSource> FreezeAll(bool cursor)
        {
            var d = new Dictionary<string, BitmapSource>();
            foreach (var m in Monitors())
            {
                try { d[m.Id] = Capture(m.Bounds, cursor); } catch { }
            }
            return d;
        }

        /// <summary>Captura una ventana con PrintWindow (aunque esté tapada).</summary>
        public static BitmapSource CaptureWindow(IntPtr hwnd)
        {
            try
            {
                Native.GetWindowRect(hwnd, out var wr);
                if (wr.Width <= 0 || wr.Height <= 0) return null;
                using var bmp = new SD.Bitmap(wr.Width, wr.Height, SD.Imaging.PixelFormat.Format32bppArgb);
                using (var g = SD.Graphics.FromImage(bmp))
                {
                    var hdc = g.GetHdc();
                    bool ok = Native.PrintWindow(hwnd, hdc, Native.PW_RENDERFULLCONTENT);
                    g.ReleaseHdc(hdc);
                    if (!ok) return null;
                }
                var full = ForceOpaque(Imaging.FromGdi(bmp));
                // Recorta la sombra invisible de Windows 10/11.
                var vis = Native.VisibleRect(hwnd);
                var crop = new System.Windows.Int32Rect(vis.Left - wr.Left, vis.Top - wr.Top, vis.Width, vis.Height);
                var img = Imaging.Crop(full, crop);
                return Imaging.IsBlank(img) ? null : img;
            }
            catch { return null; }
        }
    }

    /// <summary>Ocultar o mostrar los íconos del escritorio.</summary>
    public static class DesktopIcons
    {
        static IntPtr DefView()
        {
            IntPtr progman = Native.FindWindow("Progman", null);
            IntPtr view = Native.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (view != IntPtr.Zero) return view;
            IntPtr worker = IntPtr.Zero;
            while ((worker = Native.FindWindowEx(IntPtr.Zero, worker, "WorkerW", null)) != IntPtr.Zero)
            {
                view = Native.FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (view != IntPtr.Zero) return view;
            }
            return IntPtr.Zero;
        }

        public static bool Visible
        {
            get
            {
                var view = DefView();
                if (view == IntPtr.Zero) return true;
                var list = Native.FindWindowEx(view, IntPtr.Zero, "SysListView32", null);
                return list == IntPtr.Zero || Native.IsWindowVisible(list);
            }
        }

        public static void Toggle()
        {
            var view = DefView();
            if (view != IntPtr.Zero) Native.SendMessage(view, Native.WM_COMMAND, new IntPtr(0x7402), IntPtr.Zero);
        }

        public static void SetVisible(bool v)
        {
            if (Visible != v) Toggle();
        }
    }
}
