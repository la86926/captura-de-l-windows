using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SD = System.Drawing;

namespace CapturaDeL
{
    /// <summary>Hace cada tipo de captura y decide qué pasa después (copiar, guardar, anotar, fijar, tarjeta).</summary>
    public static class CaptureController
    {
        public static bool Busy => SelectionOverlay.IsOpen;

        /// <summary>El escritorio limpio, como Windows + D (otra vez: vuelven las ventanas).</summary>
        public static void ShowDesktop()
        {
            try
            {
                var t = Type.GetTypeFromProgID("Shell.Application");
                var sh = Activator.CreateInstance(t);
                t.InvokeMember("ToggleDesktop", System.Reflection.BindingFlags.InvokeMethod, null, sh, null);
                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(sh);
            }
            catch (Exception ex) { AppInfo.Log("Mostrar escritorio: " + ex.Message); }
        }

        public static void Perform(HotkeyAction a)
        {
            if (RecordingController.Shared.IsRecording && (a == HotkeyAction.RecordVideo || a == HotkeyAction.RecordGif))
            {
                RecordingController.Shared.Stop();
                return;
            }
            if (SelectionOverlay.IsOpen) { SelectionOverlay.CloseAll(); return; }
            switch (a)
            {
                case HotkeyAction.Area: Area(); break;
                case HotkeyAction.Window: WindowShot(); break;
                case HotkeyAction.Fullscreen: Fullscreen(); break;
                case HotkeyAction.Previous: Previous(); break;
                case HotkeyAction.Timer: Timer(); break;
                case HotkeyAction.Scrolling:
                    if (ScrollingCapture.Shared.Active) ScrollingCapture.Shared.Finish(); else ScrollingCapture.Shared.Start();
                    break;
                case HotkeyAction.ScrollAuto:
                    if (ScrollingCapture.Shared.Active) ScrollingCapture.Shared.Finish(); else ScrollingCapture.Shared.Start(true);
                    break;
                case HotkeyAction.Ocr: OcrShot(); break;
                case HotkeyAction.RecordVideo: RecordingController.Shared.Start(false); break;
                case HotkeyAction.RecordGif: RecordingController.Shared.Start(true); break;
                case HotkeyAction.History: HistoryWindow.ShowWindow(); break;
                case HotkeyAction.ShowDesktop: ShowDesktop(); break;
                case HotkeyAction.DesktopIcons:
                    bool v = DesktopIcons.Visible;
                    DesktopIcons.SetVisible(!v);
                    HUD.Toast(v ? "Íconos del escritorio ocultos" : "Íconos del escritorio visibles", v ? "eyeSlash" : "eye");
                    break;
            }
        }

        // ---------- Íconos del escritorio ocultos al capturar ----------

        static bool restoreIcons;
        static void WithIconsHidden(Action start)
        {
            if (Settings.Current.HideIconsWhileCapturing && DesktopIcons.Visible)
            {
                DesktopIcons.SetVisible(false);
                restoreIcons = true;
                Later(260, start);
            }
            else start();
        }

        static void RestoreIcons()
        {
            if (!restoreIcons) return;
            restoreIcons = false;
            DesktopIcons.SetVisible(true);
        }

        public static void Later(int ms, Action a)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += (s, e) => { t.Stop(); a(); };
            t.Start();
        }

        // ---------- Tipos de captura ----------

        public static void Area()
        {
            WithIconsHidden(() => SelectionOverlay.Present(SelectionMode.Area, r =>
            {
                if (r.Cancelled) { RestoreIcons(); return; }
                var img = r.Image ?? ScreenCapture.Capture(r.Rect, Settings.Current.ShowCursor);
                RestoreIcons();
                if (img == null) return;
                double scale = r.Screen?.Scale ?? 1;
                switch (r.Intent)
                {
                    case SelectionIntent.Copy:
                        Sounds.Shutter();
                        History.Shared.AddImage(img);
                        Imaging.CopyToClipboard(img);
                        HUD.Toast("Copiado al portapapeles", "copy");
                        break;
                    case SelectionIntent.Pin:
                        Sounds.Shutter();
                        History.Shared.AddImage(img);
                        PinWindow.Show(img, scale, null, r.Rect);
                        break;
                    case SelectionIntent.Edit:
                        Sounds.Shutter();
                        History.Shared.AddImage(img);
                        EditorWindow.Open(img, scale, true);
                        break;
                    case SelectionIntent.Ocr:
                        Ocr.RecognizeAndCopy(img);
                        break;
                    default:
                        Deliver(img, scale);
                        break;
                }
            }));
        }

        public static void WindowShot()
        {
            WithIconsHidden(() => SelectionOverlay.Present(SelectionMode.Window, r =>
            {
                if (r.Cancelled) { RestoreIcons(); return; }
                var img = r.Image ?? ScreenCapture.CaptureWindow(r.WindowHandle) ?? ScreenCapture.Capture(r.Rect, false);
                RestoreIcons();
                if (img == null) return;
                double scale = r.Screen?.Scale ?? 1;
                if (r.IsWindow && Settings.Current.WindowShadow) img = WithShadow(img, scale);
                Deliver(img, scale);
            }, true));
        }

        public static void Fullscreen()
        {
            WithIconsHidden(() =>
            {
                var m = ScreenCapture.CursorMonitor();
                var img = ScreenCapture.Capture(m.Bounds, Settings.Current.ShowCursor);
                RestoreIcons();
                if (img != null) Deliver(img, m.Scale);
            });
        }

        public static void Previous()
        {
            var parts = (Settings.Current.LastArea ?? "").Split(',');
            if (parts.Length != 4 || !parts.All(p => int.TryParse(p, out _)))
            {
                Area();
                return;
            }
            var r = new SD.Rectangle(int.Parse(parts[0]), int.Parse(parts[1]), int.Parse(parts[2]), int.Parse(parts[3]));
            WithIconsHidden(() =>
            {
                var img = ScreenCapture.Capture(r, Settings.Current.ShowCursor);
                RestoreIcons();
                if (img != null) Deliver(img, ScreenCapture.MonitorAt(r.Location).Scale);
            });
        }

        public static void Timer()
        {
            SelectionOverlay.Present(SelectionMode.Timer, r =>
            {
                if (r.Cancelled) return;
                var rect = r.Rect;
                var mon = r.Screen ?? ScreenCapture.MonitorAt(rect.Location);
                HUD.Countdown(Math.Max(1, Settings.Current.TimerSeconds), mon.Bounds, () =>
                {
                    WithIconsHidden(() =>
                    {
                        var img = ScreenCapture.Capture(rect, Settings.Current.ShowCursor);
                        RestoreIcons();
                        if (img != null) Deliver(img, mon.Scale);
                    });
                });
            });
        }

        public static void OcrShot()
        {
            SelectionOverlay.Present(SelectionMode.Ocr, r =>
            {
                if (r.Cancelled) return;
                var img = r.Image ?? ScreenCapture.Capture(r.Rect, false);
                if (img != null) Ocr.RecognizeAndCopy(img);
            });
        }

        // ---------- Después de capturar ----------

        /// <summary>Aplica lo elegido en Ajustes › General › Después de capturar.</summary>
        public static void Deliver(BitmapSource img, double scale, bool playSound = true)
        {
            var s = Settings.Current;
            if (playSound) Sounds.Shutter();
            History.Shared.AddImage(img);
            string saved = null;
            if (s.AfterSave)
            {
                try { saved = SaveToFolder(img); }
                catch (Exception ex) { HUD.Toast("No se pudo guardar", "close", ex.Message); }
            }
            if (s.AfterCopy) Imaging.CopyToClipboard(img, saved);
            if (s.AfterPin) PinWindow.Show(img, scale, null, null);
            if (s.AfterAnnotate)
            {
                // El editor se abre y, al cerrarlo, queda su tarjeta (si la tarjeta está activada).
                EditorWindow.Open(img, scale, s.AfterShowOverlay);
                return;
            }
            if (s.AfterShowOverlay) QuickAccess.Shared.Add(img, scale, saved);
            else if (s.AfterCopy && !s.AfterSave) HUD.Toast("Copiado al portapapeles", "copy");
            else if (s.AfterSave && saved != null) HUD.Toast("Guardado", "save", Path.GetFileName(saved));
        }

        public static string SaveToFolder(BitmapSource img, string name = null)
        {
            var s = Settings.Current;
            string folder = Directory.Exists(s.SaveFolder) ? s.SaveFolder : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string ext = s.ImageFormat == "jpg" ? ".jpg" : ".png";
            string path = FileNames.Unique(folder, name ?? FileNames.Next(), ext);
            Imaging.Save(img, path);
            return path;
        }

        /// <summary>Pregunta dónde guardar.</summary>
        public static string SaveAs(BitmapSource img, Window owner = null)
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                FileName = FileNames.Next(),
                Filter = "Imagen PNG|*.png|Imagen JPG|*.jpg",
                FilterIndex = Settings.Current.ImageFormat == "jpg" ? 2 : 1,
                InitialDirectory = Settings.Current.SaveFolder,
            };
            if (dlg.ShowDialog(owner) != true) return null;
            Imaging.Save(img, dlg.FileName);
            return dlg.FileName;
        }

        /// <summary>Agrega sombra suave alrededor de una ventana capturada.</summary>
        public static BitmapSource WithShadow(BitmapSource img, double scale)
        {
            int pad = (int)Math.Round(Math.Max(24, 40 * scale));
            int w = img.PixelWidth + pad * 2, h = img.PixelHeight + pad * 2;
            var dv = new DrawingVisual();
            dv.Effect = new DropShadowEffect { BlurRadius = 34 * scale, ShadowDepth = 10 * scale, Direction = 270, Opacity = 0.42, Color = Colors.Black };
            using (var dc = dv.RenderOpen())
            {
                var r = new Rect(pad, pad * 0.75, img.PixelWidth, img.PixelHeight);
                double rad = 8 * scale;
                dc.PushClip(new RectangleGeometry(r, rad, rad));
                dc.DrawImage(img, r);
                dc.Pop();
            }
            return Imaging.Render(dv, w, h);
        }
    }
}
