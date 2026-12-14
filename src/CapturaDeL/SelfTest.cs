using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SD = System.Drawing;

namespace CapturaDeL
{
    /// <summary>
    /// Autoprueba: ejecuta cada función de verdad en Windows y guarda resultados y capturas de cada ventana.
    /// Uso: CapturaDeL.exe --selftest carpeta
    /// </summary>
    public static class SelfTest
    {
        class Result { public string Name { get; set; } public bool Ok { get; set; } public string Detail { get; set; } public long Ms { get; set; } }

        static string dir, shots;
        static readonly List<Result> results = new List<Result>();
        static BitmapSource sample;
        static string recorded;

        public static void Start(string outDir)
        {
            dir = outDir;
            shots = Path.Combine(dir, "pantallas");
            Directory.CreateDirectory(shots);
            var watchdog = new Thread(() =>
            {
                Thread.Sleep(TimeSpan.FromMinutes(9));
                results.Add(new Result { Name = "tiempo_agotado", Ok = false, Detail = "La autoprueba tardó demasiado." });
                Write();
                Environment.Exit(97);
            }) { IsBackground = true };
            watchdog.Start();
            Application.Current.Dispatcher.BeginInvoke(new Action(Run), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        static void T(string name, Func<string> body)
        {
            var sw = Stopwatch.StartNew();
            var r = new Result { Name = name };
            try { r.Detail = body(); r.Ok = true; }
            catch (Exception ex) { r.Ok = false; r.Detail = ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace; }
            r.Ms = sw.ElapsedMilliseconds;
            results.Add(r);
            Write();
        }

        static void Check(bool cond, string what) { if (!cond) throw new Exception("Falló: " + what); }

        static void Write()
        {
            try
            {
                File.WriteAllText(Path.Combine(dir, "resultados.json"), JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
                var lines = results.Select(r => $"{(r.Ok ? "OK   " : "FALLA")}  {r.Name}  ({r.Ms} ms)  {r.Detail?.Split('\n')[0]}");
                File.WriteAllLines(Path.Combine(dir, "resumen.txt"), lines);
            }
            catch { }
        }

        /// <summary>Imagen de una ventana WPF (también las que no salen en capturas de pantalla).</summary>
        static string Shot(Window w, string name)
        {
            App.Pump(350);
            w.UpdateLayout();
            double s = Win.Scale(w);
            var root = (FrameworkElement)w.Content;
            int pw = (int)Math.Ceiling(root.ActualWidth * s), ph = (int)Math.Ceiling(root.ActualHeight * s);
            Check(pw > 10 && ph > 10, $"{name}: la ventana tiene tamaño");
            var rtb = new RenderTargetBitmap(pw, ph, 96 * s, 96 * s, PixelFormats.Pbgra32);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                if (!w.AllowsTransparency) dc.DrawRectangle(w.Background ?? Brushes.White, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
                dc.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
            }
            rtb.Render(dv);
            string p = Path.Combine(shots, name + ".png");
            Imaging.Save(Imaging.ToBgra(rtb), p);
            return p;
        }

        static BitmapSource MakeSample()
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(240, 244, 255), Color.FromRgb(255, 240, 248), 45), null, new Rect(0, 0, 900, 560));
                dc.DrawRoundedRectangle(Brushes.White, new Pen(Theme.Line, 2), new Rect(60, 60, 780, 440), 18, 18);
                var tf = new Typeface("Segoe UI");
                dc.DrawText(new FormattedText("Captura de L para Windows", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 40, Brushes.Black, 1), new Point(100, 100));
                dc.DrawText(new FormattedText("Texto de prueba 2026 · Hola mundo", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 28, Theme.Brush(0x3A3A3C), 1), new Point(100, 170));
                for (int i = 0; i < 6; i++) dc.DrawEllipse(new SolidColorBrush(Theme.Hex(Theme.Palette[i])), null, new Point(140 + i * 110, 380), 36, 36);
            }
            return Imaging.Render(dv, 900, 560);
        }

        static void AddAll(EditorModel m)
        {
            double s = m.Scale;
            Annotation A(Tool t, double x0, double y0, double x1, double y1)
            {
                var a = m.NewAnnotation(t, new Point(x0, y0));
                a.End = new Point(x1, y1);
                return a;
            }
            m.Annotations.Add(A(Tool.Rect, 80, 80, 300, 160));
            m.Annotations.Add(A(Tool.FilledRect, 620, 70, 760, 120));
            m.Annotations.Add(A(Tool.Ellipse, 320, 60, 460, 140));
            m.Annotations.Add(A(Tool.Line, 80, 520, 300, 470));
            int i = 0;
            foreach (ArrowStyle st in Enum.GetValues(typeof(ArrowStyle)))
            {
                var a = A(Tool.Arrow, 480 + i * 90, 520, 540 + i * 90, 440);
                a.ArrowStyle = st;
                if (st == ArrowStyle.Curved) a.Control = Annotation.DefaultControl(a.Start, a.End);
                m.Annotations.Add(a);
                i++;
            }
            i = 0;
            foreach (TextStyle st in Enum.GetValues(typeof(TextStyle)))
            {
                var a = A(Tool.Text, 330 + (i % 2) * 260, 200 + (i / 2) * 50, 0, 0);
                a.TextStyle = st; a.FontSize = 22; a.Text = ToolInfo.Title(st) + " ñáé";
                a.Spans.Add(new TextSpan { Start = 0, Length = 3, Color = "#0A84FF", Italic = true, Underline = true });
                m.Annotations.Add(a);
                i++;
            }
            i = 0;
            foreach (BlurMode bm in Enum.GetValues(typeof(BlurMode)))
            {
                var a = A(Tool.Pixelate, 90 + i * 55, 330, 135 + i * 55, 420);
                a.BlurMode = bm;
                m.Annotations.Add(a);
                i++;
            }
            var spot = A(Tool.Spotlight, 610, 300, 840, 420);
            m.Annotations.Add(spot);
            foreach (CounterStyle cs in Enum.GetValues(typeof(CounterStyle)))
            {
                var a = m.NewAnnotation(Tool.Counter, new Point(320 + (int)cs * 60, 380));
                a.CounterStyle = cs;
                m.Annotations.Add(a);
            }
            var pen = m.NewAnnotation(Tool.Pencil, new Point(100, 200));
            for (int k = 0; k < 30; k++) pen.Points.Add(new Point(100 + k * 6, 200 + Math.Sin(k / 3.0) * 20));
            m.Annotations.Add(pen);
            var hl = m.NewAnnotation(Tool.Highlighter, new Point(100, 250));
            hl.Points.Add(new Point(300, 250));
            m.Annotations.Add(hl);
            var rot = A(Tool.Rect, 640, 150, 760, 230);
            rot.Rotation = 20;
            rot.Color = Theme.Hex(0x34C759);
            m.Annotations.Add(rot);
            var poly = A(Tool.Polygon, 40, 420, 120, 500);
            poly.Sides = 6; poly.Points = poly.PolygonVertices;
            m.Annotations.Add(poly);
            var star = A(Tool.Star, 130, 420, 210, 500);
            star.Sides = 7; star.Filled = true; star.Color = Theme.Hex(0xFFD60A);
            m.Annotations.Add(star);
            var mag = A(Tool.Magnifier, 760, 430, 880, 550);
            mag.Control = new Point(160, 120); mag.Zoom = 3;
            m.Annotations.Add(mag);
            m.Notify();
        }

        static void Run()
        {
            var S = Settings.Current;
            string tempSave = Path.Combine(dir, "guardado");
            Directory.CreateDirectory(tempSave);
            S.SaveFolder = tempSave;
            S.PlaySound = false;
            sample = MakeSample();
            Imaging.Save(sample, Path.Combine(shots, "00-muestra.png"));

            T("seguridad_tecla_P", () =>
            {
                Check(!HotkeyInfo.IsSafe(new Shortcut('P', Native.MOD_ALT | Native.MOD_SHIFT)), "la P no se permite");
                Check(!HotkeyInfo.IsSafe(new Shortcut('4', Native.MOD_SHIFT)), "sin Ctrl/Alt/Win no se permite");
                foreach (HotkeyAction a in Enum.GetValues(typeof(HotkeyAction)))
                {
                    var d = HotkeyInfo.Default(a);
                    if (d != null) { Check(HotkeyInfo.IsSafe(d), "atajo seguro: " + a); Check(d.Vk != 'P', "sin P: " + a); }
                }
                Check(EditorKeys.ActionFor(Key.P, ModifierKeys.None) == null, "la P no es tecla del editor");
                Check(EditorKeys.ActionFor(Key.R, ModifierKeys.None) == EditorKeyAction.Rect, "R = Rectángulo");
                Check(EditorKeys.ActionFor(Key.R, ModifierKeys.Control) == null, "Ctrl+R no es herramienta");
                var inc = EditorKeys.Get(EditorKeyAction.IncreaseSize);
                return $"Aumentar tamaño: {inc?.Label} (vk {inc?.Vk})";
            });

            T("ajustes_guardar_y_leer", () =>
            {
                string old = S.FilePrefix;
                S.FilePrefix = "Prueba";
                Settings.Save();
                Settings.Load();
                Check(Settings.Current.FilePrefix == "Prueba", "se guardó el ajuste");
                Settings.Current.FilePrefix = old;
                Settings.Current.SaveFolder = tempSave;
                Settings.Current.PlaySound = false;
                Settings.Save();
                S = Settings.Current;
                return Path.Combine(Settings.Folder, "ajustes.json");
            });

            T("atajos_globales", () =>
            {
                HotkeyManager.Shared.RegisterAll();
                int total = Enum.GetValues(typeof(HotkeyAction)).Cast<HotkeyAction>().Count(a => HotkeyInfo.Get(a) != null);
                int failed = HotkeyManager.Shared.Failed.Count;
                Check(total - failed >= 5, "se registraron los atajos");
                HotkeyManager.Shared.RegisterTemporary(0x0D, 0, () => { });
                HotkeyManager.Shared.UnregisterTemporary();
                return $"{total - failed} de {total} registrados" + (failed > 0 ? " · no disponibles: " + string.Join(", ", HotkeyManager.Shared.Failed) : "");
            });

            T("captura_de_pantalla", () =>
            {
                var w = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Width = 420, Height = 300, Left = 60, Top = 60, Topmost = true, Background = new SolidColorBrush(Color.FromRgb(255, 59, 48)), ShowInTaskbar = false };
                w.Content = new Border { Margin = new Thickness(60), Background = new SolidColorBrush(Color.FromRgb(10, 132, 255)) };
                w.Show(); w.Activate();
                App.Pump(600);
                Native.GetWindowRect(Win.Handle(w), out var r);
                var img = ScreenCapture.Capture(new SD.Rectangle(r.Left, r.Top, r.Width, r.Height));
                var hwndImg = ScreenCapture.CaptureWindow(Win.Handle(w));
                w.Close();
                Check(img != null && !Imaging.IsBlank(img), "la captura no está vacía");
                var px = Imaging.Pixels(img);
                int cx = img.PixelWidth / 2, cy = img.PixelHeight / 2, i = (cy * img.PixelWidth + cx) * 4;
                int b = px[i], g = px[i + 1], rr = px[i + 2];
                Imaging.Save(img, Path.Combine(shots, "01-captura-real.png"));
                Check(b > 200 && rr < 80, $"el centro es azul (R{rr} G{g} B{b})");
                int edge = (30 * img.PixelWidth + 30) * 4;
                Check(px[edge + 2] > 200, "el borde es rojo");
                var mons = ScreenCapture.Monitors();
                return $"{img.PixelWidth}×{img.PixelHeight} · pantallas: {mons.Count} · escala {mons[0].Scale:0.##} · ventana: {(hwndImg != null ? "ok" : "sin PrintWindow")}";
            });

            T("pantalla_completa", () =>
            {
                var m = ScreenCapture.Monitors().First(x => x.Primary);
                var img = ScreenCapture.Capture(m.Bounds, true);
                Check(img != null && img.PixelWidth == m.Bounds.Width, "captura del tamaño de la pantalla");
                Imaging.Save(Imaging.Scale(img, 0.5, 0.5), Path.Combine(shots, "02-pantalla-completa.png"));
                return $"{img.PixelWidth}×{img.PixelHeight}";
            });

            T("unidor_desplazamiento", () =>
            {
                int W = 60, PH = 3000, H = 400;
                var rnd = new Random(1);
                var page = new byte[W * PH];
                for (int y = 0; y < PH; y++) for (int x = 0; x < W; x++) page[y * W + x] = (byte)(y % 7 == 0 ? 255 : rnd.Next(256));
                byte[] Frame(int off)
                {
                    var f = new byte[W * 4 * H];
                    int body = H - 70;
                    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                        {
                            byte v = y < 40 ? (byte)(y == 5 ? 200 : 30) : y >= 40 + body ? (byte)((y - 40 - body) == 3 ? 10 : 90) : page[(off + y - 40) * W + x];
                            int k = (y * W + x) * 4; f[k] = v; f[k + 1] = v; f[k + 2] = v; f[k + 3] = 255;
                        }
                    return f;
                }
                var offs = new[] { 0, 0, 90, 200, 310, 430, 560, 700, 690, 820, 950, 1000, 1100, 1050, 980 };
                var (px, w, h) = ScrollingCapture.StitchFrames(offs.Select(o => (Frame(o), W, H)));
                Check(h == 40 + 980 + 330 + 30, $"alto final {h}");
                for (int y = 0; y < 980 + 330; y++) for (int x = 0; x < W; x++) if (px[((40 + y) * W + x) * 4] != page[y * W + x]) throw new Exception($"fila {y} distinta");
                return $"{w}×{h} exacto (baja, sube y retrocede al final)";
            });

            T("unidor_hoja_de_calculo", () =>
            {
                // Como Excel: filas de 20 px con líneas de cuadrícula, casi todas las celdas vacías (filas iguales entre sí),
                // número de fila a la izquierda y poco texto. Se baja de fila en fila (saltos de 20, 40, 60 px).
                int W = 120, PH = 3000, H = 400, RH = 20;
                var rnd = new Random(3);
                var page = new byte[W * PH];
                for (int y = 0; y < PH; y++)
                {
                    int row = y / RH, yy = y % RH;
                    bool text = row % 4 == 1;
                    for (int x = 0; x < W; x++)
                    {
                        byte v = 250;
                        if (yy == 0) v = 180;                                     // línea horizontal de la cuadrícula
                        else if (x % 24 == 0) v = 180;                            // líneas verticales
                        else if (x < 14 && yy >= 6 && yy <= 13) v = (byte)(((row * 37 + x * 11 + yy * 5) % 9) * 25);   // número de fila
                        else if (text && x > 30 && x < 70 && yy >= 6 && yy <= 13) v = (byte)rnd.Next(120);
                        page[y * W + x] = v;
                    }
                }
                byte[] Frame(int off)
                {
                    var f = new byte[W * 4 * H];
                    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                        {
                            byte v = page[(off + y) * W + x];
                            int k = (y * W + x) * 4; f[k] = v; f[k + 1] = v; f[k + 2] = v; f[k + 3] = 255;
                        }
                    return f;
                }
                var offs = new[] { 0, 0, 60, 120, 140, 200, 260, 320, 340, 400, 460, 520, 580, 600, 660 };
                var (px, w, h) = ScrollingCapture.StitchFrames(offs.Select(o => (Frame(o), W, H)));
                Check(h == 660 + H, $"alto final {h} (esperado {660 + H})");
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[(y * w + x) * 4] != page[y * W + x]) throw new Exception($"fila {y} distinta");
                // Vista previa en vivo: achicada y con la misma proporción.
                var st = new Stitcher();
                foreach (var o in offs) st.Add(Frame(o), W, H);
                var pv = st.ComposePreview(60, out int pw, out int ph, out bool up);
                Check(pv != null && pw == 60 && Math.Abs(ph - h / 2) <= 1 && !up, $"vista previa {pw}×{ph}");
                return $"{w}×{h} exacto; vista previa {pw}×{ph}";
            });

            T("unidor_pantalla_completa", () =>
            {
                // Toda la pantalla: una barra lateral fija (con dibujos) a la izquierda y la página que baja a la derecha.
                int W = 120, SB = 30, PH = 2400, H = 400;
                var rnd = new Random(2);
                var page = new byte[(W - SB) * PH];
                for (int y = 0; y < PH; y++) for (int x = 0; x < W - SB; x++) page[y * (W - SB) + x] = (byte)(y % 9 == 0 ? 255 : rnd.Next(256));
                var side = new byte[SB * H];
                for (int i = 0; i < side.Length; i++) side[i] = (byte)rnd.Next(256);
                byte[] Frame(int off)
                {
                    var f = new byte[W * 4 * H];
                    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                        {
                            byte v = x < SB ? side[y * SB + x] : y < 30 ? (byte)(y == 4 ? 220 : 40) : page[(off + y - 30) * (W - SB) + (x - SB)];
                            int k = (y * W + x) * 4; f[k] = v; f[k + 1] = v; f[k + 2] = v; f[k + 3] = 255;
                        }
                    return f;
                }
                var offs = new[] { 0, 0, 70, 160, 260, 380, 500, 640, 780, 900, 1000 };
                var (px, w, h) = ScrollingCapture.StitchFrames(offs.Select(o => (Frame(o), W, H)));
                Check(w == W - SB, $"sin la barra lateral fija (ancho {w})");
                Check(h == 30 + 1000 + 370, $"alto final {h}");
                for (int y = 0; y < 1000 + 370; y++) for (int x = 0; x < w; x++) if (px[((30 + y) * w + x) * 4] != page[y * (W - SB) + x]) throw new Exception($"fila {y} distinta");
                return $"{w}×{h} exacto con una barra fija al lado";
            });

            T("editor_color_recordado", () =>
            {
                // Rectángulo fucsia, luego flecha verde; al final se hace clic en el rectángulo (la barra muestra fucsia).
                // La próxima captura debe traer el verde: el último color que de verdad se usó.
                var fucsia = Theme.Hex(0xFF2D9A); var verde = Theme.Hex(0x22C55E);
                var m = new EditorModel(sample, 1);
                Check(m.Tool == Tool.Rect, "cada captura empieza con el Rectángulo");
                m.SetColor(fucsia);
                var r1 = m.NewAnnotation(Tool.Rect, new Point(10, 10)); r1.End = new Point(80, 60); m.Annotations.Add(r1);
                m.SetColor(verde);
                var a1 = m.NewAnnotation(Tool.Arrow, new Point(100, 10)); a1.End = new Point(160, 70); m.Annotations.Add(a1);
                m.Select(r1.Id);
                Check(m.Color == fucsia, "al elegir el rectángulo la barra muestra su color");
                m.SaveLast();
                var m2 = new EditorModel(sample, 1);
                Check(m2.Color == verde, $"la siguiente captura trae el verde (trajo {Theme.ToHex(m2.Color)})");
                return "verde recordado";
            });

            T("editor_exportar", () =>
            {
                var m = new EditorModel(sample, 1);
                AddAll(m);
                var plain = m.Export();
                Check(plain.PixelWidth == sample.PixelWidth && plain.PixelHeight == sample.PixelHeight, "sin fondo: mismo tamaño");
                Imaging.Save(plain, Path.Combine(shots, "03-editor-anotaciones.png"));
                m.BgKind = BGKind.Gradient; m.BgGradient = 11; m.Padding = 48; m.Shadow = 0.5; m.Corners = 12;
                var bg = m.Export();
                Check(bg.PixelWidth == sample.PixelWidth + 96, "con fondo: relleno a cada lado");
                Imaging.Save(bg, Path.Combine(shots, "04-editor-con-fondo.png"));
                m.BgKind = BGKind.Wallpaper; m.BgWallpaper = Backgrounds.Wallpapers().FirstOrDefault(); m.BgRatio = BGRatio.R16x9; m.Inset = 10; m.AutoBalance = true;
                var wall = m.Export();
                Check(Math.Abs((double)wall.PixelWidth / wall.PixelHeight - 16.0 / 9) < 0.02, "proporción 16:9");
                Imaging.Save(wall, Path.Combine(shots, "05-editor-fondo-pantalla.png"));
                m.BgKind = BGKind.Blurred; m.BgBlur = 2; m.BgRatio = BGRatio.Auto;
                Imaging.Save(m.Export(), Path.Combine(shots, "06-editor-desenfocado.png"));
                m.BgKind = BGKind.None;
                int n = m.Annotations.Count;
                m.Orient("right");
                Check(m.Image.PixelWidth == sample.PixelHeight, "girar a la derecha");
                m.Orient("left"); m.Orient("flipH"); m.Orient("flipH");
                m.EnterCrop(); m.CropDraft = new Rect(100, 50, 400, 300); m.ApplyCrop();
                Check(m.Image.PixelWidth == 400 && m.Image.PixelHeight == 300, "recorte");
                m.Undo();
                Check(m.Image.PixelWidth == sample.PixelWidth, "deshacer el recorte");
                m.Redo();
                Check(m.Image.PixelWidth == 400, "rehacer el recorte");
                m.ResizeImage(200, 150);
                Check(m.Image.PixelWidth == 200, "cambiar tamaño");
                m.Undo(); m.Undo();
                Check(m.Annotations.Count == n, "las anotaciones siguen");
                m.SelectedId = m.Annotations[0].Id; m.Duplicate();
                Check(m.Annotations.Count == n + 1, "duplicar");
                m.Delete(m.SelectedId.Value);
                Check(m.Annotations.Count == n, "eliminar");
                var firstId = m.Annotations[0].Id;
                m.BringToFront(firstId);
                Check(m.Annotations[m.Annotations.Count - 1].Id == firstId, "traer al frente");
                m.SendToBack(firstId);
                Check(m.Annotations[0].Id == firstId, "enviar al fondo");
                m.ToggleHidden(firstId);
                Check(m.Annotations[0].Hidden, "ocultar capa");
                m.ToggleHidden(firstId);
                Check(!m.Annotations[0].Hidden, "mostrar capa");
                foreach (var a in m.Annotations) { var b = a.Bounds(); Check(!double.IsNaN(b.Width), "límites de " + a.Tool); }
                Check(m.Annotations.Any(a => a.Hits(new Point(80, 120), 4, false)), "seleccionar con un clic");
                return $"{n} anotaciones · fondo {bg.PixelWidth}×{bg.PixelHeight}";
            });

            T("editor_nuevas_funciones", () =>
            {
                var m = new EditorModel(sample, 1);
                AddAll(m);
                int n = m.Annotations.Count;
                // Selección de varios, grupos y bloqueo.
                var a0 = m.Annotations[0]; var a1 = m.Annotations[2];
                m.SelectOnly(a0.Id); m.ToggleInSelection(a1.Id);
                Check(m.SelectionIds.Count == 2, "Ctrl+clic: dos elegidos");
                m.GroupSelection();
                Check(a0.GroupId != null && a0.GroupId == a1.GroupId, "agrupar");
                m.SelectOnly(a0.Id);
                Check(m.SelectionIds.Count == 2, "elegir uno elige su grupo");
                var p0 = a1.Start; m.MoveSelected(10, 0);
                Check(Math.Abs(m.Annotations.First(x => x.Id == a1.Id).Start.X - p0.X - 10) < 0.01, "el grupo se mueve junto");
                m.UngroupSelection();
                Check(a0.GroupId == null, "desagrupar");
                m.ToggleLock(a0.Id);
                Check(m.Annotations.First(x => x.Id == a0.Id).Locked, "bloquear");
                m.ToggleLock(a0.Id);
                // Copiar y pegar estilo.
                var red = m.Annotations.First(x => x.Tool == Tool.Rect && x.Rotation == 0);
                var green = m.Annotations.First(x => x.Tool == Tool.Rect && x.Rotation != 0);
                m.SelectOnly(green.Id); m.CopyStyle();
                m.SelectOnly(red.Id); m.PasteStyle();
                Check(m.Annotations.First(x => x.Id == red.Id).Color == green.Color, "pegar estilo");
                // Sombra de cada elemento: por defecto la de siempre; se quita y se guarda en el proyecto.
                Check(red.Shadow == 1 && EditorRender.AnnotationVisual(red, m, true).Effect != null, "los elementos traen su sombra");
                m.SelectOnly(red.Id); m.SetShadow(0, true);
                var redNow = m.Annotations.First(x => x.Id == red.Id);
                Check(redNow.Shadow == 0 && EditorRender.AnnotationVisual(redNow, m, true).Effect == null, "quitar la sombra de un elemento");
                Check(AnnotationData.From(redNow).ToAnnotation().Shadow == 0, "la sombra se guarda en el proyecto");
                m.Undo();
                Check(m.Annotations.First(x => x.Id == red.Id).Shadow == 1, "deshacer la sombra");
                m.SetShadow(1);
                // Tamaño de las figuras.
                var poly = m.Annotations.First(x => x.Tool == Tool.Polygon);
                m.SelectOnly(poly.Id);
                double before = m.ShapeSize;
                m.SetShapeSize(before * 2);
                Check(Math.Abs(m.ShapeSize - before * 2) < 1, "Tamaño del polígono");
                // Favoritos con todo (ángulo, forma, relleno).
                Settings.Current.Favorites.Clear();
                m.SelectOnly(green.Id); m.SaveFavorite();
                Check(Settings.Current.Favorites.Count == 1 && Settings.Current.Favorites[0].Template != null, "favorito guardado con el elemento");
                m.SelectedId = null;
                m.ApplyFavorite(Settings.Current.Favorites[0]);
                var d = m.NewAnnotation(Tool.Rect, new Point(10, 10)); d.End = new Point(60, 60);
                m.ApplyTemplate(d);
                Check(Math.Abs(d.Rotation - green.Rotation) < 0.01, "lo nuevo sale con el ángulo del favorito");
                // Un clic en el favorito: aparece en el lienzo con su tamaño.
                int nBefore = m.Annotations.Count;
                Check(m.InsertFavorite(Settings.Current.Favorites[0]), "insertar favorito");
                var ins = m.Annotations.Last();
                Check(m.Annotations.Count == nBefore + 1 && Math.Abs(ins.Rect.Width - green.Rect.Width) < 0.5
                      && Math.Abs(ins.Rect.Height - green.Rect.Height) < 0.5 && Math.Abs(ins.Rotation - green.Rotation) < 0.01
                      && ins.Color == green.Color && ins.Id != green.Id, "el favorito sale del mismo tamaño, color y ángulo");
                m.Undo();
                Settings.Current.Favorites.Clear();
                // La lupa se mueve sin llevarse su punto.
                var lupa = m.Annotations.FirstOrDefault(x => x.Tool == Tool.Magnifier && x.Control != null);
                if (lupa != null)
                {
                    var src = lupa.Control.Value; var st = lupa.Start;
                    m.SelectOnly(lupa.Id); m.MoveSelected(20, 15);
                    var lu = m.Annotations.First(x => x.Id == lupa.Id);
                    Check(lu.Control.Value == src && Math.Abs(lu.Start.X - st.X - 20) < 0.01, "la lupa se mueve sola, el punto se queda");
                    m.Undo();
                }
                // Orden de las herramientas.
                Check(m.ToolOrder[1] == Tool.Ellipse && m.ToolOrder[2] == Tool.Rect, "Círculo segundo y Rectángulo tercero");
                m.MoveTool(1, 4);
                Check(m.ToolOrder[4] == Tool.Ellipse, "mover una herramienta en la barra");
                m.ResetToolOrder();
                Check(m.ToolOrder[1] == Tool.Ellipse, "restablecer el orden");
                Check(m.ToolOrder.Last() == Tool.Image, "«Agregar imagen» también está en el orden");
                // Línea con puntos verdes.
                var ln = m.NewAnnotation(Tool.Line, new Point(0, 0)); ln.End = new Point(100, 0);
                ln.Points = new List<Point> { new Point(50, 40) };
                var sg = LineCurve.Segments(ln);
                Check(sg.Count == 2 && (sg[0][3] - new Point(50, 40)).Length < 0.01, "la parábola pasa por el punto verde");
                Check(LineCurve.Ghosts(ln).Count == 2, "puntitos «+» entre los puntos");
                Check(ln.Hits(new Point(50, 40), 2, false) && !ln.Hits(new Point(50, 0), 2, false), "se toca la curva, no la recta");
                var rm = LineCurve.Remap(ln, new Point(0, 0), new Point(200, 0));
                Check((rm[0] - new Point(100, 80)).Length < 0.01, "al mover un extremo la curva conserva su forma");
                Check((LineCurve.StraightSpot(ln, ln.Points[0]) - new Point(50, 0)).Length < 0.01, "doble clic: el punto vuelve a la recta");
                ln.Points.Add(new Point(80, -30));
                Check(LineCurve.Segments(ln).Count == 3, "curva suave por varios puntos");
                // Favoritos: activar y desactivar, sin repetir.
                m.Annotations.Add(ln); m.SelectOnly(ln.Id);
                int favBefore = Settings.Current.Favorites.Count;
                m.ToggleFavorite(ln.Id);
                Check(m.IsFavorite(ln.Id) && Settings.Current.Favorites.Count == favBefore + 1, "agregar a favoritos");
                m.ToggleFavorite(ln.Id);
                Check(!m.IsFavorite(ln.Id) && Settings.Current.Favorites.Count == favBefore, "quitar de favoritos (no se repite)");
                m.Annotations.Remove(ln);
                // La lupa crece sin mover su punto.
                var lupa2 = m.Annotations.FirstOrDefault(x => x.Tool == Tool.Magnifier && x.Control != null);
                if (lupa2 != null)
                {
                    var c0 = lupa2.Control.Value; var lc = lupa2.Clone();
                    lc.ScaleBy(1.5, lc.Pivot);
                    double sw0 = lupa2.Rect.Width / lupa2.Zoom;
                    Check(lc.Control.Value == c0 && Math.Abs(lc.Rect.Width / lc.Zoom - sw0) < 0.01, "Tamaño de la lupa: el lugar ampliado no se mueve ni cambia");
                }
                // Lupa y estrella dibujadas.
                Imaging.Save(m.Export(), Path.Combine(shots, "07-editor-lupa-poligonos.png"));
                // Recortar con espacio extra.
                int w0 = m.Image.PixelWidth, h0 = m.Image.PixelHeight;
                double rx = red.Start.X;
                m.EnterCrop(); m.CropDraft = new Rect(-50, 0, w0 + 50, h0 + 80); m.ApplyCrop();
                Check(m.Image.PixelWidth == w0 + 50 && m.Image.PixelHeight == h0 + 80, "espacio extra al recortar");
                Check(Math.Abs(m.Annotations.First(x => x.Id == red.Id).Start.X - rx - 50) < 0.01, "las anotaciones se corren con el espacio");
                m.Undo();
                Check(m.Image.PixelWidth == w0, "deshacer el espacio extra");
                // Imagen que se puede volver a editar.
                string file = Path.Combine(dir, "proyecto.png");
                Imaging.Save(m.Export(), file);
                ProjectStore.Save(m, file);
                var pd = ProjectStore.Load(file);
                Check(pd != null && pd.Annotations.Count == n, "proyecto guardado con sus anotaciones");
                var m2 = new EditorModel(sample, 1);
                m2.Restore(pd);
                Check(m2.Annotations.Count == n && m2.Annotations.Any(x => x.Tool == Tool.Magnifier), "vuelven las anotaciones editables");
                Check(HistoryText.Normalize("Acción Ñandú") == "accion nandu", "búsqueda sin tildes");
                return $"{n} anotaciones · grupos, bloqueo, estilo, tamaño, favoritos, espacio extra y proyectos";
            });

            T("editor_141_sellos_formulas", () =>
            {
                var m = new EditorModel(sample, 1);
                // Fórmulas en LaTeX (MathJax dentro de la app).
                var t0 = DateTime.Now;
                var fs = Formula.GetNow("\\frac{x^2}{3}+\\sqrt{a}\\le\\lim_{x\\to 2}\\text{Área}");
                double ms = (DateTime.Now - t0).TotalMilliseconds;
                Check(fs != null, "MathJax cargó (" + (Formula.LastError ?? "ok") + ")");
                Check(fs.Error == null && fs.Box.Width > 100 && !fs.Geometry.Bounds.IsEmpty, "la fórmula se convierte en trazos");
                var bad = Formula.GetNow("\\frac{x");
                Check(bad != null && bad.Error != null, "aviso cuando falta una llave: " + bad?.Error);
                var fid = m.NewFormula(new Point(40, 30));
                Check(m.SetFormula(fid, "\\frac{x^2-4}{x-2}", true) == null, "poner la fórmula");
                var fa = m.Annotations.First(x => x.Id == fid);
                Check(fa.Bounds().Width > 20 && fa.Bounds().Height > 20, "la fórmula tiene tamaño");
                Check(m.SetFormula(fid, "\\frac{x", true) != null && fa.Text == "\\frac{x^2-4}{x-2}", "si está incompleta queda la última buena");
                m.NewFormula(new Point(5, 5)); m.RemoveEmptyFormulas();
                Check(m.Annotations.Count(x => x.Tool == Tool.Formula) == 1, "se quitan las fórmulas vacías");
                // Sellos.
                m.StampGlyph = "checkmark"; m.PlaceStamp(new Point(300, 80));
                m.StampGlyph = "🤔"; m.PlaceStamp(new Point(380, 80));
                m.StampGlyph = "exclamationmark.triangle.fill"; m.PlaceStamp(new Point(460, 80));
                Check(m.Annotations.Count(x => x.Tool == Tool.Stamp) == 3, "sellos puestos");
                var st = m.Annotations.First(x => x.Tool == Tool.Stamp);
                Check(Math.Abs(st.Bounds().Width - Stamps.Side(st)) < 0.01 && st.Hits(st.Start, 2, false), "el sello se puede tocar");
                // Globo de diálogo.
                var tx = m.NewAnnotation(Tool.Text, new Point(60, 150)); tx.Text = "¡Mira aquí!";
                m.Add(tx); m.SelectOnly(tx.Id); m.SetTextStyle(TextStyle.Bubble);
                Check(tx.TextStyle == TextStyle.Bubble && tx.Control.HasValue, "globo con colita");
                var tb = new Rect(tx.Start, EditorRender.TextSize(tx));
                Check(EditorRender.BubbleTail(tb, 10, tx.Control.Value, tx.FontSize) != null, "la colita apunta afuera");
                // Paso a paso.
                for (int i = 0; i < 3; i++) m.Add(m.NewAnnotation(Tool.Counter, new Point(120 + i * 140, 260 + (i % 2) * 40)));
                m.SetCounterArrows(true);
                Imaging.Save(m.Export(), Path.Combine(shots, "08-sellos-formula-globo.png"));
                // Cuentagotas.
                int colors = m.CustomColors.Count;
                var red0 = m.NewAnnotation(Tool.Rect, new Point(10, 10)); red0.End = new Point(60, 60); red0.Tool = Tool.FilledRect; red0.Color = Color.FromRgb(12, 200, 90);
                m.Add(red0);
                m.SampleColor(new Point(35, 35));
                Check(Math.Abs(m.Color.R - 12) < 8 && Math.Abs(m.Color.G - 200) < 8 && Math.Abs(m.Color.B - 90) < 8, $"cuentagotas: toma el color ({Theme.ToHex(m.Color)})");
                // Unir capturas.
                int w0 = m.Image.PixelWidth, h0 = m.Image.PixelHeight, n0 = m.Annotations.Count;
                m.Join(new List<BitmapSource> { m.Image }, true);
                Check(m.Image.PixelWidth == w0 * 2 && m.Image.PixelHeight == h0, "unir al lado");
                Check(m.Annotations.Count(x => x.Tool == Tool.Image) == 2 && m.Annotations.Count == n0 + 2, "las capturas unidas son imágenes que se mueven");
                Check(!Imaging.IsBlank(m.PixelSource().img), "ocultar y la lupa ven las imágenes unidas");
                m.Undo();
                m.Join(new List<BitmapSource> { m.Image, m.Image }, false);
                Check(m.Image.PixelHeight == h0 * 3 && m.Annotations.Count(x => x.Tool == Tool.Image) == 3, "unir debajo (dos)");
                var low = m.Annotations.Last(x => x.Tool == Tool.Image);
                low.Move(0, -h0 * 2);
                Check(Math.Abs(low.Rect.Y) < 0.5, "una imagen unida se puede subir");
                m.Undo();
                Check(m.Image.PixelWidth == w0 && m.Image.PixelHeight == h0 && m.Annotations.Count == n0, "deshacer la unión");
                // Globo: la colita entra en la caja (sin hueco).
                var tailG = EditorRender.BubbleTail(tb, 10, tx.Control.Value, tx.FontSize);
                var inner = tb; inner.Inflate(-12, -12);
                Check(tailG != null && tailG.Bounds.IntersectsWith(inner), "la colita se une a la caja");
                // Flechas del paso a paso: transparencia y color.
                m.SetCounterLinkOpacity(0.35); m.SetCounterLinkColor(Color.FromRgb(0, 122, 255));
                Check(Math.Abs(m.CounterLinkOpacity - 0.35) < 0.001 && m.CounterLinkColor.HasValue, "flechas con transparencia y color");
                m.SetCounterLinkColor(null); m.SetCounterLinkOpacity(0.9);
                // El orden de la barra trae las herramientas nuevas junto a su vecina.
                var ord = m.ToolOrder;
                Check(ord.IndexOf(Tool.Formula) == ord.IndexOf(Tool.Text) + 1 && ord.Contains(Tool.TextGrab), "herramientas nuevas en la barra");
                return $"fórmula en {ms:0} ms · sellos, globo, paso a paso, cuentagotas y unir";
            });

            T("editor_143_recorte_letra_alinear", () =>
            {
                var m = new EditorModel(sample, 1);
                // Cuentagotas (herramienta): toma el color y lo muestra (sin guardarlo solo).
                var g = m.NewAnnotation(Tool.Rect, new Point(10, 10)); g.End = new Point(60, 60); g.Tool = Tool.FilledRect; g.Color = Color.FromRgb(200, 30, 120);
                m.Add(g);
                int before = m.CustomColors.Count;
                m.Tool = Tool.Eyedropper;
                m.Eyedrop(new Point(35, 35));
                Check(m.PickedColor.HasValue && Math.Abs(m.PickedColor.Value.R - 200) < 8 && Math.Abs(m.PickedColor.Value.B - 120) < 8, "cuentagotas: toma el color");
                Check(m.CustomColors.Count == before, "no se guarda solo");
                m.SavePickedColor();
                Check(m.CustomColors.Count >= before, "se guarda en «Mis colores» si se pide");
                m.Annotations.Remove(g);
                m.Tool = Tool.Select;
                // Unir y recortar una de las imágenes.
                int w0 = m.Image.PixelWidth, h0 = m.Image.PixelHeight;
                m.Join(new List<BitmapSource> { sample }, true);
                var joined = m.Annotations.Last(x => x.Tool == Tool.Image);
                Check(m.Annotations.First(x => x.Tool == Tool.Image).Locked && !joined.Locked, "la captura queda fija y la unida se puede mover");
                Check(m.CropHintId == joined.Id, "la imagen unida muestra «Recortar imagen» resaltado");
                m.BeginImageCrop(joined.Id);
                Check(m.ImageCropId == joined.Id, "doble clic: recortar la imagen");
                var full0 = joined.FullImageRect;
                joined.ImageCrop = new Rect(0.25, 0, 0.5, 1);
                joined.Start = new Point(full0.X + full0.Width * 0.25, full0.Y);
                joined.End = new Point(full0.X + full0.Width * 0.75, full0.Bottom);
                Check(Math.Abs(joined.VisibleImage.PixelWidth - sample.PixelWidth / 2) <= 2, "la imagen recortada muestra solo su parte");
                Check((joined.FullImageRect.TopLeft - full0.TopLeft).Length < 0.5, "el recorte no mueve la imagen");
                // Texto con otro tipo de letra (todo) y una parte con otra.
                var tx = m.NewAnnotation(Tool.Text, new Point(40, 300)); tx.Text = "Tipo de letra";
                m.Add(tx); m.SelectOnly(tx.Id);
                double w1 = EditorRender.TextSize(tx).Width;
                m.SetTextFont("Georgia");
                Check(tx.FontName == "Georgia" && m.TextFontName == "Georgia", "tipo de letra de todo el texto");
                tx.Spans.Add(new TextSpan { Start = 0, Length = 4, Font = "Consolas" });
                Check(EditorRender.TextSize(tx).Width != w1, "el tipo de letra cambia el texto");
                double h1 = EditorRender.TextSize(tx).Height;
                tx.Spans.Add(new TextSpan { Start = 5, Length = 2, Size = tx.FontSize * 2 });
                Check(EditorRender.TextSize(tx).Height > h1 + 5, "tamaño propio de unas palabras");
                // Alinear y repartir.
                var r1 = m.NewAnnotation(Tool.Rect, new Point(100, 420)); r1.End = new Point(160, 460); m.Add(r1);
                var r2 = m.NewAnnotation(Tool.Rect, new Point(230, 470)); r2.End = new Point(300, 520); m.Add(r2);
                var r3 = m.NewAnnotation(Tool.Rect, new Point(520, 430)); r3.End = new Point(560, 480); m.Add(r3);
                m.SetSelection(r1.Id, new[] { r1.Id, r2.Id, r3.Id });
                Check(m.AlignCount == 3, "tres para alinear");
                m.Align(EditorModel.AlignMode.Top);
                Check(Math.Abs(r1.Rect.Top - r2.Rect.Top) < 0.5 && Math.Abs(r2.Rect.Top - r3.Rect.Top) < 0.5, "alinear arriba");
                m.Align(EditorModel.AlignMode.SpreadX);
                double gap1 = r2.Rect.Left - r1.Rect.Right, gap2 = r3.Rect.Left - r2.Rect.Right;
                Check(Math.Abs(gap1 - gap2) < 0.5, "mismo espacio entre ellos");
                m.ImageCropId = joined.Id;
                Imaging.Save(m.Export(), Path.Combine(shots, "09-recorte-letra-alinear.png"));
                m.ImageCropId = null;
                // Al elegir otra herramienta, las imágenes quedan fijas (también al volver a Mover).
                m.Tool = Tool.Arrow;
                m.Tool = Tool.Select;
                Check(m.Annotations.Where(x => x.Tool == Tool.Image).All(x => x.Locked), "las imágenes quedan fijas como fondo");
                // Captura larga: PDF con páginas.
                var tall = Imaging.Render(new DrawingVisual(), 400, 1500);
                string pdf = Path.Combine(dir, "larga.pdf");
                int pages = PdfWriter.WriteImagePages(pdf, tall, 1);
                var head = File.ReadAllBytes(pdf);
                Check(pages == 3 && head.Length > 100 && head[0] == '%' && head[1] == 'P', $"PDF de la captura larga ({pages} páginas)");
                // Texto en el ícono de la barra: la T.
                Check(ToolInfo.Icon(Tool.Text) == "text" && ToolInfo.Toolbar.Contains(Tool.Eyedropper), "cuentagotas en la barra");
                // Anotar en video: una flecha entre 0.5 s y 1.5 s.
                string marksInfo = "sin FFmpeg";
                if (FFmpeg.Available)
                {
                    string src = Path.Combine(dir, "prueba-video.mp4"), outv = Path.Combine(dir, "prueba-marcas.mp4");
                    var mk = FFmpeg.RunAsync($"-hide_banner -y -f lavfi -i testsrc=size=640x360:rate=25 -t 2 -pix_fmt yuv420p \"{src}\"").GetAwaiter().GetResult();
                    var vm = new VideoMarksModel { VideoSize = new Size(640, 360), Duration = 2 };
                    vm.Marks.Add(new VideoMark { Kind = VideoMarkKind.Arrow, Start = new Point(400, 100), End = new Point(200, 250), Color = Colors.Red, From = 0.5, To = 1.5 });
                    vm.Marks.Add(new VideoMark { Kind = VideoMarkKind.Text, Start = new Point(40, 40), Text = "Mira aquí", Color = Colors.Blue, From = 0, To = 2 });
                    vm.Marks.Add(new VideoMark { Kind = VideoMarkKind.Zoom, Start = new Point(100, 80), End = new Point(300, 200), From = 1, To = 1.8 });
                    vm.Marks[1].AnimIn = VideoMarkAnim.Up; vm.Marks[1].AnimOut = VideoMarkAnim.Right;
                    // Dibujo hecho con el editor de imágenes (todas sus herramientas) como capa del video.
                    var em = new EditorModel(Imaging.Render(new DrawingVisual(), 640, 360), 1);
                    em.Annotations.Add(new Annotation { Tool = Tool.Star, Start = new Point(500, 250), End = new Point(580, 330), Color = Colors.Orange });
                    var ov = em.RenderOverlay();
                    Check(ov.PixelWidth == 640 && ov.PixelHeight == 360, "capa del editor de imágenes para el video");
                    vm.Marks.Add(new VideoMark { Kind = VideoMarkKind.Layer, Layer = ov, LayerBox = new Rect(460, 210, 160, 140), From = 0.2, To = 1.6, AnimIn = VideoMarkAnim.Fade, AnimOut = VideoMarkAnim.Down, Fade = 0.5 });
                    var ap = vm.Appearance(vm.Marks[0], 0.6);
                    var mid = vm.Appearance(vm.Marks[0], 1.0);
                    Check(ap.alpha > 0 && ap.alpha < 1 && mid.alpha == 1, "las anotaciones entran y salen suave");
                    var tm = vm.Marks[1];
                    vm.DragHandle(tm, tm.Copy(), 0, new Point(tm.Start.X + 420, tm.Start.Y));
                    Check(tm.Size > 1.5, "el texto del video se agranda por su esquina");
                    var res = vm.Export(src, outv, 0, 2, true).GetAwaiter().GetResult();
                    Check(res != null && new FileInfo(outv).Length > 1000, "video con anotaciones");
                    Imaging.Save(vm.Frame(vm.Marks[0], 640, 360), Path.Combine(shots, "10-marca-video.png"));
                    // Cortar el video: trozos, imán, deshacer y un hueco negro (con audio).
                    string srcA = Path.Combine(dir, "prueba-audio.mp4"), cutOut = Path.Combine(dir, "prueba-cortes.mp4");
                    FFmpeg.RunAsync($"-hide_banner -y -f lavfi -i testsrc=size=640x360:rate=25 -f lavfi -i sine=frequency=440:duration=2 -t 2 -pix_fmt yuv420p -c:a aac -shortest \"{srcA}\"").GetAwaiter().GetResult();
                    var cm = new VideoCutModel();
                    cm.Reset(2);
                    Check(cm.Cut(1.0) && cm.Segments.Count == 2, "cortar el video en dos");
                    bool mag = Settings.Current.VideoMagnet;
                    Settings.Current.VideoMagnet = true;
                    cm.Selected = cm.Segments[0].Id;
                    cm.DeleteSelected();
                    Check(cm.Segments.Count == 1 && Math.Abs(cm.Total - 1.0) < 0.01 && cm.Segments[0].Position == 0, "con imán, al borrar un trozo se pegan");
                    Check(cm.Undo() && cm.Segments.Count == 2, "deshacer el corte");
                    int segsAntes = cm.Segments.Count;
                    double tot0 = cm.Total;
                    cm.Insert(cm.Segments[0], 0.5);
                    Check(cm.Segments.Count == segsAntes + 2 && Math.Abs(cm.Total - tot0 - 1.0) < 0.01, "pegar un trozo en el cabezal (Ctrl+V)");
                    cm.Undo();
                    // Congelar, velocidad y transición: el video armado dura lo que dice la línea de tiempo.
                    cm.Freeze(0.5, 0.5);
                    Check(cm.Segments.Any(x => x.FreezeAt != null && Math.Abs(x.Length - 3) < 0.01), "congelar la imagen 3 s");
                    cm.Selected = cm.Segments.First(x => x.FreezeAt == null).Id;
                    cm.SetSpeed(2);
                    Check(cm.AddTransition(0.5) && cm.ActiveTransitions().Count == 1 && cm.Dip(cm.ActiveTransitions()[0].at) > 0.99, "transición entre tramos");
                    string cutOut2 = Path.Combine(dir, "prueba-congelar.mp4");
                    double expect = cm.Total;
                    var cres2 = cm.Build(srcA, cutOut2, new Size(640, 360), false).GetAwaiter().GetResult();
                    double cd2 = cres2 == null ? 0 : FFmpeg.Duration(cutOut2);
                    Check(cres2 != null && Math.Abs(cd2 - expect) < 0.4, $"video con congelado, velocidad y transición ({cd2:0.00} s de {expect:0.00} s)");
                    var js = cm.Junctions();
                    var trMv = cm.ActiveTransitions()[0].tr;
                    var otro = js.FirstOrDefault(j => j.after != trMv.After);
                    if (otro.after != Guid.Empty)
                    {
                        cm.MoveTransition(trMv.Id, otro.after);
                        Check(cm.ActiveTransitions().Count == 1 && Math.Abs(cm.ActiveTransitions()[0].at - otro.at) < 0.01, "arrastrar la transición a otro corte");
                    }
                    cm.Undo(); cm.Undo(); cm.Undo();
                    // Música de fondo: un tono de prueba puesto desde el segundo 0.5, mezclado y del largo del video.
                    string tono = Path.Combine(dir, "tono.mp3");
                    FFmpeg.Run($"-hide_banner -y -f lavfi -i sine=frequency=440:duration=6 -c:a libmp3lame \"{tono}\"");
                    if (!File.Exists(tono)) FFmpeg.Run($"-hide_banner -y -f lavfi -i sine=frequency=440:duration=6 \"{Path.ChangeExtension(tono, ".wav")}\"");
                    if (!File.Exists(tono)) tono = Path.ChangeExtension(tono, ".wav");
                    var pk = VideoCutModel.ReadPeaks(tono);
                    Check(pk.Length > 50, $"forma de onda de la música ({pk.Length} picos)");
                    cm.Snapshot();
                    cm.Music = new VideoMusic { Path = tono, Duration = 6, Position = 0.5, SrcStart = 1, SrcEnd = 5, Volume = 0.6, FadeIn = 0.3, FadeOut = 0.5 };
                    Check(!cm.IsOriginal && Math.Abs(cm.Music.VolumeAt(0.5 + 0.15, cm.Total) - 0.3) < 0.01 && cm.Music.VolumeAt(0.2, cm.Total) == 0, "volumen y fundido de la música");
                    string conMusica = Path.Combine(dir, "prueba-musica.mp4");
                    double expM = cm.Total;
                    var mres = cm.Build(srcA, conMusica, new Size(640, 360), true).GetAwaiter().GetResult();
                    double md = mres == null ? 0 : FFmpeg.Duration(conMusica);
                    Check(mres != null && Math.Abs(md - expM) < 0.4 && VideoCutModel.HasAudio(conMusica), $"video con música de fondo, aun sin el audio del video ({md:0.00} s de {expM:0.00} s)");
                    cm.MusicSelected = true;
                    Check(cm.DeleteSelected() && cm.Music == null && cm.Undo() && cm.Music != null, "quitar la música y deshacer");
                    cm.Undo();
                    Check(cm.Music == null, "deshacer hasta antes de la música");
                    Check(Program.FilesToOpen(new[] { conMusica }).Count == 1, "«Abrir con» acepta videos");
                    // Cámara del zoom: entra suave, viaja al zoom pegado y vuelve suave.
                    var cam = new VideoMarksModel { VideoSize = new Size(640, 360), Duration = 4 };
                    cam.Marks.Add(new VideoMark { Kind = VideoMarkKind.Zoom, Start = new Point(0, 0), End = new Point(320, 180), From = 0.5, To = 1.5, Fade = 0.4 });
                    cam.Marks.Add(new VideoMark { Kind = VideoMarkKind.Zoom, Start = new Point(320, 180), End = new Point(640, 360), From = 1.5, To = 2.5, Fade = 0.4 });
                    var c0 = cam.Camera(0.2); var c1 = cam.Camera(0.7); var c2 = cam.Camera(1.2); var c3 = cam.Camera(1.7); var c4 = cam.Camera(3);
                    Check(c0.Width == 640 && c1.Width < 640 && c1.Width > 320 && Math.Abs(c2.Width - 320) < 1 && c3.X > 0 && c3.X < 320 && Math.Abs(c3.Width - 320) < 1 && c4.Width == 640,
                        "el zoom se acerca, se mueve al siguiente y se aleja suave");
                    var cam2 = new VideoMarksModel { VideoSize = new Size(640, 360), Duration = 6 };
                    cam2.Marks.Add(new VideoMark { Kind = VideoMarkKind.Zoom, Start = new Point(0, 0), End = new Point(320, 180), From = 1, To = 5, Fade = 0.3, FadeOut = 2 });
                    Check(Math.Abs(cam2.Camera(1.4).Width - 320) < 1 && Math.Abs(cam2.Camera(2.9).Width - 320) < 1 && cam2.Camera(4).Width > 330 && cam2.Camera(4).Width < 630,
                        "acercar rápido, quedarse fijo y alejar lento");
                    Settings.Current.VideoMagnet = mag;
                    cm.Segments[1].Position = 1.5;
                    var cres = cm.Build(srcA, cutOut, new Size(640, 360), false).GetAwaiter().GetResult();
                    double cd = cres == null ? 0 : FFmpeg.Duration(cutOut);
                    Check(cres != null && Math.Abs(cd - 2.5) < 0.35, $"video con cortes y un hueco ({cd:0.00} s)");
                    marksInfo = "video con anotaciones";
                }
                return "cuentagotas, recorte de imagen, tipo de letra, alinear, PDF y " + marksInfo;
            });

            T("ventana_editor", () =>
            {
                var w = EditorWindow.Open(sample, 1, true);
                AddAll(w.M);
                w.M.SelectedId = w.M.Annotations.First(a => a.Tool == Tool.Arrow).Id;
                w.M.Tool = Tool.Select;
                w.M.NotifyOptions();
                Shot(w, "10-editor");
                w.M.Tool = Tool.Text; w.M.SelectedId = null; w.M.NotifyOptions();
                Shot(w, "11-editor-texto");
                // Paleta del clic derecho (movible) sobre la estrella.
                var star = w.M.Annotations.First(a => a.Tool == Tool.Star);
                w.M.SelectOnly(star.Id); w.M.NotifyOptions();
                var cv = (EditorCanvas)typeof(EditorWindow).GetField("canvas", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(w);
                cv.ShowPalette(star, true, null);
                App.Pump(400);
                Check(QuickPalette.Current != null, "aparece la paleta del clic derecho");
                Shot(QuickPalette.Current, "11b-paleta-estrella");
                QuickPalette.CloseCurrent();
                var mag = w.M.Annotations.First(a => a.Tool == Tool.Magnifier);
                w.M.SelectOnly(mag.Id); w.M.NotifyOptions();
                Shot(w, "11c-editor-lupa");
                w.M.SelectedId = null; w.M.NotifyOptions();
                w.M.EnterCrop();
                Shot(w, "12-editor-recorte");
                w.M.CancelCrop();
                w.M.BgKind = BGKind.Gradient; w.M.NotifyOptions();
                Shot(w, "13-editor-fondo");
                w.M.BgKind = BGKind.None; w.M.NotifyOptions();
                int cards = QuickAccess.Shared.Cards.Count;
                w.Park(true);
                App.Pump(400);
                Check(w.IsParked, "se minimiza a tarjeta");
                Check(QuickAccess.Shared.Cards.Count == cards + 1, "aparece la tarjeta del editor");
                var card = QuickAccess.Shared.Cards[0];
                Shot(card, "14-tarjeta-editor");
                w.Reopen();
                App.Pump(300);
                Check(!w.IsParked && w.IsVisible, "se vuelve a abrir desde la tarjeta");
                w.Discard();
                App.Pump(200);
                return "ventana, tarjeta y reapertura";
            });

            T("capas_y_texto_girado", () =>
            {
                bool oldLayers = Settings.Current.EditorLayers;
                Settings.Current.EditorLayers = true;
                var w = EditorWindow.Open(sample, 1, true);
                AddAll(w.M);
                var t = w.M.NewAnnotation(Tool.Text, new Point(560, 470));
                t.Text = "Texto girado"; t.FontSize = 30; t.Rotation = -12;
                w.M.Add(t);
                var p0 = t.Pivot;
                Check(t.Hits(p0, 4, true), "el texto girado se puede seleccionar");
                w.M.SelectedId = t.Id;
                t.Move(-40, -20);
                Check(t.Pivot != p0, "el texto se mueve");
                w.M.Tool = Tool.Select;
                w.M.NotifyOptions();
                Shot(w, "15-editor-capas");
                w.M.SendToBack(t.Id);
                Check(w.M.Annotations[0].Id == t.Id, "capa al fondo");
                w.M.BringToFront(t.Id);
                Check(w.M.Annotations[w.M.Annotations.Count - 1].Id == t.Id, "capa al frente");
                w.Discard();
                App.Pump(200);
                Settings.Current.EditorLayers = oldLayers;
                return $"{w.M.Annotations.Count} capas · texto a {t.Rotation}°";
            });

            T("ctrl_s_guarda_y_cierra", () =>
            {
                var w = EditorWindow.Open(sample, 1, true);
                App.Pump(200);
                int cards = QuickAccess.Shared.Cards.Count;
                int files = Directory.GetFiles(Settings.Current.SaveFolder).Length;
                typeof(EditorWindow).GetMethod("SaveAndClose", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(w, null);
                App.Pump(400);
                Check(!w.IsVisible, "el editor se cierra");
                Check(QuickAccess.Shared.Cards.Count == cards, "no aparece tarjeta de acceso rápido");
                Check(!QuickAccess.Shared.Cards.Any(c => c.Editor == w), "sin tarjeta del editor");
                Check(Directory.GetFiles(Settings.Current.SaveFolder).Length == files + 1, "se guardó el archivo");
                return "guardado y cerrado sin tarjeta";
            });

            T("ventana_ajustes", () =>
            {
                var w = PreferencesWindow.ShowPane(PrefPane.General);
                int k = 20;
                foreach (PrefPane p in Enum.GetValues(typeof(PrefPane)))
                {
                    w.Select(p);
                    Shot(w, $"{k++}-ajustes-{PreferencesWindow.PaneTitle(p).ToLowerInvariant().Replace(' ', '-')}");
                }
                w.Close();
                return "todas las secciones";
            });

            T("selector_de_area", () =>
            {
                SelectionResult got = null;
                SelectionOverlay.Present(SelectionMode.Area, r => got = r);
                App.Pump(500);
                var ov = Application.Current.Windows.OfType<OverlayWindow>().FirstOrDefault();
                Check(ov != null, "se abre el selector");
                Shot(ov, "30-selector");
                ov.View.Key(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(ov), 0, Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent });
                App.Pump(300);
                Check(got != null && got.Cancelled, "Esc cancela");
                Check(!SelectionOverlay.IsOpen, "se cierra");
                return "abre, se ve y cancela";
            });

            T("tarjeta_acceso_rapido", () =>
            {
                var c = QuickAccess.Shared.Add(sample, 1);
                App.Pump(400);
                Shot(c, "31-tarjeta");
                c.CloseCard();
                App.Pump(300);
                return "ok";
            });

            T("fijar_en_pantalla", () =>
            {
                var p = PinWindow.Show(sample, 1, null, null);
                App.Pump(400);
                Check(PinWindow.All.Contains(p), "se fija");
                Shot(p, "32-fijada");
                p.SetLocked(true);
                PinWindow.UnlockAll();
                PinWindow.CloseAll();
                App.Pump(200);
                Check(PinWindow.All.Count == 0, "se cierra");
                return "ok";
            });

            T("aviso", () =>
            {
                HUD.Toast("Copiado al portapapeles", "copy", "Prueba de aviso");
                App.Pump(400);
                var t = Application.Current.Windows.OfType<Window>().LastOrDefault(x => x.IsVisible && x.Content is Border && x.AllowsTransparency);
                Check(t != null, "se muestra el aviso");
                Shot(t, "33-aviso");
                return "ok";
            });

            T("portapapeles", () =>
            {
                Check(Imaging.CopyToClipboard(sample), "copiar");
                App.Pump(200);
                var back = Imaging.ImageFromClipboard();
                Check(back != null && back.PixelWidth == sample.PixelWidth, "pegar la misma imagen");
                return $"{back.PixelWidth}×{back.PixelHeight}";
            });

            T("despues_de_capturar", () =>
            {
                S.AfterAnnotate = false; S.AfterShowOverlay = true; S.AfterSave = true; S.AfterCopy = true; S.AfterPin = false;
                int cards = QuickAccess.Shared.Cards.Count;
                int files = Directory.GetFiles(tempSave).Length;
                int hist = History.Shared.Items.Count;
                CaptureController.Deliver(sample, 1, false);
                App.Pump(500);
                Check(Directory.GetFiles(tempSave).Length == files + 1, "se guardó en la carpeta");
                Check(QuickAccess.Shared.Cards.Count == cards + 1, "aparece la tarjeta");
                Check(History.Shared.Items.Count == hist + 1, "se agregó al historial");
                Check(Imaging.ImageFromClipboard() != null, "quedó en el portapapeles");
                QuickAccess.Shared.CloseAll();
                App.Pump(300);
                S.AfterAnnotate = true; S.AfterSave = true; S.AfterCopy = true;
                return "guardar + copiar + tarjeta + historial";
            });

            T("sombra_de_ventana", () =>
            {
                var s2 = CaptureController.WithShadow(sample, 1);
                Check(s2.PixelWidth > sample.PixelWidth, "agrega margen para la sombra");
                Imaging.Save(s2, Path.Combine(shots, "07-ventana-con-sombra.png"));
                return $"{s2.PixelWidth}×{s2.PixelHeight}";
            });

            T("historial", () =>
            {
                History.Shared.AddImage(sample);
                HistoryWindow.ShowWindow();
                App.Pump(500);
                var w = Application.Current.Windows.OfType<HistoryWindow>().First();
                Shot(w, "34-historial");
                w.Close();
                return $"{History.Shared.Items.Count} elementos";
            });

            T("texto_ocr", () =>
            {
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, 900, 200));
                    dc.DrawText(new FormattedText("Captura OCR 2026 Windows", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 56, Brushes.Black, 1), new Point(30, 60));
                }
                var img = Imaging.Render(dv, 900, 200);
                var task = Ocr.Recognize(img);
                var sw = Stopwatch.StartNew();
                while (!task.IsCompleted && sw.ElapsedMilliseconds < 30000) App.Pump(100);
                Check(task.IsCompleted, "el OCR responde");
                var text = task.Result;
                Check(text != null, "hay motor de OCR");
                Check(text.Contains("2026") || text.IndexOf("Captura", StringComparison.OrdinalIgnoreCase) >= 0, $"lee el texto («{text}»)");
                return text;
            });

            T("grabacion_video_y_gif", () =>
            {
                Check(FFmpeg.Available, "ffmpeg incluido en " + FFmpeg.Path);
                string enc = FFmpeg.VideoEncoder;
                var w = new Window { Width = 640, Height = 360, Left = 40, Top = 40, Topmost = true, WindowStyle = WindowStyle.None, ShowInTaskbar = false, Background = Brushes.White };
                var label = UI.Text("Grabando 0", 40, FontWeights.Bold);
                label.HorizontalAlignment = HorizontalAlignment.Center;
                w.Content = label;
                w.Show();
                App.Pump(400);
                Native.GetWindowRect(Win.Handle(w), out var r);
                string mp4 = Path.Combine(dir, "prueba.mp4");
                var task = System.Threading.Tasks.Task.Run(() => RecordingController.TestRecord(new SD.Rectangle(r.Left, r.Top, r.Width, r.Height), 3, 15, mp4));
                int n = 0;
                var sw = Stopwatch.StartNew();
                while (!task.IsCompleted && sw.ElapsedMilliseconds < 60000) { label.Text = "Grabando " + (n++); App.Pump(100); }
                w.Close();
                Check(task.IsCompleted && task.Result != null, "se grabó el video");
                double dur = FFmpeg.Duration(mp4);
                Check(dur > 1.5, $"duración {dur:0.0} s");
                string gif = FFmpeg.Gif(mp4, Path.Combine(dir, "prueba.gif"), 15, 640);
                Check(gif != null && new FileInfo(gif).Length > 1000, "se creó el GIF");
                var thumb = FFmpeg.Thumbnail(mp4);
                Check(thumb != null, "miniatura del video");
                Imaging.Save(thumb, Path.Combine(shots, "08-miniatura-video.png"));
                recorded = mp4;
                return $"codificador {enc} · {dur:0.0} s · GIF {new FileInfo(gif).Length / 1024} KB";
            });

            T("editor_de_video", () =>
            {
                Check(recorded != null, "hay un video");
                VideoEditorWindow.Open(recorded);
                App.Pump(1500);
                var w = Application.Current.Windows.OfType<VideoEditorWindow>().First();
                Shot(w, "35-editor-video");
                var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var cm = (VideoCutModel)typeof(VideoEditorWindow).GetField("cut", bf).GetValue(w);
                Check(cm.Segments.Count == 1, "el video empieza en un solo trozo");
                cm.Cut(cm.Total / 2);
                typeof(VideoEditorWindow).GetMethod("ToggleTool", bf).Invoke(w, new object[] { TimelineTool.Trim });
                App.Pump(600);
                Shot(w, "35b-editor-video-cortes");
                typeof(VideoEditorWindow).GetMethod("Escape", bf).Invoke(w, null);
                App.Pump(200);
                Check(cm.Segments.Count == 2 && cm.Tool == TimelineTool.None && w.IsVisible, "Esc apaga la herramienta y no cierra el editor");
                w.Close();
                return "ok";
            });

            T("bandeja", () =>
            {
                var t = new Tray();
                int items = t.MenuItemCount;
                t.Dispose();
                Check(items >= 15, $"menú con {items} opciones");
                return $"{items} opciones";
            });

            T("bienvenida", () =>
            {
                var w = OnboardingWindow.ShowWindow();
                Shot(w, "36-bienvenida");
                w.Close();
                return "ok";
            });

            T("guardar_jpg_y_png", () =>
            {
                string p1 = Path.Combine(tempSave, "x.png"), p2 = Path.Combine(tempSave, "x.jpg");
                Imaging.Save(sample, p1); Imaging.Save(sample, p2);
                Check(Imaging.Load(p1)?.PixelWidth == sample.PixelWidth, "PNG");
                Check(Imaging.Load(p2)?.PixelWidth == sample.PixelWidth, "JPG");
                return "ok";
            });

            HotkeyManager.Shared.UnregisterAll();
            Write();
            int fails = results.Count(r => !r.Ok);
            Application.Current.Shutdown(fails);
        }
    }
}
