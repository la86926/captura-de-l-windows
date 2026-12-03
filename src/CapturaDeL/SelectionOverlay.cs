using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SD = System.Drawing;

namespace CapturaDeL
{
    public enum SelectionMode { Area, Window, Ocr, Record, Scroll, Timer }
    public enum SelectionIntent { Standard, Copy, Pin, Edit, Ocr }

    public class SelectionResult
    {
        public bool Cancelled;
        public SD.Rectangle Rect;          // píxeles físicos (escritorio virtual)
        public ScreenInfo Screen;
        public BitmapSource Image;         // recorte de la pantalla congelada (si la había)
        public IntPtr WindowHandle;
        public bool IsWindow;
        public bool Fullscreen;
        public SelectionIntent Intent = SelectionIntent.Standard;
    }

    /// <summary>Selector de área / ventana sobre todas las pantallas.</summary>
    public static class SelectionOverlay
    {
        static readonly List<OverlayWindow> open = new List<OverlayWindow>();
        static Action<SelectionResult> callback;
        public static bool IsOpen => open.Count > 0;

        public static void Present(SelectionMode mode, Action<SelectionResult> done, bool startInWindowMode = false)
        {
            if (IsOpen) { CloseAll(); }
            callback = done;
            bool frozen = Settings.Current.FreezeScreen || mode == SelectionMode.Window;
            Dictionary<string, BitmapSource> shots = frozen ? ScreenCapture.FreezeAll(Settings.Current.ShowCursor) : new Dictionary<string, BitmapSource>();
            var wins = Native.TopWindows((uint)Environment.ProcessId);
            foreach (var m in ScreenCapture.Monitors())
            {
                shots.TryGetValue(m.Id, out var img);
                var w = new OverlayWindow(m, img, mode, wins, startInWindowMode || mode == SelectionMode.Window);
                open.Add(w);
                w.Show();
            }
            var cur = ScreenCapture.CursorMonitor();
            var target = open.FirstOrDefault(o => o.Monitor.Id == cur.Id) ?? open.FirstOrDefault();
            target?.Activate();
            target?.Focus();
            Mouse.OverrideCursor = Cursors.Cross;
        }

        internal static void Finish(SelectionResult r)
        {
            var cb = callback;
            callback = null;
            CloseAll();
            Mouse.OverrideCursor = null;
            if (cb == null) return;
            if (r.Image == null && !r.Cancelled)
            {
                // Pantalla en vivo: se espera a que el selector desaparezca antes de capturar.
                var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
                t.Tick += (s, e) => { t.Stop(); cb(r); };
                t.Start();
            }
            else cb(r);
        }

        internal static void CloseAll()
        {
            foreach (var w in open.ToList()) { try { w.Close(); } catch { } }
            open.Clear();
            Mouse.OverrideCursor = null;
        }

        internal static void ClearOthers(OverlayWindow except)
        {
            foreach (var w in open) if (w != except) w.View.ClearSelection();
        }
    }

    internal class OverlayWindow : Window
    {
        public readonly ScreenInfo Monitor;
        public readonly SelectionView View;

        public OverlayWindow(ScreenInfo m, BitmapSource frozen, SelectionMode mode, List<(IntPtr hwnd, Native.RECT rect, string title)> wins, bool windowMode)
        {
            Monitor = m;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            AllowsTransparency = frozen == null;
            Background = frozen == null ? Theme.Brush(0x000000, 1) : Brushes.Black;
            Left = m.Bounds.X / m.Scale; Top = m.Bounds.Y / m.Scale;
            Width = m.Bounds.Width / m.Scale; Height = m.Bounds.Height / m.Scale;
            var grid = new Grid();
            if (frozen != null)
            {
                var img = new Image { Source = frozen, Stretch = Stretch.Fill };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
                grid.Children.Add(img);
            }
            View = new SelectionView(this, m, frozen, mode, wins, windowMode);
            grid.Children.Add(View);
            Content = grid;
            SourceInitialized += (s, e) =>
            {
                Win.ToolWindow(this);
                Win.Exclude(this);
                Win.PlaceTopmost(this, m.Bounds);
                // Las ventanitas flotantes de Zoom también se ponen «siempre encima» y se quedaban con el clic
                // en las esquinas: mientras se elige el área, el selector vuelve a ponerse encima de todo.
                var keepTop = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                keepTop.Tick += (s2, e2) =>
                {
                    if (!IsVisible) { keepTop.Stop(); return; }
                    Native.SetWindowPos(Win.Handle(this), Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                };
                keepTop.Start();
                Closed += (s2, e2) => keepTop.Stop();
            };
            KeyDown += (s, e) => View.Key(e);
            Deactivated += (s, e) => { };
        }
    }

    internal class SelectionView : FrameworkElement
    {
        readonly OverlayWindow host;
        readonly ScreenInfo mon;
        readonly BitmapSource frozen;
        readonly SelectionMode mode;
        readonly List<(IntPtr hwnd, Native.RECT rect, string title)> windows;
        bool windowMode;

        Rect? sel;                 // en DIPs de esta ventana
        Point? anchor;
        Point mouse = new Point(-1000, -1000);
        bool adjusting;
        string drag;               // null, "new", "move", o bordes "l","r","t","b","lt"...
        Point dragStart;
        Rect dragOrig;
        (IntPtr hwnd, Rect r)? hoverWindow;
        readonly Canvas bar;
        readonly Border barBorder;
        bool busy;

        double S => mon.Bounds.Width / Math.Max(1, host.ActualWidth > 0 ? host.ActualWidth : mon.Bounds.Width / mon.Scale);

        public SelectionView(OverlayWindow host, ScreenInfo m, BitmapSource frozen, SelectionMode mode, List<(IntPtr, Native.RECT, string)> wins, bool windowMode)
        {
            this.host = host; mon = m; this.frozen = frozen; this.mode = mode; windows = wins; this.windowMode = windowMode;
            Focusable = true;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
            bar = new Canvas { IsHitTestVisible = true };
            barBorder = new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(6),
                Effect = UI.Shadow(16, 0.25, 3),
                Visibility = Visibility.Collapsed,
            };
            bar.Children.Add(barBorder);
            AddVisualChild(bar);
            AddLogicalChild(bar);
            BuildBar();
        }

        protected override int VisualChildrenCount => 1;
        protected override Visual GetVisualChild(int index) => bar;
        protected override Size MeasureOverride(Size s) { bar.Measure(s); return s; }
        protected override Size ArrangeOverride(Size s) { bar.Arrange(new Rect(s)); return s; }

        // ---------- Barra de acciones ----------

        void BuildBar()
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            void Add(string icon, string title, Action a, bool primary = false)
            {
                var b = new Button { Style = Theme.Style(primary ? "Primary" : "Pill"), Margin = new Thickness(3, 0, 3, 0), Padding = new Thickness(10, 6, 10, 6) };
                var inner = new StackPanel { Orientation = Orientation.Horizontal };
                inner.Children.Add(Icons.Make(icon, 15, primary ? Brushes.White : Theme.TextMain));
                inner.Children.Add(new TextBlock { Text = title, Margin = new Thickness(6, 0, 0, 0), FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center });
                b.Content = inner;
                b.Click += (s, e) => a();
                sp.Children.Add(b);
            }
            Add("close", "Cancelar", Cancel);
            switch (mode)
            {
                case SelectionMode.Area:
                    Add("ocr", "Copiar texto", () => Confirm(SelectionIntent.Ocr));
                    Add("pin", "Fijar", () => Confirm(SelectionIntent.Pin));
                    Add("edit", "Anotar", () => Confirm(SelectionIntent.Edit));
                    Add("copy", "Copiar (Ctrl+C)", () => Confirm(SelectionIntent.Copy));
                    Add("check", "Capturar (Enter)", () => Confirm(SelectionIntent.Standard), true);
                    break;
                case SelectionMode.Ocr:
                    Add("check", "Copiar texto (Enter)", () => Confirm(SelectionIntent.Standard), true);
                    break;
                case SelectionMode.Scroll:
                    Add("check", "Empezar (Enter)", () => Confirm(SelectionIntent.Standard), true);
                    break;
                case SelectionMode.Record:
                    {
                        // Cuenta regresiva de 3 s: se apaga o se prende aquí y se recuerda.
                        bool on = Settings.Current.RecordCountdown;
                        var cd = new Button { Style = Theme.Style("Pill"), Margin = new Thickness(3, 0, 3, 0), Padding = new Thickness(10, 6, 10, 6), Background = on ? Theme.AccentSoft : null };
                        var inner = new StackPanel { Orientation = Orientation.Horizontal };
                        inner.Children.Add(Icons.Make("timer", 15, on ? Theme.Accent : Theme.TextSoft));
                        inner.Children.Add(new TextBlock { Text = on ? "Cuenta regresiva" : "Sin cuenta regresiva", Margin = new Thickness(6, 0, 0, 0), FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, Foreground = on ? Theme.Accent : Theme.TextSoft });
                        cd.Content = inner;
                        cd.Click += (s, e) => { Settings.Current.RecordCountdown = !Settings.Current.RecordCountdown; Settings.Save(); BuildBar(); PlaceBar(); };
                        sp.Children.Add(cd);
                        Add("record", "Grabar (Enter)", () => Confirm(SelectionIntent.Standard), true);
                        break;
                    }
                default:
                    Add("check", "Listo (Enter)", () => Confirm(SelectionIntent.Standard), true);
                    break;
            }
            barBorder.Child = sp;
        }

        void PlaceBar()
        {
            if (!adjusting || sel == null) { barBorder.Visibility = Visibility.Collapsed; return; }
            barBorder.Visibility = Visibility.Visible;
            barBorder.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var s = barBorder.DesiredSize;
            var r = sel.Value;
            double x = r.X + (r.Width - s.Width) / 2;
            double y = r.Bottom + 10;
            if (y + s.Height > ActualHeight - 8) y = r.Top - s.Height - 10;
            if (y < 8) y = r.Bottom - s.Height - 10;
            x = Math.Max(8, Math.Min(ActualWidth - s.Width - 8, x));
            Canvas.SetLeft(barBorder, x);
            Canvas.SetTop(barBorder, y);
        }

        // ---------- Ratón ----------

        protected override void OnMouseMove(MouseEventArgs e)
        {
            mouse = e.GetPosition(this);
            if (drag != null && e.LeftButton == MouseButtonState.Pressed)
            {
                if (drag == "new" && anchor.HasValue)
                {
                    var a = anchor.Value;
                    sel = new Rect(new Point(Math.Min(a.X, mouse.X), Math.Min(a.Y, mouse.Y)), new Point(Math.Max(a.X, mouse.X), Math.Max(a.Y, mouse.Y)));
                }
                else if (drag == "move")
                {
                    var r = dragOrig;
                    r.X = Math.Max(0, Math.Min(ActualWidth - r.Width, r.X + mouse.X - dragStart.X));
                    r.Y = Math.Max(0, Math.Min(ActualHeight - r.Height, r.Y + mouse.Y - dragStart.Y));
                    sel = r;
                }
                else
                {
                    double l = dragOrig.Left, t = dragOrig.Top, rr = dragOrig.Right, b = dragOrig.Bottom;
                    double dx = mouse.X - dragStart.X, dy = mouse.Y - dragStart.Y;
                    if (drag.Contains('l')) l += dx;
                    if (drag.Contains('r')) rr += dx;
                    if (drag.Contains('t')) t += dy;
                    if (drag.Contains('b')) b += dy;
                    sel = new Rect(new Point(Math.Min(l, rr), Math.Min(t, b)), new Point(Math.Max(l, rr), Math.Max(t, b)));
                }
            }
            else if (windowMode && !adjusting)
            {
                hoverWindow = WindowAt(mouse);
            }
            UpdateCursor();
            InvalidateVisual();
        }

        void UpdateCursor()
        {
            if (adjusting && sel != null && drag == null)
            {
                string h = HandleAt(mouse);
                Mouse.OverrideCursor = h switch
                {
                    "l" or "r" => Cursors.SizeWE,
                    "t" or "b" => Cursors.SizeNS,
                    "lt" or "rb" => Cursors.SizeNWSE,
                    "rt" or "lb" => Cursors.SizeNESW,
                    "move" => Cursors.SizeAll,
                    _ => Cursors.Cross,
                };
            }
            else if (drag == null) Mouse.OverrideCursor = windowMode ? Cursors.Hand : Cursors.Cross;
        }

        string HandleAt(Point p)
        {
            if (sel == null) return null;
            var r = sel.Value;
            double tol = 8;
            bool nl = Math.Abs(p.X - r.Left) <= tol, nr = Math.Abs(p.X - r.Right) <= tol;
            bool nt = Math.Abs(p.Y - r.Top) <= tol, nb = Math.Abs(p.Y - r.Bottom) <= tol;
            bool inX = p.X >= r.Left - tol && p.X <= r.Right + tol, inY = p.Y >= r.Top - tol && p.Y <= r.Bottom + tol;
            if (nl && nt) return "lt"; if (nr && nt) return "rt"; if (nl && nb) return "lb"; if (nr && nb) return "rb";
            if (nl && inY) return "l"; if (nr && inY) return "r"; if (nt && inX) return "t"; if (nb && inX) return "b";
            if (r.Contains(p)) return "move";
            return null;
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Focus();
            SelectionOverlay.ClearOthers(host);
            mouse = e.GetPosition(this);
            if (e.ClickCount == 2 && adjusting && sel != null && sel.Value.Contains(mouse)) { Confirm(SelectionIntent.Standard); return; }
            if (windowMode && !adjusting)
            {
                var w = WindowAt(mouse);
                if (w != null) { ConfirmWindow(w.Value.hwnd, w.Value.r); return; }
                return;
            }
            string h = adjusting ? HandleAt(mouse) : null;
            if (h != null)
            {
                drag = h;
                dragStart = mouse;
                dragOrig = sel.Value;
            }
            else
            {
                adjusting = false;
                drag = "new";
                anchor = mouse;
                sel = new Rect(mouse, mouse);
            }
            CaptureMouse();
            PlaceBar();
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            ReleaseMouseCapture();
            if (drag == "new")
            {
                drag = null;
                if (sel == null || sel.Value.Width < 4 || sel.Value.Height < 4)
                {
                    // Clic sin arrastrar: pantalla completa de esta pantalla.
                    sel = new Rect(0, 0, ActualWidth, ActualHeight);
                    if (mode == SelectionMode.Area || mode == SelectionMode.Timer || mode == SelectionMode.Record || mode == SelectionMode.Scroll || mode == SelectionMode.Ocr)
                    {
                        if (mode == SelectionMode.Record || mode == SelectionMode.Scroll) { adjusting = true; PlaceBar(); InvalidateVisual(); return; }
                        Confirm(SelectionIntent.Standard, fullscreen: true);
                        return;
                    }
                }
                bool adjust = mode == SelectionMode.Record || mode == SelectionMode.Scroll || (Settings.Current.AdjustSelection && mode == SelectionMode.Area);
                if (adjust) { adjusting = true; PlaceBar(); InvalidateVisual(); }
                else Confirm(SelectionIntent.Standard);
                return;
            }
            drag = null;
            PlaceBar();
            InvalidateVisual();
        }

        protected override void OnMouseRightButtonDown(MouseButtonEventArgs e) => Cancel();

        (IntPtr hwnd, Rect r)? WindowAt(Point p)
        {
            double s = S;
            int px = mon.Bounds.X + (int)(p.X * s), py = mon.Bounds.Y + (int)(p.Y * s);
            foreach (var w in windows)
            {
                if (px >= w.rect.Left && px < w.rect.Right && py >= w.rect.Top && py < w.rect.Bottom)
                {
                    var r = new Rect((w.rect.Left - mon.Bounds.X) / s, (w.rect.Top - mon.Bounds.Y) / s, w.rect.Width / s, w.rect.Height / s);
                    return (w.hwnd, r);
                }
            }
            return null;
        }

        // ---------- Teclado ----------

        public void Key(KeyEventArgs e)
        {
            var mods = Keyboard.Modifiers;
            switch (e.Key)
            {
                case System.Windows.Input.Key.Escape: Cancel(); e.Handled = true; return;
                case System.Windows.Input.Key.Enter:
                    if (sel != null) Confirm(SelectionIntent.Standard);
                    else { sel = new Rect(0, 0, ActualWidth, ActualHeight); Confirm(SelectionIntent.Standard, fullscreen: true); }
                    e.Handled = true; return;
                case System.Windows.Input.Key.Space:
                    if (drag == null && !adjusting && mode != SelectionMode.Record && mode != SelectionMode.Scroll)
                    {
                        windowMode = !windowMode;
                        hoverWindow = windowMode ? WindowAt(mouse) : null;
                        UpdateCursor();
                        InvalidateVisual();
                    }
                    e.Handled = true; return;
                case System.Windows.Input.Key.C:
                    if ((mods & ModifierKeys.Control) != 0 && adjusting && mode == SelectionMode.Area) { Confirm(SelectionIntent.Copy); e.Handled = true; }
                    return;
            }
            if (adjusting && sel != null)
            {
                double step = (mods & ModifierKeys.Shift) != 0 ? 10 : 1;
                bool resize = (mods & ModifierKeys.Alt) != 0 || e.SystemKey == System.Windows.Input.Key.Left || e.SystemKey == System.Windows.Input.Key.Right || e.SystemKey == System.Windows.Input.Key.Up || e.SystemKey == System.Windows.Input.Key.Down;
                var k = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
                double dx = 0, dy = 0;
                if (k == System.Windows.Input.Key.Left) dx = -step;
                else if (k == System.Windows.Input.Key.Right) dx = step;
                else if (k == System.Windows.Input.Key.Up) dy = -step;
                else if (k == System.Windows.Input.Key.Down) dy = step;
                else return;
                var r = sel.Value;
                if (resize) { r.Width = Math.Max(5, r.Width + dx); r.Height = Math.Max(5, r.Height + dy); }
                else { r.X += dx; r.Y += dy; }
                sel = Rect.Intersect(r, new Rect(0, 0, ActualWidth, ActualHeight));
                PlaceBar();
                InvalidateVisual();
                e.Handled = true;
            }
        }

        public void ClearSelection()
        {
            sel = null; adjusting = false; drag = null; hoverWindow = null;
            PlaceBar();
            InvalidateVisual();
        }

        // ---------- Resultado ----------

        void Cancel()
        {
            if (busy) return;
            busy = true;
            SelectionOverlay.Finish(new SelectionResult { Cancelled = true });
        }

        SD.Rectangle ToPhysical(Rect r)
        {
            double s = S;
            int x = (int)Math.Round(r.X * s), y = (int)Math.Round(r.Y * s);
            int w = (int)Math.Round(r.Width * s), h = (int)Math.Round(r.Height * s);
            x = Math.Max(0, Math.Min(mon.Bounds.Width - 1, x));
            y = Math.Max(0, Math.Min(mon.Bounds.Height - 1, y));
            w = Math.Max(1, Math.Min(mon.Bounds.Width - x, w));
            h = Math.Max(1, Math.Min(mon.Bounds.Height - y, h));
            return new SD.Rectangle(mon.Bounds.X + x, mon.Bounds.Y + y, w, h);
        }

        void Confirm(SelectionIntent intent, bool fullscreen = false)
        {
            if (busy || sel == null) return;
            busy = true;
            var phys = ToPhysical(sel.Value);
            BitmapSource img = null;
            if (frozen != null)
                img = Imaging.Crop(frozen, new Int32Rect(phys.X - mon.Bounds.X, phys.Y - mon.Bounds.Y, phys.Width, phys.Height));
            if (mode == SelectionMode.Area || mode == SelectionMode.Timer)
                Settings.Current.LastArea = $"{phys.X},{phys.Y},{phys.Width},{phys.Height}";
            SelectionOverlay.Finish(new SelectionResult { Rect = phys, Screen = mon, Image = img, Intent = intent, Fullscreen = fullscreen });
        }

        void ConfirmWindow(IntPtr hwnd, Rect r)
        {
            if (busy) return;
            busy = true;
            var phys = ToPhysical(r);
            BitmapSource img = null;
            if (frozen != null)
            {
                // La ventana completa aunque salga de esta pantalla: se toma de la captura de la ventana si se puede.
                img = ScreenCapture.CaptureWindow(hwnd);
                if (img == null) img = Imaging.Crop(frozen, new Int32Rect(phys.X - mon.Bounds.X, phys.Y - mon.Bounds.Y, phys.Width, phys.Height));
            }
            SelectionOverlay.Finish(new SelectionResult { Rect = phys, Screen = mon, Image = img, IsWindow = true, WindowHandle = hwnd });
        }

        // ---------- Dibujo ----------

        static readonly Brush Dim = Theme.Brush(0x000000, 90);
        static readonly Brush DimLight = Theme.Brush(0x000000, 50);
        static readonly Pen SelPen = new Pen(Brushes.White, 1.2);
        static readonly Pen SelOuter = new Pen(Theme.Brush(0x000000, 90), 3);
        static readonly Pen Cross = new Pen(Theme.Brush(0xFFFFFF, 150), 1) { DashStyle = new DashStyle(new double[] { 4, 4 }, 0) };
        static readonly Brush WinFill = Theme.Brush(0x6A6FE6, 50);
        static readonly Pen WinPen = new Pen(Theme.Accent, 2.5);

        protected override void OnRender(DrawingContext dc)
        {
            var full = new Rect(0, 0, ActualWidth, ActualHeight);
            if (windowMode && !adjusting)
            {
                if (hoverWindow != null)
                {
                    var r = hoverWindow.Value.r;
                    var g = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(full), new RectangleGeometry(r));
                    dc.DrawGeometry(DimLight, null, g);
                    dc.DrawRectangle(WinFill, WinPen, r);
                    Label(dc, $"{(int)(r.Width * S)} × {(int)(r.Height * S)}", new Point(r.X + 6, r.Y + 6));
                }
                else dc.DrawRectangle(DimLight, null, full);
                return;
            }
            if (sel != null && sel.Value.Width > 0 && sel.Value.Height > 0)
            {
                var r = sel.Value;
                var g = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(full), new RectangleGeometry(r));
                dc.DrawGeometry(Dim, null, g);
                dc.DrawRectangle(null, SelOuter, r);
                dc.DrawRectangle(null, SelPen, r);
                if (adjusting)
                {
                    foreach (var p in new[] { r.TopLeft, r.TopRight, r.BottomLeft, r.BottomRight,
                        new Point(r.X + r.Width / 2, r.Y), new Point(r.X + r.Width / 2, r.Bottom), new Point(r.X, r.Y + r.Height / 2), new Point(r.Right, r.Y + r.Height / 2) })
                    {
                        dc.DrawEllipse(Brushes.White, new Pen(Theme.Brush(0x000000, 70), 1), p, 4.5, 4.5);
                    }
                }
                string size = $"{(int)Math.Round(r.Width * S)} × {(int)Math.Round(r.Height * S)}";
                var lp = new Point(r.X, r.Y - 26);
                if (lp.Y < 4) lp = new Point(r.X + 6, r.Y + 6);
                Label(dc, size, lp);
            }
            else
            {
                dc.DrawRectangle(DimLight, null, full);
                // Sin texto de ayuda arriba: la pantalla queda limpia al capturar (igual que en Mac).
            }
            bool inside = mouse.X >= 0 && mouse.Y >= 0 && mouse.X <= ActualWidth && mouse.Y <= ActualHeight;
            if (inside && drag != "move" && !(adjusting && drag == null))
            {
                if (Settings.Current.ShowCrosshair)
                {
                    dc.DrawLine(Cross, new Point(0, mouse.Y), new Point(ActualWidth, mouse.Y));
                    dc.DrawLine(Cross, new Point(mouse.X, 0), new Point(mouse.X, ActualHeight));
                }
                if (Settings.Current.ShowMagnifier && frozen != null) Loupe(dc);
            }
        }

        string Hint()
        {
            if (windowMode) return "Clic en una ventana  ·  Espacio: área  ·  Esc: cancelar";
            return mode switch
            {
                SelectionMode.Area => "Arrastra para elegir  ·  Espacio: ventana  ·  Clic: pantalla completa",
                SelectionMode.Ocr => "Selecciona el texto  ·  Espacio: ventana",
                SelectionMode.Record => "Arrastra el área a grabar  ·  Clic: pantalla completa",
                SelectionMode.Timer => "Elige el área  ·  Clic: pantalla completa",
                _ => "",
            };
        }

        FormattedText Text(string s, double size, Brush b)
            => new FormattedText(s, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(Theme.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), size, b, VisualTreeHelper.GetDpi(this).PixelsPerDip);

        void Label(DrawingContext dc, string s, Point p)
        {
            var ft = Text(s, 12, Brushes.White);
            dc.DrawRoundedRectangle(Theme.Brush(0x000000, 170), null, new Rect(p.X, p.Y, ft.Width + 14, ft.Height + 6), 6, 6);
            dc.DrawText(ft, new Point(p.X + 7, p.Y + 3));
        }

        void Loupe(DrawingContext dc)
        {
            double s = S;
            double px = Math.Floor(mouse.X * s), py = Math.Floor(mouse.Y * s);
            const int cells = 15;
            double d = 120;
            var center = new Point(mouse.X + 24 + d / 2, mouse.Y + 24 + d / 2);
            if (center.X + d / 2 > ActualWidth) center.X = mouse.X - 24 - d / 2;
            if (center.Y + d / 2 + 26 > ActualHeight) center.Y = mouse.Y - 24 - d / 2;
            var area = new Rect(center.X - d / 2, center.Y - d / 2, d, d);
            var brush = new ImageBrush(frozen)
            {
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(px - cells / 2, py - cells / 2, cells, cells),
                Stretch = Stretch.Fill,
            };
            RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.NearestNeighbor);
            dc.PushClip(new EllipseGeometry(center, d / 2, d / 2));
            dc.DrawRectangle(Brushes.Black, null, area);
            dc.DrawRectangle(brush, null, area);
            double cell = d / cells;
            var grid = new Pen(Theme.Brush(0xFFFFFF, 40), 0.5);
            for (int i = 1; i < cells; i++)
            {
                dc.DrawLine(grid, new Point(area.X + i * cell, area.Y), new Point(area.X + i * cell, area.Bottom));
                dc.DrawLine(grid, new Point(area.X, area.Y + i * cell), new Point(area.Right, area.Y + i * cell));
            }
            dc.DrawRectangle(null, new Pen(Brushes.White, 1.5), new Rect(area.X + cells / 2 * cell, area.Y + cells / 2 * cell, cell, cell));
            dc.Pop();
            dc.DrawEllipse(null, new Pen(Brushes.White, 3), center, d / 2, d / 2);
            dc.DrawEllipse(null, new Pen(Theme.Brush(0x000000, 60), 1), center, d / 2 + 1.5, d / 2 + 1.5);
            Label(dc, $"{(int)px}, {(int)py}", new Point(center.X - 30, area.Bottom + 6));
        }
    }
}
