using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SD = System.Drawing;

namespace CapturaDeL
{
    /// <summary>Ayudas para ventanas flotantes (posición en píxeles físicos, sin activar, fuera de las capturas).</summary>
    public static class Win
    {
        public static IntPtr Handle(Window w) => new WindowInteropHelper(w).EnsureHandle();

        /// <summary>Coloca la ventana en un rectángulo de píxeles físicos.</summary>
        public static void Place(Window w, SD.Rectangle r)
        {
            var h = Handle(w);
            Native.SetWindowPos(h, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        }

        public static void PlaceTopmost(Window w, SD.Rectangle r)
        {
            var h = Handle(w);
            Native.SetWindowPos(h, Native.HWND_TOPMOST, r.X, r.Y, r.Width, r.Height, Native.SWP_NOACTIVATE);
        }

        public static void Move(Window w, int x, int y)
        {
            Native.SetWindowPos(Handle(w), IntPtr.Zero, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        }

        public static void NoActivate(Window w) => Native.SetExStyle(Handle(w), Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW);
        public static void ToolWindow(Window w) => Native.SetExStyle(Handle(w), Native.WS_EX_TOOLWINDOW);
        public static void ClickThrough(Window w, bool on)
        {
            if (on) Native.SetExStyle(Handle(w), Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED);
            else Native.SetExStyle(Handle(w), 0, Native.WS_EX_TRANSPARENT);
        }
        public static void Exclude(Window w) => Native.ExcludeFromCapture(Handle(w));

        /// <summary>Escala de la ventana (píxeles físicos por DIP).</summary>
        public static double Scale(Visual v)
        {
            try { return VisualTreeHelper.GetDpi(v).DpiScaleX; } catch { return 1; }
        }

        /// <summary>Tamaño real en píxeles físicos.</summary>
        public static SD.Size PhysicalSize(Window w)
        {
            Native.GetWindowRect(Handle(w), out var r);
            return new SD.Size(r.Width, r.Height);
        }

        public static Window Floating(bool transparent = true)
        {
            var w = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = transparent,
                Background = transparent ? Brushes.Transparent : Brushes.White,
                ShowInTaskbar = false,
                Topmost = true,
                ShowActivated = false,
                ResizeMode = ResizeMode.NoResize,
                SizeToContent = SizeToContent.WidthAndHeight,
                FontFamily = Theme.Font,
            };
            return w;
        }
    }

    /// <summary>Avisos breves arriba al centro de la pantalla activa.</summary>
    public static class HUD
    {
        static Window current;

        public static void Toast(string text, string icon = "check", string detail = null, double seconds = 2.2)
        {
            if (Application.Current == null) return;
            Application.Current.Dispatcher.Invoke(() =>
            {
                try { current?.Close(); } catch { }
                var w = Win.Floating();
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                var ic = Icons.Make(icon, 18, Theme.Accent, 2);
                ic.Margin = new Thickness(0, 0, 10, 0);
                ic.VerticalAlignment = VerticalAlignment.Center;
                sp.Children.Add(ic);
                var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                texts.Children.Add(UI.Text(text, 13, FontWeights.SemiBold));
                if (!string.IsNullOrEmpty(detail)) texts.Children.Add(UI.Text(detail, 11.5, null, Theme.TextSoft));
                sp.Children.Add(texts);
                w.Content = new Border
                {
                    Background = Brushes.White,
                    CornerRadius = new CornerRadius(14),
                    BorderBrush = Theme.Brush(0x000000, 26),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(16, 10, 18, 10),
                    Margin = new Thickness(16),
                    Effect = UI.Shadow(18, 0.2, 3),
                    Child = sp,
                };
                w.Opacity = 0;
                w.SourceInitialized += (s, e) => { Win.NoActivate(w); Win.Exclude(w); };
                w.Show();
                var mon = ScreenCapture.CursorMonitor();
                var size = Win.PhysicalSize(w);
                Win.Move(w, mon.WorkArea.X + (mon.WorkArea.Width - size.Width) / 2, mon.WorkArea.Y + (int)(18 * mon.Scale));
                w.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(140)));
                current = w;
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
                t.Tick += (s, e) =>
                {
                    t.Stop();
                    var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(220));
                    fade.Completed += (o, a) => { try { w.Close(); } catch { } if (current == w) current = null; };
                    w.BeginAnimation(UIElement.OpacityProperty, fade);
                };
                t.Start();
            });
        }

        /// <summary>Cuenta regresiva grande en el centro de una pantalla. Llama a done al terminar.</summary>
        public static void Countdown(int seconds, SD.Rectangle area, Action done, Action cancelled = null)
        {
            var w = Win.Floating();
            var label = new TextBlock { FontSize = 64, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var hint = UI.Text("Esc para cancelar", 12, null, Theme.Brush(0xFFFFFF, 200));
            hint.HorizontalAlignment = HorizontalAlignment.Center;
            var sp = new StackPanel();
            sp.Children.Add(label);
            sp.Children.Add(hint);
            sp.VerticalAlignment = VerticalAlignment.Center;
            var holder = new Grid();
            holder.Children.Add(sp);
            w.Content = new Border
            {
                Width = 150,
                Height = 150,
                CornerRadius = new CornerRadius(75),
                Background = Theme.Brush(0x000000, 150),
                Child = holder,
            };
            int left = seconds;
            label.Text = left.ToString();
            bool stop = false;
            w.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Escape) { stop = true; w.Close(); cancelled?.Invoke(); } };
            w.SourceInitialized += (s, e) => Win.Exclude(w);
            w.ShowActivated = true;
            w.Show();
            w.Activate();
            var size = Win.PhysicalSize(w);
            Win.Move(w, area.X + (area.Width - size.Width) / 2, area.Y + (area.Height - size.Height) / 2);
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            t.Tick += (s, e) =>
            {
                if (stop) { t.Stop(); return; }
                left--;
                if (left <= 0)
                {
                    t.Stop();
                    w.Close();
                    // Pequeña pausa para que la cuenta no salga en la captura.
                    var d = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
                    d.Tick += (o, a) => { d.Stop(); done?.Invoke(); };
                    d.Start();
                }
                else label.Text = left.ToString();
            };
            t.Start();
        }
    }

    /// <summary>Sonido de obturador (generado, sin archivos externos).</summary>
    public static class Sounds
    {
        static byte[] shutter;

        public static void Shutter()
        {
            if (!Settings.Current.PlaySound) return;
            try
            {
                shutter ??= MakeShutter();
                var p = new System.Media.SoundPlayer(new System.IO.MemoryStream(shutter));
                p.Play();
            }
            catch { }
        }

        static byte[] MakeShutter()
        {
            int rate = 44100, n = (int)(rate * 0.16);
            var rnd = new Random(7);
            var ms = new System.IO.MemoryStream();
            var bw = new System.IO.BinaryWriter(ms);
            bw.Write(new[] { 'R', 'I', 'F', 'F' }); bw.Write(36 + n * 2); bw.Write(new[] { 'W', 'A', 'V', 'E' });
            bw.Write(new[] { 'f', 'm', 't', ' ' }); bw.Write(16); bw.Write((short)1); bw.Write((short)1);
            bw.Write(rate); bw.Write(rate * 2); bw.Write((short)2); bw.Write((short)16);
            bw.Write(new[] { 'd', 'a', 't', 'a' }); bw.Write(n * 2);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate;
                double env1 = Math.Exp(-t * 90), env2 = t > 0.07 ? Math.Exp(-(t - 0.07) * 80) : 0;
                double v = (rnd.NextDouble() * 2 - 1) * (env1 * 0.55 + env2 * 0.4);
                bw.Write((short)(v * 14000));
            }
            bw.Flush();
            return ms.ToArray();
        }
    }
}
