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
        // Vista previa en vivo al costado del área.
        Window previewWin;
        System.Windows.Controls.Image previewImg;
        ScrollViewer previewScroll;
        DateTime lastPreview = DateTime.MinValue;
        int lastPreviewHeight = -1;
        /// <summary>Algunas apps (Excel) no se mueven con el desplazamiento fino: entonces se baja de a una muesca de la rueda.</summary>
        bool useNotches;
        CheckBox autoSwitch;
        readonly List<Window> hidden = new List<Window>();
        int wheelCarry;

        /// <summary>Velocidad del desplazamiento automático (unidades de rueda por segundo): lento, para poder parar cuando quieras.</summary>
        /// (Igual de lento en los dos modos: así nunca pierde el hilo al unir.)
        const int AutoWheelPerSecond = 180;
        /// <summary>Fotogramas seguidos sin cambio mientras el automático baja de verdad (puntero dentro): al llegar a 8, terminó la página.</summary>
        int stillWhileAuto;

        /// <summary>Dónde estaba el puntero al activar «Auto»: mientras no se mueva, baja aunque esté fuera del área.</summary>
        SD.Point startMouse;
        bool mouseMovedSinceStart;

        public void Start()
        {
            if (Active) return;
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

        /// <summary>¿Puede bajar ahora? Al empezar, con el mouse quieto, sí (aunque quede en el borde del área);
        /// una vez que se mueve: dentro del área sigue, fuera se pausa.</summary>
        bool AutoCanRun()
        {
            if (!mouseMovedSinceStart)
            {
                var p = Native.CursorPhysical();
                if (Math.Abs(p.X - startMouse.X) + Math.Abs(p.Y - startMouse.Y) > 5) mouseMovedSinceStart = true;
            }
            return mouseMovedSinceStart ? PointerInside : true;
        }

        void Begin(ScreenInfo s, SD.Rectangle r)
        {
            stillWhileAuto = 0;
            screen = s; rect = r;
            stitcher = new Stitcher();
            Active = true;
            auto = false;
            startedAt = DateTime.Now;
            useNotches = false;
            lastPreview = DateTime.MinValue; lastPreviewHeight = -1;
            HideOurWindows();
            ShowFrame();
            ShowBar();
            ShowPreview();
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            timer.Tick += (o, e) => Tick();
            timer.Start();
            autoTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
            autoTimer.Tick += (o, e) => AutoScroll();
            autoTimer.Start();
            // Enter termina, igual que «Listo»; Esc cancela, igual que «Cancelar».
            HotkeyManager.Shared.RegisterTemporary(0x0D, 0, () =>
            {
                if (Active && (DateTime.Now - startedAt).TotalSeconds > 0.6) Finish();
            });
            HotkeyManager.Shared.RegisterTemporary(0x1B, 0, () =>
            {
                if (Active && (DateTime.Now - startedAt).TotalSeconds > 0.3) Cancel();
            });
            Tick();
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

        const double PreviewWidth = 190;

        /// <summary>Vista previa en vivo al costado del área (a la derecha; si no hay sitio, a la izquierda).
        /// No sale en la captura: las ventanas de Captura de L quedan fuera.</summary>
        void ShowPreview()
        {
            var w = Win.Floating();
            w.SizeToContent = SizeToContent.Manual;
            previewImg = new System.Windows.Controls.Image { Width = PreviewWidth, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top };
            RenderOptions.SetBitmapScalingMode(previewImg, BitmapScalingMode.HighQuality);
            previewScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = previewImg };
            w.Content = new Border
            {
                Background = Brushes.White, CornerRadius = new CornerRadius(12), Padding = new Thickness(6), Margin = new Thickness(8),
                BorderBrush = Theme.Brush(0x000000, 26), BorderThickness = new Thickness(1), Effect = UI.Shadow(14, 0.2, 3), Child = previewScroll,
            };
            w.SourceInitialized += (o, e) => { Win.NoActivate(w); Win.Exclude(w); };
            double sc = screen.Scale;
            int pw = (int)((PreviewWidth + 12 + 16 + 4) * sc);
            var wa = screen.WorkArea;
            int gap = (int)(8 * sc);
            int top = Math.Max(wa.Top + gap, rect.Top), bottom = Math.Min(wa.Bottom - gap, rect.Bottom);
            int x;
            if (rect.Right + gap + pw <= wa.Right)
            {
                x = rect.Right + gap;
                // La barra está arriba a la derecha del área: la vista previa va debajo de ella.
                if (bar != null)
                {
                    Native.GetWindowRect(Win.Handle(bar), out var br);
                    if (br.Left < x + pw && br.Right > x) top = Math.Max(top, br.Bottom + gap / 2);
                }
            }
            else if (rect.Left - gap - pw >= wa.Left) x = rect.Left - gap - pw;
            else { x = wa.Right - pw - gap; top = Math.Max(top, rect.Top + (int)(70 * sc)); }
            int minH = (int)(160 * sc);
            if (bottom - top < minH) bottom = Math.Min(wa.Bottom - gap, top + minH);
            w.Width = pw / sc; w.Height = Math.Max(minH, bottom - top) / sc;
            w.Show();
            Win.Move(w, x, top);
            previewWin = w;
        }

        void Tick()
        {
            if (!Active || busy) return;
            busy = true;
            var st = stitcher;
            var r = rect;
            bool wantPreview = (DateTime.Now - lastPreview).TotalSeconds > 0.25;
            int lastH = lastPreviewHeight;
            int pvW = (int)(PreviewWidth * (screen?.Scale ?? 1));
            Task.Run(() =>
            {
                try
                {
                    var img = ScreenCapture.Capture(r, false);
                    if (img == null) return (h: -1, still: 0, misses: 0, pv: (byte[])null, pw: 0, ph: 0, up: false);
                    var px = Imaging.Pixels(img);
                    int h = st.Add(px, img.PixelWidth, img.PixelHeight);
                    byte[] pv = null; int pw = 0, ph = 0; bool up = false;
                    if (wantPreview && h != lastH) pv = st.ComposePreview(pvW, out pw, out ph, out up);
                    return (h, still: st.Still, misses: st.Misses, pv, pw, ph, up);
                }
                catch { return (h: -1, still: 0, misses: 0, pv: (byte[])null, pw: 0, ph: 0, up: false); }
            }).ContinueWith(t =>
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    busy = false;
                    if (!Active || st != stitcher) return;
                    var (h, still, misses, pv, pw, ph, up) = t.Result;
                    if (h >= 0)
                    {
                        pxLabel.Text = $"{h} px";
                        pxLabel.Foreground = misses >= 3 ? Theme.Brush(0xFF3B30) : Theme.TextSoft;
                    }
                    if (pv != null && previewImg != null)
                    {
                        previewImg.Source = Imaging.FromPixels(pv, pw, ph);
                        lastPreview = DateTime.Now; lastPreviewHeight = h;
                        previewScroll.UpdateLayout();
                        if (up) previewScroll.ScrollToTop(); else previewScroll.ScrollToBottom();
                    }
                    // Llegó al final de la página: el automático baja (puntero dentro) pero ya nada se mueve.
                    // Solo cuenta lo que pasa mientras baja de verdad (antes de entrar al área no termina nada).
                    if (auto && AutoCanRun()) stillWhileAuto = still > 0 ? stillWhileAuto + 1 : 0;
                    else stillWhileAuto = 0;
                    // Si el desplazamiento fino no mueve nada (Excel y otras apps que van de fila en fila),
                    // antes de dar la página por terminada se prueba con muescas enteras de la rueda.
                    if (stillWhileAuto >= 4 && !useNotches) { useNotches = true; stillWhileAuto = 0; wheelCarry = 0; }
                    if (stillWhileAuto >= 8) Finish();
                });
            });
        }

        void SetAuto(int dir)
        {
            if (auto && autoDir == dir) auto = false; else { auto = true; autoDir = dir; }
            stillWhileAuto = 0;
            // Al activarlo el puntero pasa al centro del área: la rueda solo mueve la ventana que está debajo del
            // puntero (si se quedara sobre la barra, no bajaría la página). Luego: dentro sigue, fuera se pausa.
            if (auto && !PointerInside) Native.SetCursorPos(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
            startMouse = Native.CursorPhysical();
            mouseMovedSinceStart = false;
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
            if (!Active || !auto || !AutoCanRun()) { wheelCarry = 0; return; }
            if (useNotches)
            {
                // Una muesca (120) cada ~0.6 s: lento, para que cada fotograma se pueda unir.
                wheelCarry += 33;
                if (wheelCarry < 600) return;
                wheelCarry = 0;
                Native.Wheel(autoDir > 0 ? -120 : 120);
                return;
            }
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
                    CaptureController.Deliver(Imaging.FromPixels(px, w, h), scale);
                });
            });
        }

        public void Cancel() => Teardown();

        void Teardown()
        {
            Active = false;
            auto = false;
            timer?.Stop(); timer = null;
            autoTimer?.Stop(); autoTimer = null;
            HotkeyManager.Shared.UnregisterTemporary();
            try { bar?.Close(); } catch { }
            try { frame?.Close(); } catch { }
            try { previewWin?.Close(); } catch { }
            bar = null; frame = null; previewWin = null; previewImg = null; previewScroll = null;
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
