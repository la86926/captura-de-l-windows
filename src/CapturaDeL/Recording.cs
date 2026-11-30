using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using SD = System.Drawing;

namespace CapturaDeL
{
    /// <summary>ffmpeg incluido con la app (carpeta tools).</summary>
    public static class FFmpeg
    {
        public static string Path => System.IO.Path.Combine(AppContext.BaseDirectory, "tools", "ffmpeg.exe");
        public static bool Available => File.Exists(Path);
        static string encoder;

        /// <summary>Codificador H.264 disponible (o mpeg4 si no hay ninguno).</summary>
        public static string VideoEncoder
        {
            get
            {
                if (encoder != null) return encoder;
                string list = Run("-hide_banner -encoders", 15000).output ?? "";
                foreach (var e in new[] { "libx264", "h264_mf", "libopenh264" })
                {
                    if (!list.Contains(" " + e + " ")) continue;
                    if (Works(e)) { encoder = e; return e; }
                }
                encoder = "mpeg4";
                return encoder;
            }
        }

        static bool Works(string enc)
        {
            string tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cdl-enc-" + enc + ".mp4");
            var r = Run($"-hide_banner -y -f lavfi -i color=c=white:s=64x64:d=0.2 {EncoderArgs(enc)} \"{tmp}\"", 20000);
            bool ok = r.code == 0 && File.Exists(tmp) && new FileInfo(tmp).Length > 0;
            try { File.Delete(tmp); } catch { }
            return ok;
        }

        public static string EncoderArgs(string enc = null)
        {
            enc ??= VideoEncoder;
            return enc switch
            {
                "libx264" => "-c:v libx264 -preset veryfast -crf 22 -pix_fmt yuv420p",
                "h264_mf" => "-c:v h264_mf -b:v 8M -pix_fmt yuv420p",
                "libopenh264" => "-c:v libopenh264 -b:v 8M -pix_fmt yuv420p",
                _ => "-c:v mpeg4 -q:v 3 -pix_fmt yuv420p",
            };
        }

        public static (int code, string output) Run(string args, int timeoutMs = 600000)
        {
            try
            {
                var psi = new ProcessStartInfo(Path, args)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardError = true, RedirectStandardOutput = true,
                };
                using var p = Process.Start(psi);
                var err = p.StandardError.ReadToEndAsync();
                var outp = p.StandardOutput.ReadToEndAsync();
                if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } return (-1, "tiempo agotado"); }
                return (p.ExitCode, outp.Result + err.Result);
            }
            catch (Exception ex) { return (-2, ex.Message); }
        }

        public static Task<(int code, string output)> RunAsync(string args, int timeoutMs = 600000) => Task.Run(() => Run(args, timeoutMs));

        public static string Gif(string input, string output, int fps, int maxWidth, double? start = null, double? end = null)
        {
            string trim = (start.HasValue ? $"-ss {start.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)} " : "") + (end.HasValue ? $"-to {end.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)} " : "");
            string vf = $"fps={fps},scale='min({maxWidth},iw)':-2:flags=lanczos,split[s0][s1];[s0]palettegen=stats_mode=diff[p];[s1][p]paletteuse=dither=bayer:bayer_scale=5";
            var r = Run($"-hide_banner -y {trim}-i \"{input}\" -vf \"{vf}\" -loop 0 \"{output}\"");
            return r.code == 0 && File.Exists(output) ? output : null;
        }

        public static BitmapSource Thumbnail(string video)
        {
            string tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cdl-thumb-" + Guid.NewGuid().ToString("N") + ".png");
            var r = Run($"-hide_banner -y -i \"{video}\" -frames:v 1 -vf scale=480:-2 \"{tmp}\"", 30000);
            if (r.code != 0 || !File.Exists(tmp)) return null;
            var img = Imaging.Load(tmp);
            try { File.Delete(tmp); } catch { }
            return img;
        }

        public static double Duration(string video)
        {
            var r = Run($"-hide_banner -i \"{video}\"", 15000).output ?? "";
            int i = r.IndexOf("Duration: ", StringComparison.Ordinal);
            if (i < 0) return 0;
            var s = r.Substring(i + 10, 11);
            return TimeSpan.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, out var ts) ? ts.TotalSeconds : 0;
        }
    }

    /// <summary>Grabación de pantalla (video o GIF).</summary>
    public class RecordingController
    {
        public static readonly RecordingController Shared = new RecordingController();
        public bool IsRecording { get; private set; }
        public event Action<bool> StateChanged;
        public DateTime StartedAt { get; private set; }

        bool gif;
        SD.Rectangle rect;
        ScreenInfo screen;
        Process ff;
        string workDir, videoPath, micPath, sysPath;
        WasapiCapture mic;
        WasapiLoopbackCapture sys;
        WaveFileWriter micWriter, sysWriter;
        Window bar, frame;
        TextBlock timeLabel;
        DispatcherTimer clock;
        KeystrokeOverlay keys;
        ClickRipples clicks;
        WebcamBubble cam;
        bool cancelled;

        public void Start(bool asGif)
        {
            if (IsRecording) { Stop(); return; }
            if (!FFmpeg.Available) { HUD.Toast("Falta el grabador (ffmpeg)", "close", "Reinstala Captura de L."); return; }
            gif = asGif;
            SelectionOverlay.Present(SelectionMode.Record, r =>
            {
                if (r.Cancelled) return;
                var rc = r.Rect;
                // ffmpeg necesita medidas pares.
                rc.Width -= rc.Width % 2; rc.Height -= rc.Height % 2;
                if (rc.Width < 32 || rc.Height < 32) return;
                rect = rc;
                screen = r.Screen ?? ScreenCapture.MonitorAt(rc.Location);
                if (Settings.Current.RecordCountdown) HUD.Countdown(3, screen.Bounds, Begin);
                else Begin();
            });
        }

        void Begin()
        {
            cancelled = false;
            workDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Captura de L", "grabacion-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(workDir);
            videoPath = System.IO.Path.Combine(workDir, "video.mp4");
            var s = Settings.Current;
            int fps = gif ? Math.Max(10, s.GifFps) : Math.Max(10, s.RecordFps);
            // Primero se preparan las ventanas que salen en el video (teclas, clics, cámara).
            if (s.RecordKeys) keys = new KeystrokeOverlay(rect, screen);
            if (s.RecordClicks) clicks = new ClickRipples();
            if (s.RecordWebcam && !gif) cam = WebcamBubble.Show(rect, screen);
            string args = $"-hide_banner -y -f gdigrab -framerate {fps} -draw_mouse 1 -offset_x {rect.X} -offset_y {rect.Y} -video_size {rect.Width}x{rect.Height} -i desktop {FFmpeg.EncoderArgs()} -r {fps} \"{videoPath}\"";
            try
            {
                ff = Process.Start(new ProcessStartInfo(FFmpeg.Path, args)
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardError = true,
                });
                ff.ErrorDataReceived += (o, e) => { };
                ff.BeginErrorReadLine();
            }
            catch (Exception ex)
            {
                HUD.Toast("No se pudo empezar a grabar", "close", ex.Message);
                CleanupOverlays();
                return;
            }
            if (!gif) StartAudio();
            IsRecording = true;
            StartedAt = DateTime.Now;
            ShowFrame();
            ShowBar();
            StateChanged?.Invoke(true);
        }

        void StartAudio()
        {
            var s = Settings.Current;
            try
            {
                if (s.RecordMic)
                {
                    micPath = System.IO.Path.Combine(workDir, "mic.wav");
                    mic = new WasapiCapture();
                    micWriter = new WaveFileWriter(micPath, mic.WaveFormat);
                    mic.DataAvailable += (o, e) => micWriter?.Write(e.Buffer, 0, e.BytesRecorded);
                    mic.StartRecording();
                }
            }
            catch (Exception ex) { micPath = null; HUD.Toast("No se pudo usar el micrófono", "mic", ex.Message); }
            try
            {
                if (s.RecordSystemAudio)
                {
                    sysPath = System.IO.Path.Combine(workDir, "sistema.wav");
                    sys = new WasapiLoopbackCapture();
                    sysWriter = new WaveFileWriter(sysPath, sys.WaveFormat);
                    sys.DataAvailable += (o, e) => sysWriter?.Write(e.Buffer, 0, e.BytesRecorded);
                    sys.StartRecording();
                }
            }
            catch { sysPath = null; }
        }

        void StopAudio()
        {
            try { mic?.StopRecording(); } catch { }
            try { sys?.StopRecording(); } catch { }
            System.Threading.Thread.Sleep(150);
            try { micWriter?.Dispose(); } catch { }
            try { sysWriter?.Dispose(); } catch { }
            try { mic?.Dispose(); } catch { }
            try { sys?.Dispose(); } catch { }
            mic = null; sys = null; micWriter = null; sysWriter = null;
        }

        void ShowFrame()
        {
            var f = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                Topmost = true, ShowInTaskbar = false, ShowActivated = false, ResizeMode = ResizeMode.NoResize,
                Content = new Rectangle { Stroke = Theme.Brush(0xFF3B30), StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 4, 3 } },
            };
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
            var dot = new Ellipse { Width = 10, Height = 10, Fill = Theme.Brush(0xFF3B30), Margin = new Thickness(0, 0, 8, 0) };
            dot.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, 0.3, TimeSpan.FromSeconds(0.8)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
            sp.Children.Add(dot);
            timeLabel = UI.Text("00:00", 13, FontWeights.SemiBold);
            timeLabel.MinWidth = 46;
            sp.Children.Add(timeLabel);
            if (gif) { var g = UI.Text("GIF", 11.5, FontWeights.Bold, Theme.Accent); g.Margin = new Thickness(4, 0, 6, 0); sp.Children.Add(g); }
            var cancel = UI.IconBtn("trash", "Descartar", Cancel, 16);
            cancel.Margin = new Thickness(8, 0, 0, 0);
            sp.Children.Add(cancel);
            var stop = UI.Btn("Detener", Stop, "Primary", "stop");
            stop.Margin = new Thickness(6, 0, 0, 0);
            sp.Children.Add(stop);
            w.Content = new Border
            {
                Background = Brushes.White, CornerRadius = new CornerRadius(22), Padding = new Thickness(14, 7, 8, 7), Margin = new Thickness(12),
                BorderBrush = Theme.Brush(0x000000, 26), BorderThickness = new Thickness(1), Effect = UI.Shadow(16, 0.22, 3), Child = sp,
            };
            w.SourceInitialized += (o, e) => { Win.NoActivate(w); Win.Exclude(w); };
            w.Show();
            var size = Win.PhysicalSize(w);
            var wa = screen.WorkArea;
            int gap = (int)(6 * screen.Scale);
            int x = rect.X + (rect.Width - size.Width) / 2, y = rect.Bottom + gap;
            if (y + size.Height > wa.Bottom) y = rect.Top - size.Height - gap;
            if (y < wa.Top) y = wa.Bottom - size.Height - gap;
            x = Math.Max(wa.X + 4, Math.Min(wa.Right - size.Width - 4, x));
            Win.Move(w, x, y);
            bar = w;
            clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            clock.Tick += (o, e) => { var t = DateTime.Now - StartedAt; timeLabel.Text = $"{(int)t.TotalMinutes:00}:{t.Seconds:00}"; };
            clock.Start();
        }

        void CleanupOverlays()
        {
            clock?.Stop(); clock = null;
            try { bar?.Close(); } catch { }
            try { frame?.Close(); } catch { }
            bar = null; frame = null;
            keys?.Dispose(); keys = null;
            clicks?.Dispose(); clicks = null;
            cam?.CloseBubble(); cam = null;
        }

        public void Cancel()
        {
            cancelled = true;
            Stop();
        }

        public async void Stop()
        {
            if (!IsRecording) return;
            IsRecording = false;
            CleanupOverlays();
            StateChanged?.Invoke(false);
            var proc = ff; ff = null;
            await Task.Run(() =>
            {
                try { proc.StandardInput.Write("q"); proc.StandardInput.Flush(); } catch { }
                if (!proc.WaitForExit(8000)) { try { proc.Kill(); } catch { } }
                StopAudio();
            });
            if (cancelled) { TryDelete(workDir); HUD.Toast("Grabación descartada", "trash"); return; }
            if (!File.Exists(videoPath) || new FileInfo(videoPath).Length == 0) { HUD.Toast("No se pudo grabar", "close"); return; }
            HUD.Toast(gif ? "Creando el GIF…" : "Guardando la grabación…", "video", null, 1.5);
            string final = await Task.Run(() => Finalize());
            if (final == null) { HUD.Toast("No se pudo terminar la grabación", "close"); return; }
            Deliver(final, gif ? "GIF" : "Video");
        }

        string Finalize()
        {
            string name = FileNames.Next(gif ? "GIF de L" : "Grabación de L");
            if (gif)
            {
                string outGif = System.IO.Path.Combine(workDir, name + ".gif");
                return FFmpeg.Gif(videoPath, outGif, Math.Max(5, Settings.Current.GifFps), Math.Max(200, Settings.Current.GifMaxWidth));
            }
            var audio = new List<string>();
            if (micPath != null && File.Exists(micPath) && new FileInfo(micPath).Length > 100) audio.Add(micPath);
            if (sysPath != null && File.Exists(sysPath) && new FileInfo(sysPath).Length > 100) audio.Add(sysPath);
            string outMp4 = System.IO.Path.Combine(workDir, name + ".mp4");
            if (audio.Count == 0) { File.Move(videoPath, outMp4); return outMp4; }
            var sb = new StringBuilder($"-hide_banner -y -i \"{videoPath}\"");
            foreach (var a in audio) sb.Append($" -i \"{a}\"");
            if (audio.Count == 2) sb.Append(" -filter_complex \"[1:a][2:a]amix=inputs=2:duration=longest[a]\" -map 0:v -map \"[a]\"");
            else sb.Append(" -map 0:v -map 1:a");
            sb.Append($" -c:v copy -c:a aac -b:a 160k -shortest \"{outMp4}\"");
            var r = FFmpeg.Run(sb.ToString());
            if (r.code == 0 && File.Exists(outMp4)) return outMp4;
            File.Move(videoPath, outMp4);
            return outMp4;
        }

        void Deliver(string file, string kind)
        {
            var s = Settings.Current;
            History.Shared.AddFile(file, kind);
            string saved = null;
            if (s.RecAfterSave)
            {
                try
                {
                    saved = FileNames.Unique(s.SaveFolder, System.IO.Path.GetFileNameWithoutExtension(file), System.IO.Path.GetExtension(file));
                    File.Copy(file, saved, true);
                }
                catch (Exception ex) { saved = null; HUD.Toast("No se pudo guardar", "close", ex.Message); }
            }
            string usable = saved ?? file;
            if (s.RecAfterCopy)
            {
                try
                {
                    var data = new DataObject();
                    data.SetFileDropList(new System.Collections.Specialized.StringCollection { usable });
                    Clipboard.SetDataObject(data, true);
                }
                catch { }
            }
            if (s.RecAfterEditor && kind == "Video") { VideoEditorWindow.Open(usable); }
            if (s.RecAfterOverlay)
            {
                var thumb = kind == "GIF" ? Imaging.LoadThumb(usable, 480) : FFmpeg.Thumbnail(usable);
                QuickAccess.Shared.AddFile(usable, kind, thumb);
            }
            else HUD.Toast(kind == "GIF" ? "GIF listo" : "Grabación lista", "check", System.IO.Path.GetFileName(usable));
        }

        static void TryDelete(string dir) { try { Directory.Delete(dir, true); } catch { } }

        /// <summary>Para las pruebas: graba unos segundos de un área sin interfaz.</summary>
        public static string TestRecord(SD.Rectangle r, double seconds, int fps, string outPath)
        {
            r.Width -= r.Width % 2; r.Height -= r.Height % 2;
            string args = $"-hide_banner -y -f gdigrab -framerate {fps} -draw_mouse 1 -offset_x {r.X} -offset_y {r.Y} -video_size {r.Width}x{r.Height} -t {seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)} -i desktop {FFmpeg.EncoderArgs()} \"{outPath}\"";
            var res = FFmpeg.Run(args, 120000);
            return res.code == 0 && File.Exists(outPath) && new FileInfo(outPath).Length > 0 ? outPath : null;
        }
    }

    /// <summary>Muestra las teclas que pulsas mientras grabas.</summary>
    public sealed class KeystrokeOverlay : IDisposable
    {
        readonly Window w;
        readonly TextBlock text;
        readonly Native.LowLevelProc proc;
        IntPtr hook;
        readonly DispatcherTimer hide;

        public KeystrokeOverlay(SD.Rectangle area, ScreenInfo screen)
        {
            w = Win.Floating();
            text = new TextBlock { FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, FontFamily = Theme.Font };
            w.Content = new Border { Background = Theme.Brush(0x000000, 190), CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 8, 16, 8), Child = text, Margin = new Thickness(8) };
            w.SourceInitialized += (o, e) => { Win.NoActivate(w); Win.ClickThrough(w, true); };
            w.Opacity = 0;
            w.Show();
            hide = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) };
            hide.Tick += (o, e) => { hide.Stop(); w.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(200))); };
            this.area = area;
            proc = Hook;
            hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, proc, Native.GetModuleHandle(null), 0);
        }

        readonly SD.Rectangle area;

        IntPtr Hook(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0 && (wParam.ToInt32() == Native.WM_KEYDOWN || wParam.ToInt32() == Native.WM_SYSKEYDOWN))
            {
                var k = System.Runtime.InteropServices.Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam);
                ShowKey(k.vkCode);
            }
            return Native.CallNextHookEx(hook, code, wParam, lParam);
        }

        void ShowKey(uint vk)
        {
            if (vk is 0x10 or 0x11 or 0x12 or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5 or 0x5B or 0x5C) return;
            string s = "";
            if ((Native.GetAsyncKeyState(0x11) & 0x8000) != 0) s += "Ctrl+";
            if ((Native.GetAsyncKeyState(0x12) & 0x8000) != 0) s += "Alt+";
            if ((Native.GetAsyncKeyState(0x10) & 0x8000) != 0 && s.Length > 0) s += "Mayús+";
            if ((Native.GetAsyncKeyState(0x5B) & 0x8000) != 0) s += "Win+";
            s += vk == 0x20 ? "␣" : KeyNames.Name(vk);
            text.Text = s;
            w.BeginAnimation(UIElement.OpacityProperty, null);
            w.Opacity = 1;
            w.UpdateLayout();
            var size = Win.PhysicalSize(w);
            Win.Move(w, area.X + (area.Width - size.Width) / 2, area.Bottom - size.Height - 24);
            hide.Stop(); hide.Start();
        }

        public void Dispose()
        {
            if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
            try { w.Close(); } catch { }
        }
    }

    /// <summary>Círculos que muestran los clics mientras grabas.</summary>
    public sealed class ClickRipples : IDisposable
    {
        readonly Native.LowLevelProc proc;
        IntPtr hook;

        public ClickRipples()
        {
            proc = Hook;
            hook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, proc, Native.GetModuleHandle(null), 0);
        }

        IntPtr Hook(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0 && (wParam.ToInt32() == Native.WM_LBUTTONDOWN || wParam.ToInt32() == Native.WM_RBUTTONDOWN))
            {
                var m = System.Runtime.InteropServices.Marshal.PtrToStructure<Native.MSLLHOOKSTRUCT>(lParam);
                var pt = m.pt;
                Application.Current.Dispatcher.BeginInvoke(new Action(() => Ripple(pt.X, pt.Y)));
            }
            return Native.CallNextHookEx(hook, code, wParam, lParam);
        }

        static void Ripple(int x, int y)
        {
            var w = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, Topmost = true,
                ShowInTaskbar = false, ShowActivated = false, Width = 60, Height = 60, ResizeMode = ResizeMode.NoResize,
            };
            var c = new Ellipse { Fill = Theme.Brush(0xFFCC00, 110), Stroke = Theme.Brush(0xFFB000, 220), StrokeThickness = 2, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(0.3, 0.3) };
            w.Content = c;
            w.SourceInitialized += (o, e) => { Win.NoActivate(w); Win.ClickThrough(w, true); };
            w.Show();
            var size = Win.PhysicalSize(w);
            Win.Move(w, x - size.Width / 2, y - size.Height / 2);
            var grow = new DoubleAnimation(0.3, 1, TimeSpan.FromMilliseconds(380));
            ((ScaleTransform)c.RenderTransform).BeginAnimation(ScaleTransform.ScaleXProperty, grow);
            ((ScaleTransform)c.RenderTransform).BeginAnimation(ScaleTransform.ScaleYProperty, grow);
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(420));
            fade.Completed += (o, e) => { try { w.Close(); } catch { } };
            c.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        public void Dispose()
        {
            if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
        }
    }

    /// <summary>Burbuja redonda con la cámara (sale en la grabación).</summary>
    public class WebcamBubble : Window
    {
        Windows.Media.Capture.MediaCapture capture;
        Windows.Media.Capture.Frames.MediaFrameReader reader;
        readonly Image image = new Image { Stretch = Stretch.UniformToFill };
        WriteableBitmap wb;
        bool closing;

        public static WebcamBubble Show(SD.Rectangle area, ScreenInfo screen)
        {
            var b = new WebcamBubble();
            b.Show();
            var size = Win.PhysicalSize(b);
            Win.Move(b, area.Right - size.Width - (int)(16 * screen.Scale), area.Bottom - size.Height - (int)(16 * screen.Scale));
            b.StartCamera();
            return b;
        }

        WebcamBubble()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true;
            ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; Width = 190; Height = 190;
            var g = new Grid();
            g.Children.Add(new Ellipse { Fill = Theme.Brush(0x1C1C1E) });
            image.Clip = new EllipseGeometry(new Point(90, 90), 90, 90);
            image.Width = 180; image.Height = 180;
            g.Children.Add(image);
            g.Children.Add(new Ellipse { Stroke = Brushes.White, StrokeThickness = 3 });
            Content = new Border { Child = g, Margin = new Thickness(5), Effect = UI.Shadow(10, 0.3, 2) };
            MouseLeftButtonDown += (s, e) => { try { DragMove(); } catch { } };
            SourceInitialized += (s, e) => Win.NoActivate(this);
        }

        async void StartCamera()
        {
            try
            {
                capture = new Windows.Media.Capture.MediaCapture();
                await capture.InitializeAsync(new Windows.Media.Capture.MediaCaptureInitializationSettings
                {
                    StreamingCaptureMode = Windows.Media.Capture.StreamingCaptureMode.Video,
                    MemoryPreference = Windows.Media.Capture.MediaCaptureMemoryPreference.Cpu,
                    SharingMode = Windows.Media.Capture.MediaCaptureSharingMode.SharedReadOnly,
                });
                var source = capture.FrameSources.Values.FirstOrDefault(f => f.Info.SourceKind == Windows.Media.Capture.Frames.MediaFrameSourceKind.Color);
                if (source == null) throw new Exception("No hay cámara.");
                reader = await capture.CreateFrameReaderAsync(source, Windows.Media.MediaProperties.MediaEncodingSubtypes.Bgra8);
                reader.FrameArrived += (r, a) =>
                {
                    if (closing) return;
                    using var frame = r.TryAcquireLatestFrame();
                    var sb = frame?.VideoMediaFrame?.SoftwareBitmap;
                    if (sb == null) return;
                    using var conv = Windows.Graphics.Imaging.SoftwareBitmap.Convert(sb, Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied);
                    int w = conv.PixelWidth, h = conv.PixelHeight;
                    var buf = new Windows.Storage.Streams.Buffer((uint)(w * h * 4));
                    conv.CopyToBuffer(buf);
                    Windows.Security.Cryptography.CryptographicBuffer.CopyToByteArray(buf, out byte[] bytes);
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (closing || bytes == null) return;
                        if (wb == null || wb.PixelWidth != w || wb.PixelHeight != h) { wb = new WriteableBitmap(w, h, 96, 96, PixelFormats.Pbgra32, null); image.Source = wb; }
                        wb.WritePixels(new Int32Rect(0, 0, w, h), bytes, w * 4, 0);
                    }));
                };
                await reader.StartAsync();
            }
            catch (Exception ex)
            {
                HUD.Toast("No se pudo abrir la cámara", "webcam", ex.Message);
                CloseBubble();
            }
        }

        public async void CloseBubble()
        {
            closing = true;
            try { if (reader != null) await reader.StopAsync(); } catch { }
            try { reader?.Dispose(); capture?.Dispose(); } catch { }
            try { Close(); } catch { }
        }
    }
}
