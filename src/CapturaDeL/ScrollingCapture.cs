using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using SD = System.Drawing;

namespace CapturaDeL
{
    /// <summary>Captura con desplazamiento: eliges un área, te desplazas (o activas Auto) y se une todo.</summary>
    public class ScrollingCapture
    {
        public static readonly ScrollingCapture Shared = new ScrollingCapture();
        public bool Active { get; private set; }

        SD.Rectangle rect;
        ScreenInfo screen;
        Stitcher stitcher;
        DispatcherTimer timer, autoTimer;
        bool busy, auto;
        int autoDir = 1;          // 1: hacia abajo, -1: hacia arriba
        Button downBtn, upBtn;
        DateTime startedAt;
        Window bar, frame;
        TextBlock pxLabel;
        CheckBox autoSwitch;
        readonly List<Window> hidden = new List<Window>();
        int wheelCarry;

        /// <summary>Velocidad del desplazamiento automático (unidades de rueda por segundo): lento, para poder parar cuando quieras.</summary>
        /// (Igual de lento en los dos modos: así nunca pierde el hilo al unir.)
        const int AutoWheelPerSecond = 180;
        /// <summary>Fotogramas seguidos sin cambio mientras el automático baja de verdad (puntero dentro): al llegar a 8, terminó la página.</summary>
        int stillWhileAuto;

        /// <summary>Captura larga automática: baja sola hasta el final y se guarda (PNG y PDF) sin preguntar.</summary>
        bool autoSave, pendingAutoSave;

        public void Start(bool autoSave = false)
        {
            if (Active) return;
            pendingAutoSave = autoSave;
            if (autoSave)
            {
                // Captura larga automática: toda la pantalla donde está el puntero, sin elegir nada.
                var mon = ScreenCapture.MonitorAt(Native.CursorPhysical());
                if (mon != null) Begin(mon, mon.Bounds);
                return;
            }
            SelectionOverlay.Present(SelectionMode.Scroll, r =>
            {
                if (r.Cancelled || r.Rect.Width < 40 || r.Rect.Height < 40) return;
                Begin(r.Screen ?? ScreenCapture.MonitorAt(r.Rect.Location), r.Rect);
            });
        }

        bool PointerInside
        {
            get { var p = Native.CursorPhysical(); return rect.Contains(p); }
        }

        void Begin(ScreenInfo s, SD.Rectangle r)
        {
            stillWhileAuto = 0;
            screen = s; rect = r;
            stitcher = new Stitcher();
            Active = true;
            auto = false;
            startedAt = DateTime.Now;
            HideOurWindows();
            ShowFrame();
            ShowBar();
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            timer.Tick += (o, e) => Tick();
            timer.Start();
            autoTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
            autoTimer.Tick += (o, e) => AutoScroll();
            autoTimer.Start();
            // Enter termina, igual que «Listo».
            HotkeyManager.Shared.RegisterTemporary(0x0D, 0, () =>
            {
                if (Active && (DateTime.Now - startedAt).TotalSeconds > 0.6) Finish();
            });
            Tick();
            autoSave = pendingAutoSave;
            pendingAutoSave = false;
            if (autoSave)
            {
                // El puntero va al centro del área (ahí se desplaza) y empieza a bajar sola.
                Native.SetCursorPos(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
                var go = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
                go.Tick += (o, e) => { go.Stop(); if (Active && !auto) SetAuto(1); };
                go.Start();
            }
        }

        /// <summary>Esconde las ventanas de Captura de L (Ajustes, editor, fijadas…) que tapan el área.</summary>
        void HideOurWindows()
        {
            hidden.Clear();
            foreach (Window w in Application.Current.Windows)
            {
                if (!w.IsVisible || w == bar || w == frame) continue;
                Native.GetWindowRect(Win.Handle(w), out var wr);
                var wrect = new SD.Rectangle(wr.Left, wr.Top, wr.Width, wr.Height);
                if (!wrect.IntersectsWith(rect)) continue;
                if (w is QuickCard) continue;
                hidden.Add(w);
                w.Hide();
            }
        }

        void RestoreOurWindows()
        {
            foreach (var w in hidden)
            {
                try
                {
                    if (w is EditorWindow ew && ew.IsParked) continue;
                    w.Show();
                }
                catch { }
            }
            hidden.Clear();
        }

        void ShowFrame()
        {
            var f = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                Topmost = true, ShowInTaskbar = false, ShowActivated = false, ResizeMode = ResizeMode.NoResize,
            };
            var border = new Rectangle { Stroke = Theme.Accent, StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 4, 3 }, RadiusX = 3, RadiusY = 3 };
            f.Content = border;
            f.SourceInitialized += (o, e) => { Win.NoActivate(f); Win.ClickThrough(f, true); Win.Exclude(f); };
            f.Show();
            int pad = (int)(3 * screen.Scale);
            Win.PlaceTopmost(f, new SD.Rectangle(rect.X - pad, rect.Y - pad, rect.Width + pad * 2, rect.Height + pad * 2));
            frame = f;
        }

        void ShowBar()
        {
            var w = Win.Floating();
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = Icons.Make("scroll", 18, Theme.Accent, 2);
            icon.Margin = new Thickness(0, 0, 10, 0);
            sp.Children.Add(icon);
            pxLabel = UI.Text("0 px", 12.5, FontWeights.SemiBold, Theme.TextSoft);
            pxLabel.MinWidth = 64;
            sp.Children.Add(pxLabel);
            // Automático hacia abajo (↓) o hacia arriba (↑); otro clic lo detiene.
            downBtn = UI.Btn("↓", () => SetAuto(1));
            downBtn.Margin = new Thickness(8, 0, 0, 0);
            UI.Tip(downBtn, "Desplazar hacia abajo solo", true);
            sp.Children.Add(downBtn);
            upBtn = UI.Btn("↑", () => SetAuto(-1));
            upBtn.Margin = new Thickness(4, 0, 0, 0);
            UI.Tip(upBtn, "Desplazar hacia arriba solo", true);
            sp.Children.Add(upBtn);
            var cancel = UI.Btn("Cancelar", Cancel);
            cancel.Margin = new Thickness(12, 0, 0, 0);
            sp.Children.Add(cancel);
            var done = UI.Btn("Listo", Finish, "Primary");
            done.Margin = new Thickness(6, 0, 0, 0);
            UI.Tip(done, "Listo (Enter)");
            sp.Children.Add(done);
            w.Content = new Border
            {
                Background = Brushes.White, CornerRadius = new CornerRadius(22), Padding = new Thickness(14, 8, 10, 8), Margin = new Thickness(12),
                BorderBrush = Theme.Brush(0x000000, 26), BorderThickness = new Thickness(1), Effect = UI.Shadow(16, 0.22, 3), Child = sp,
            };
            w.SourceInitialized += (o, e) => { Win.NoActivate(w); Win.Exclude(w); };
            w.Show();
            var size = Win.PhysicalSize(w);
            var wa = screen.WorkArea;
            int gap = (int)(6 * screen.Scale);
            int x = rect.Right + gap, y = rect.Top;
            if (x + size.Width > wa.Right)
            {
                x = rect.X + (rect.Width - size.Width) / 2;
                y = rect.Bottom + gap;
                if (y + size.Height > wa.Bottom) y = rect.Top - size.Height - gap;
                if (y < wa.Top) y = rect.Bottom - size.Height - gap * 3;
            }
            x = Math.Max(wa.X + 4, Math.Min(wa.Right - size.Width - 4, x));
            Win.Move(w, x, y);
            bar = w;
        }

        void Tick()
        {
            if (!Active || busy) return;
            busy = true;
            var st = stitcher;
            var r = rect;
            Task.Run(() =>
            {
                try
                {
                    var img = ScreenCapture.Capture(r, false);
                    if (img == null) return (h: -1, still: 0, misses: 0);
                    var px = Imaging.Pixels(img);
                    int h = st.Add(px, img.PixelWidth, img.PixelHeight);
                    return (h, still: st.Still, misses: st.Misses);
                }
                catch { return (h: -1, still: 0, misses: 0); }
            }).ContinueWith(t =>
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    busy = false;
                    if (!Active || st != stitcher) return;
                    var (h, still, misses) = t.Result;
                    if (h >= 0)
                    {
                        pxLabel.Text = $"{h} px";
                        pxLabel.Foreground = misses >= 3 ? Theme.Brush(0xFF3B30) : Theme.TextSoft;
                    }
                    // Llegó al final de la página: el automático baja (puntero dentro) pero ya nada se mueve.
                    // Solo cuenta lo que pasa mientras baja de verdad (antes de entrar al área no termina nada).
                    if (auto && PointerInside) stillWhileAuto = still > 0 ? stillWhileAuto + 1 : 0;
                    else stillWhileAuto = 0;
                    if (stillWhileAuto >= 8) Finish();
                });
            });
        }

        void SetAuto(int dir)
        {
            if (auto && autoDir == dir) auto = false; else { auto = true; autoDir = dir; }
            stillWhileAuto = 0;
            wheelCarry = 0;
            if (downBtn != null) downBtn.Background = auto && autoDir > 0 ? Theme.AccentSoft : null;
            if (upBtn != null) upBtn.Background = auto && autoDir < 0 ? Theme.AccentSoft : null;
            if (downBtn != null && !(auto && autoDir > 0)) downBtn.ClearValue(Control.BackgroundProperty);
            if (upBtn != null && !(auto && autoDir < 0)) upBtn.ClearValue(Control.BackgroundProperty);
        }

        /// <summary>Desplazamiento automático suave y lento donde está el puntero (nunca lo mueve).
        /// Si sacas el puntero del área (por ejemplo hacia «Listo»), se pausa.</summary>
        void AutoScroll()
        {
            if (!Active || !auto || !PointerInside) { wheelCarry = 0; return; }
            wheelCarry += AutoWheelPerSecond * 33 / 1000;
            if (wheelCarry < 6) return;
            int step = wheelCarry;
            wheelCarry = 0;
            Native.Wheel(autoDir > 0 ? -step : step);
        }

        public void Finish()
        {
            if (!Active) return;
            var st = stitcher;
            var scale = screen?.Scale ?? 1;
            bool saveBoth = autoSave;
            Teardown();
            Task.Run(() =>
            {
                var px = st.Compose(out int w, out int h);
                return (px, w, h);
            }).ContinueWith(t =>
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    var (px, w, h) = t.Result;
                    if (px == null || h <= 0) { HUD.Toast("No se capturó nada", "close"); return; }
                    if (saveBoth) SaveLong(Imaging.FromPixels(px, w, h), scale);
                    else CaptureController.Deliver(Imaging.FromPixels(px, w, h), scale);
                });
            });
        }

        public void Cancel() => Teardown();

        /// <summary>Guarda la captura larga en tu carpeta: un PNG y un PDF.</summary>
        public static (string png, string pdf) SaveLong(System.Windows.Media.Imaging.BitmapSource img, double scale, bool quiet = false)
        {
            string png = null, pdf = null;
            try
            {
                if (!quiet) { Sounds.Shutter(); History.Shared.AddImage(img); }
                var folder = Settings.Current.SaveFolder;
                System.IO.Directory.CreateDirectory(folder);
                string name = FileNames.Next();
                png = FileNames.Unique(folder, name, ".png");
                Imaging.Save(img, png);
                pdf = FileNames.Unique(folder, System.IO.Path.GetFileNameWithoutExtension(png), ".pdf");
                PdfWriter.WriteImagePages(pdf, img, scale);
                if (!quiet) HUD.Toast("Captura larga guardada (PNG y PDF)", "longDown", System.IO.Path.GetFileNameWithoutExtension(png));
            }
            catch (Exception ex) { HUD.Toast("No se pudo guardar", "close", ex.Message); }
            return (png, pdf);
        }

        void Teardown()
        {
            Active = false;
            auto = false;
            autoSave = false;
            timer?.Stop(); timer = null;
            autoTimer?.Stop(); autoTimer = null;
            HotkeyManager.Shared.UnregisterTemporary();
            try { bar?.Close(); } catch { }
            try { frame?.Close(); } catch { }
            bar = null; frame = null;
            RestoreOurWindows();
        }

        /// <summary>Para las pruebas: une fotogramas ya capturados.</summary>
        public static (byte[] px, int w, int h) StitchFrames(IEnumerable<(byte[] px, int w, int h)> frames)
        {
            var st = new Stitcher();
            foreach (var f in frames) st.Add(f.px, f.w, f.h);
            var o = st.Compose(out int w, out int h);
            return (o, w, h);
        }
    }
}
