using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using SD = System.Drawing;

namespace CapturaDeL
{
    /// <summary>Captura fijada en la pantalla: siempre encima, se mueve, se amplía con la rueda y se le cambia la opacidad.</summary>
    public class PinWindow : Window
    {
        public static readonly List<PinWindow> All = new List<PinWindow>();
        const double Pad = 16;

        public BitmapSource ImageSrc { get; private set; }
        public EditorWindow Editor;
        readonly double imgScale;
        double zoom = 1;
        double monScale = 1;
        bool locked;
        readonly Image image = new Image { Stretch = Stretch.Fill };
        readonly Grid badges = new Grid { Opacity = 0 };
        readonly TextBlock info = new TextBlock { Foreground = Brushes.White, FontSize = 11, FontWeight = FontWeights.SemiBold };
        readonly Border infoBox;
        System.Windows.Threading.DispatcherTimer infoTimer;

        public static PinWindow Show(BitmapSource img, double scale, EditorWindow editor, SD.Rectangle? at)
        {
            var w = new PinWindow(img, scale) { Editor = editor };
            All.Add(w);
            w.Closed += (s, e) => All.Remove(w);
            w.Opacity = 0;
            w.Show();
            var mon = at.HasValue ? ScreenCapture.MonitorAt(at.Value.Location) : ScreenCapture.CursorMonitor();
            w.monScale = mon.Scale;
            var size = w.PhysicalSize();
            int pad = (int)(Pad * mon.Scale);
            int x, y;
            if (at.HasValue) { x = at.Value.X - pad; y = at.Value.Y - pad; }
            else { x = mon.WorkArea.X + (mon.WorkArea.Width - size.Width) / 2; y = mon.WorkArea.Y + (mon.WorkArea.Height - size.Height) / 2; }
            Win.Place(w, new SD.Rectangle(x, y, size.Width, size.Height));
            w.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(160)));
            return w;
        }

        PinWindow(BitmapSource img, double scale)
        {
            ImageSrc = img;
            imgScale = scale;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            FontFamily = Theme.Font;
            Title = "Captura fijada";
            image.Source = img;
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

            var frame = new Border
            {
                CornerRadius = new CornerRadius(16),
                Background = Brushes.White,
                Margin = new Thickness(Pad),
                Effect = UI.Shadow(16, 0.32, 3),
                BorderBrush = Theme.Brush(0x000000, 30),
                BorderThickness = new Thickness(0.5),
            };
            var inner = new Grid();
            inner.Children.Add(image);
            inner.SizeChanged += (s, e) => inner.Clip = new RectangleGeometry(new Rect(e.NewSize), 15.5, 15.5);
            frame.Child = inner;

            infoBox = new Border { Background = Theme.Brush(0x000000, 160), CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 3, 8, 3), Child = info, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = 0, IsHitTestVisible = false };

            badges.Margin = new Thickness(Pad);
            badges.Children.Add(Badge("close", "Cerrar (Esc)", Close, HorizontalAlignment.Left, VerticalAlignment.Top));
            badges.Children.Add(Badge("edit", "Anotar (doble clic)", EditPin, HorizontalAlignment.Left, VerticalAlignment.Bottom));

            var root = new Grid();
            root.Children.Add(frame);
            root.Children.Add(badges);
            root.Children.Add(infoBox);
            Content = root;

            MouseEnter += (s, e) => badges.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(120)));
            MouseLeave += (s, e) => badges.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(160)));
            MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount == 2) { EditPin(); return; }
                try { DragMove(); } catch { }
            };
            MouseWheel += (s, e) =>
            {
                if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) ChangeOpacity(e.Delta > 0 ? 0.05 : -0.05);
                else ChangeZoom(e.Delta > 0 ? 1.1 : 1 / 1.1);
            };
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
            ContextMenu = BuildMenu();
            SourceInitialized += (s, e) =>
            {
                Win.ToolWindow(this);
                HwndSource.FromHwnd(Win.Handle(this))?.AddHook(Hook);
            };
            Width = img.PixelWidth / Math.Max(1, scale) + Pad * 2;
            Height = img.PixelHeight / Math.Max(1, scale) + Pad * 2;
        }

        IntPtr Hook(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            const int WM_MOUSEHWHEEL = 0x020E, WM_DPICHANGED = 0x02E0;
            if (msg == WM_MOUSEHWHEEL)
            {
                int delta = (short)((w.ToInt64() >> 16) & 0xFFFF);
                ChangeOpacity(delta > 0 ? 0.05 : -0.05);
                handled = true;
            }
            else if (msg == WM_DPICHANGED)
            {
                monScale = ((w.ToInt64() & 0xFFFF)) / 96.0;
            }
            return IntPtr.Zero;
        }

        SD.Size PhysicalSize()
        {
            int pad = (int)(Pad * monScale);
            return new SD.Size((int)(ImageSrc.PixelWidth * zoom) + pad * 2, (int)(ImageSrc.PixelHeight * zoom) + pad * 2);
        }

        void ChangeZoom(double f)
        {
            double nz = Math.Max(0.1, Math.Min(5, zoom * f));
            if (Math.Abs(nz - zoom) < 0.0001) return;
            Native.GetWindowRect(Win.Handle(this), out var r);
            zoom = nz;
            var size = PhysicalSize();
            int cx = r.Left + r.Width / 2, cy = r.Top + r.Height / 2;
            Win.Place(this, new SD.Rectangle(cx - size.Width / 2, cy - size.Height / 2, size.Width, size.Height));
            ShowInfo($"{Math.Round(zoom * 100)} %");
        }

        void ChangeOpacity(double d)
        {
            image.Opacity = Math.Max(0.1, Math.Min(1, image.Opacity + d));
            ShowInfo($"Opacidad {Math.Round(image.Opacity * 100)} %");
        }

        void ShowInfo(string s)
        {
            info.Text = s;
            infoBox.BeginAnimation(OpacityProperty, null);
            infoBox.Opacity = 1;
            infoTimer?.Stop();
            infoTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(0.9) };
            infoTimer.Tick += (o, e) => { infoTimer.Stop(); infoBox.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(200))); };
            infoTimer.Start();
        }

        Button Badge(string icon, string tip, Action a, HorizontalAlignment h, VerticalAlignment v)
        {
            var b = new Button { Style = Theme.Style("Pill"), Width = 28, Height = 28, Padding = new Thickness(0), HorizontalAlignment = h, VerticalAlignment = v, Margin = new Thickness(8) };
            var t = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(14));
            bd.SetValue(Border.BackgroundProperty, Brushes.White);
            bd.SetValue(Border.EffectProperty, UI.Shadow(6, 0.3, 1));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            t.VisualTree = bd;
            b.Template = t;
            b.Content = Icons.Make(icon, 14, Theme.Brush(0x1C1C1E), 2.2);
            UI.Tip(b, tip);
            b.Click += (s, e) => a();
            return b;
        }

        ContextMenu BuildMenu()
        {
            var m = new ContextMenu();
            MenuItem Item(string t, Action a) { var i = new MenuItem { Header = t }; i.Click += (s, e) => a(); return i; }
            m.Items.Add(Item("Copiar", () => { if (Imaging.CopyToClipboard(ImageSrc)) HUD.Toast("Copiado al portapapeles", "copy"); }));
            m.Items.Add(Item("Guardar", () => { try { var p = CaptureController.SaveToFolder(ImageSrc); HUD.Toast("Guardado", "save", System.IO.Path.GetFileName(p)); } catch (Exception ex) { HUD.Toast("No se pudo guardar", "close", ex.Message); } }));
            m.Items.Add(Item("Guardar como…", () => CaptureController.SaveAs(ImageSrc)));
            m.Items.Add(Item("Anotar", EditPin));
            m.Items.Add(new Separator());
            var op = new MenuItem { Header = "Opacidad" };
            foreach (var v in new[] { 100, 75, 50, 25 }) { int vv = v; op.Items.Add(Item($"{v} %", () => { image.Opacity = vv / 100.0; })); }
            m.Items.Add(op);
            var sz = new MenuItem { Header = "Tamaño" };
            foreach (var v in new[] { 50, 100, 150, 200 }) { int vv = v; sz.Items.Add(Item($"{v} %", () => ChangeZoom(vv / 100.0 / zoom))); }
            m.Items.Add(sz);
            m.Items.Add(Item("Bloquear (los clics pasan a través)", () => SetLocked(true)));
            m.Items.Add(new Separator());
            m.Items.Add(Item("Cerrar", Close));
            return m;
        }

        public void SetLocked(bool on)
        {
            locked = on;
            Win.ClickThrough(this, on);
            image.Opacity = on ? Math.Min(image.Opacity, 0.85) : image.Opacity;
            if (on) HUD.Toast("Captura bloqueada", "lock", "Desbloquéala desde el ícono de la bandeja.");
        }

        void EditPin()
        {
            if (Editor != null && Editor.IsParked) Editor.Reopen();
            else EditorWindow.Open(ImageSrc, imgScale, true);
            Editor = null;
            Close();
        }

        public static void UnlockAll() { foreach (var p in All.ToList()) p.SetLocked(false); }
        public static void CloseAll() { foreach (var p in All.ToList()) p.Close(); }
    }
}
