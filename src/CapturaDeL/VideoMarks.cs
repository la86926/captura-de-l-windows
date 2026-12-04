using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CapturaDeL
{
    // ---------- Anotaciones en el video (flechas, rectángulos y textos que aparecen entre dos segundos) ----------

    public enum VideoMarkKind { Arrow, Rect, Text, Zoom, Layer }

    /// <summary>Cómo entra y sale una marca: de golpe, desvaneciéndose o subiendo suave.</summary>
    public enum VideoMarkAnim { None, Fade, Up, Down, Left, Right }

    public static class VideoMarkAnims
    {
        public static readonly VideoMarkAnim[] All = { VideoMarkAnim.None, VideoMarkAnim.Fade, VideoMarkAnim.Up, VideoMarkAnim.Down, VideoMarkAnim.Left, VideoMarkAnim.Right };
        public static string Title(this VideoMarkAnim a) => a switch
        {
            VideoMarkAnim.None => "Sin efecto", VideoMarkAnim.Fade => "Desvanecer", VideoMarkAnim.Up => "Subir",
            VideoMarkAnim.Down => "Bajar", VideoMarkAnim.Left => "Hacia la izquierda", _ => "Hacia la derecha"
        };
        /// <summary>Hacia dónde se mueve (y crece hacia abajo). «Subir» al entrar llega subiendo y al salir se va subiendo.</summary>
        public static Vector Motion(this VideoMarkAnim a) => a switch
        {
            VideoMarkAnim.Up => new Vector(0, -1), VideoMarkAnim.Down => new Vector(0, 1),
            VideoMarkAnim.Left => new Vector(-1, 0), VideoMarkAnim.Right => new Vector(1, 0), _ => new Vector(0, 0)
        };
    }

    public class VideoMark
    {
        public Guid Id = Guid.NewGuid();
        public VideoMarkKind Kind;
        public Point Start, End;          // en píxeles del video (origen arriba-izquierda)
        public string Text = "Texto";
        public Color Color;
        public double From, To;           // segundos
        public double Size = 1;           // texto: tamaño (1 = el normal)
        public VideoMarkAnim AnimIn = VideoMarkAnim.Fade, AnimOut = VideoMarkAnim.Fade;
        /// <summary>¿Tiene entrada o salida suave? (el zoom siempre se acerca y se aleja suave)</summary>
        public bool HasRamps => Kind == VideoMarkKind.Zoom || AnimIn != VideoMarkAnim.None || AnimOut != VideoMarkAnim.None;
        public double Fade = 0.4;         // segundos de la entrada (zoom: lo que tarda en acercarse)
        public double FadeOut = 0.4;      // segundos de la salida (zoom: lo que tarda en alejarse)
        public BitmapSource Layer;        // dibujo hecho en el editor de imágenes (del tamaño del video)
        public Rect LayerBox;
        public List<Annotation> LayerAnnotations = new List<Annotation>();
        public VideoMark Copy() => (VideoMark)MemberwiseClone();
    }

    public class VideoMarksModel
    {
        public readonly List<VideoMark> Marks = new List<VideoMark>();
        public Guid? Selected;
        public bool Editing;
        /// <summary>Herramienta elegida (null = ninguna: solo elegir y mover; así no se crea nada sin querer).</summary>
        public VideoMarkKind? Kind;
        /// <summary>Zoom que se está viendo de verdad en el video (su marco no se dibuja).</summary>
        public Guid? ZoomPreviewing;
        public Color Color = Theme.Hex(0xFF2D2D);
        public double Current, Duration = 1;
        public bool Playing;
        public Action TogglePlay = () => { };
        /// <summary>Abre el editor de imágenes sobre el fotograma (null = dibujo nuevo; si no, ese dibujo para cambiarlo).</summary>
        public Action<VideoMark> OpenEditor = _ => { };

        /// <summary>Entrada y salida de las marcas nuevas (se recuerdan).</summary>
        /// <summary>Entrada y salida de las marcas nuevas (se recuerdan; por defecto, desvanecer).</summary>
        public VideoMarkAnim AnimIn
        {
            get => Enum.TryParse(Settings.Current.VideoMarkAnimIn, out VideoMarkAnim a) ? a : VideoMarkAnim.Fade;
            set { Settings.Current.VideoMarkAnimIn = value.ToString(); Settings.Save(); }
        }
        public VideoMarkAnim AnimOut
        {
            get => Enum.TryParse(Settings.Current.VideoMarkAnimOut, out VideoMarkAnim a) ? a : VideoMarkAnim.Fade;
            set { Settings.Current.VideoMarkAnimOut = value.ToString(); Settings.Save(); }
        }
        /// <summary>Se está mirando el video (reproduciendo o moviendo el cabezal): el zoom se ve ampliado, no su marco.</summary>
        public bool PreviewZoom = true;
        public double FadeOutSeconds
        {
            get => Settings.Current.VideoMarkFadeOut <= 0 ? FadeSeconds : Settings.Current.VideoMarkFadeOut;
            set { Settings.Current.VideoMarkFadeOut = value; Settings.Save(); }
        }
        /// <summary>Se está ajustando el marco de un zoom con el mouse (mientras tanto se ve el marco, no el zoom).</summary>
        public bool AdjustingZoom;

        /// <summary>Entrada y salida de una marca en segundos, que siempre caben en su duración.</summary>
        public (double fin, double fout) Ramps(VideoMark m, double? length = null)
        {
            double len = Math.Max(0.02, length ?? (m.To - m.From));
            double fi = Math.Max(0.01, m.Fade), fo = Math.Max(0.01, m.FadeOut);
            if (fi + fo > len) { double s = len / (fi + fo); fi *= s; fo *= s; }
            return (fi, fo);
        }

        public double FadeSeconds
        {
            get => Settings.Current.VideoMarkFade <= 0 ? 0.4 : Settings.Current.VideoMarkFade;
            set { Settings.Current.VideoMarkFade = value; Settings.Save(); }
        }

        /// <summary>Cuánto se ve (0…1) y cuánto baja (0…1 del recorrido) en el tiempo t, según su entrada y salida.</summary>
        public (double alpha, double dx, double dy) Appearance(VideoMark m, double t)
        {
            if (t < m.From - 0.001 || t > m.To + 0.001) return (0, 0, 0);
            var (fi, fo) = Ramps(m);
            double tin = t - m.From, tout = m.To - t;
            double Ease(double x) { x = Math.Min(1, Math.Max(0, x)); return x * x * (3 - 2 * x); }
            if (tin < fi && m.AnimIn != VideoMarkAnim.None)
            {
                double e = Ease(tin / fi); var u = m.AnimIn.Motion();
                return (e, -u.X * (1 - e) * SlideX, -u.Y * (1 - e) * SlideY);
            }
            if (tout < fo && m.AnimOut != VideoMarkAnim.None)
            {
                double e = Ease(tout / fo); var u = m.AnimOut.Motion();
                return (e, u.X * (1 - e) * SlideX, u.Y * (1 - e) * SlideY);
            }
            return (1, 0, 0);
        }

        /// <summary>Cuánto se corre al entrar o salir moviéndose.</summary>
        public double SlideX => VideoSize.Width * 0.04;
        public double SlideY => VideoSize.Height * 0.05;
        public Size VideoSize = new Size(1920, 1080);
        public event Action Changed;

        public static readonly uint[] Colors = { 0xFF2D2D, 0xFF9500, 0xFFCC00, 0x34C759, 0x0A84FF, 0xAF52DE, 0xFFFFFF, 0x1C1C1E };

        public VideoMark SelectedMark => Marks.FirstOrDefault(m => m.Id == Selected);
        public double LineWidth => Math.Max(3, VideoSize.Width / 280);
        public double FontSize => Math.Max(16, VideoSize.Width / 26);

        public bool Visible(VideoMark m) => Current >= m.From - 0.001 && Current <= m.To + 0.001;
        public void Notify() => Changed?.Invoke();

        public void Add(VideoMark m) { Marks.Add(m); Selected = m.Id; Notify(); }

        public void DeleteSelected()
        {
            var s = SelectedMark;
            if (s == null) return;
            Marks.Remove(s);
            Selected = null;
            Notify();
        }

        /// <summary>La anotación del editor de imágenes que dibuja esta marca (mismo aspecto).</summary>
        public Annotation AnnotationOf(VideoMark m)
        {
            var a = new Annotation
            {
                Tool = m.Kind == VideoMarkKind.Arrow ? Tool.Arrow : m.Kind == VideoMarkKind.Rect ? Tool.Rect : Tool.Text,
                Start = m.Start, End = m.End, Color = m.Color, Width = LineWidth, Radius = LineWidth * 2,
            };
            if (m.Kind == VideoMarkKind.Text)
            {
                a.Text = string.IsNullOrEmpty(m.Text) ? " " : m.Text;
                a.FontSize = FontSize * Math.Max(0.2, m.Size);
                a.TextStyle = TextStyle.Box;
            }
            return a;
        }

        static Rect RectOf(VideoMark m) => new Rect(m.Start, m.End);

        /// <summary>Zoom: el rectángulo con la proporción del video (lo que se verá en toda la pantalla).</summary>
        // ---------- Cámara del zoom (se acerca, se mueve y se aleja suave) ----------

        /// <summary>Puntos de la cámara: (segundo, lo que se ve). Un zoom entra suave desde lo que se veía (todo el video
        /// o el zoom anterior si está pegado), se queda y sale suave al video completo; si el siguiente empieza justo
        /// donde termina este, la cámara viaja de uno al otro sin alejarse.</summary>
        public List<(double t, Rect r)> CameraKeys(Guid? skip = null)
        {
            var full = new Rect(0, 0, VideoSize.Width, VideoSize.Height);
            var zs = Marks.Where(q => q.Kind == VideoMarkKind.Zoom && q.Id != skip).OrderBy(q => q.From).ToList();
            var keys = new List<(double t, Rect r)> { (0, full) };
            Rect cur = full;
            double lastEnd = -1;
            for (int i = 0; i < zs.Count; i++)
            {
                var z = zs[i];
                var zr = ZoomRect(z);
                double from = Math.Max(z.From, keys[keys.Count - 1].t);
                double to = Math.Max(from + 0.02, z.To);
                // Acercar (entrada) y alejar (salida), cada uno con su tiempo; en medio la imagen queda fija con zoom.
                bool chainedOut = i + 1 < zs.Count && zs[i + 1].From <= to + 0.05;
                var rr = Ramps(z, chainedOut ? (to - from) * 2 : to - from);
                double fi = Math.Max(0.05, rr.fin);
                double fo = Math.Max(0.05, rr.fout);
                bool chainedIn = lastEnd >= 0 && z.From <= lastEnd + 0.05;
                double reached = Math.Min(to, from + fi);
                keys.Add((from, chainedIn ? cur : full));
                keys.Add((reached, zr));
                if (chainedOut)
                    keys.Add((Math.Max(reached, Math.Min(to, zs[i + 1].From)), zr));   // se queda hasta que empieza el siguiente
                else
                {
                    keys.Add((Math.Max(reached, to - fo), zr));
                    keys.Add((to, full));
                }
                cur = zr; lastEnd = to;
            }
            return keys;
        }

        public static Rect Lerp(Rect a, Rect b, double k) =>
            new Rect(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k, a.Width + (b.Width - a.Width) * k, a.Height + (b.Height - a.Height) * k);

        /// <summary>Lo que muestra la cámara en el segundo t (todo el video si no hay zoom).</summary>
        public Rect Camera(double t, Guid? skip = null)
        {
            var keys = CameraKeys(skip);
            if (t <= keys[0].t) return keys[0].r;
            for (int i = 1; i < keys.Count; i++)
            {
                if (t > keys[i].t) continue;
                var (ta, ra) = keys[i - 1];
                var (tb, rb) = keys[i];
                double span = tb - ta;
                if (span <= 0.0005) return rb;
                double k = (t - ta) / span;
                k = k * k * (3 - 2 * k);
                return Lerp(ra, rb, k);
            }
            return keys[keys.Count - 1].r;
        }

        /// <summary>Expresión de FFmpeg con el valor de la cámara en el tiempo T (curva suave entre sus puntos).</summary>
        string CameraExpr(List<(double t, Rect r)> keys, Func<Rect, double> get, string T)
        {
            string ci(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);
            string e = ci(get(keys[keys.Count - 1].r));
            for (int i = keys.Count - 1; i >= 1; i--)
            {
                var (ta, ra) = keys[i - 1];
                var (tb, rb) = keys[i];
                double va = get(ra), vb = get(rb), span = tb - ta;
                string seg;
                if (Math.Abs(va - vb) < 1e-9 || span <= 0.0005) seg = ci(span <= 0.0005 ? vb : va);
                else
                {
                    string K = $"clip(({T}-{ci(ta)})/{ci(span)},0,1)";
                    seg = $"({ci(va)}+({ci(vb - va)})*{K}*{K}*(3-2*{K}))";
                }
                e = $"if(lt({T},{ci(tb)}),{seg},{e})";
            }
            return $"if(lt({T},{ci(keys[0].t)}),{ci(get(keys[0].r))},{e})";
        }

        public Rect ZoomRect(VideoMark m)
        {
            var r = RectOf(m);
            double ar = VideoSize.Width / Math.Max(1, VideoSize.Height);
            double w = Math.Max(r.Width, r.Height * ar), h = w / ar;
            w = Math.Min(w, VideoSize.Width); h = Math.Min(h, VideoSize.Height);
            double x = r.X + r.Width / 2 - w / 2, y = r.Y + r.Height / 2 - h / 2;
            x = Math.Min(Math.Max(0, x), VideoSize.Width - w); y = Math.Min(Math.Max(0, y), VideoSize.Height - h);
            return new Rect(x, y, Math.Max(16, w), Math.Max(16, h));
        }

        /// <summary>Tiradores de la marca elegida (para agrandarla o achicarla por sus extremos).</summary>
        public List<Point> Handles(VideoMark m)
        {
            switch (m.Kind)
            {
                case VideoMarkKind.Layer: return new List<Point>();
                case VideoMarkKind.Arrow: return new List<Point> { m.Start, m.End };
                case VideoMarkKind.Text: { var b = Box(m); return new List<Point> { b.BottomRight }; }
                default:
                    {
                        var r = m.Kind == VideoMarkKind.Zoom ? ZoomRect(m) : RectOf(m);
                        return new List<Point> { r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft };
                    }
            }
        }

        /// <summary>Jala el tirador i (de la marca como estaba al empezar) hasta p.</summary>
        public void DragHandle(VideoMark m, VideoMark orig, int i, Point p)
        {
            switch (orig.Kind)
            {
                case VideoMarkKind.Layer: break;
                case VideoMarkKind.Arrow:
                    if (i == 0) m.Start = p; else m.End = p;
                    break;
                case VideoMarkKind.Text:
                    {
                        // La esquina agranda o achica la letra.
                        var b = Box(orig);
                        double f = Math.Max(0.2, Math.Min(8, (p.X - orig.Start.X) / Math.Max(1, b.Width)));
                        m.Size = Math.Max(0.25, Math.Min(6, orig.Size * f));
                        break;
                    }
                default:
                    {
                        var r = orig.Kind == VideoMarkKind.Zoom ? ZoomRect(orig) : RectOf(orig);
                        var opposite = new[] { r.BottomRight, r.BottomLeft, r.TopLeft, r.TopRight }[i];
                        m.Start = opposite; m.End = p;
                        break;
                    }
            }
            Notify();
        }

        /// <summary>Caja que ocupa (para tocarla).</summary>
        public Rect Box(VideoMark m)
        {
            var a = AnnotationOf(m);
            if (m.Kind == VideoMarkKind.Text) return new Rect(m.Start, EditorRender.TextSize(a));
            if (m.Kind == VideoMarkKind.Zoom) return ZoomRect(m);
            if (m.Kind == VideoMarkKind.Layer) { var lb = m.LayerBox; lb.Offset(m.Start.X, m.Start.Y); return lb; }
            var r = a.Rect; r.Inflate(LineWidth * 3, LineWidth * 3);
            return r;
        }

        public VideoMark Hit(Point p)
        {
            for (int i = Marks.Count - 1; i >= 0; i--)
            {
                var m = Marks[i];
                if (!Visible(m) || m.Id == ZoomPreviewing) continue;
                var box = Box(m);
                var b = box; b.Inflate(8, 8);
                if (!b.Contains(p)) continue;
                // El zoom suele tapar casi todo: se toma por su borde (o entero si ya está elegido), así se dibuja encima.
                if (m.Kind == VideoMarkKind.Zoom && m.Id != Selected)
                {
                    double band = Math.Max(LineWidth * 4, 20);
                    if (box.Width > band * 2 && box.Height > band * 2)
                    {
                        var inner = box; inner.Inflate(-band, -band);
                        if (inner.Contains(p)) continue;
                    }
                }
                return m;
            }
            return null;
        }

        public void Draw(DrawingContext dc, VideoMark m)
        {
            if (m.Kind == VideoMarkKind.Layer)
            {
                // Lo dibujado en el editor de imágenes.
                if (m.Layer != null) dc.DrawImage(m.Layer, new Rect(m.Start.X, m.Start.Y, m.Layer.PixelWidth, m.Layer.PixelHeight));
                return;
            }
            if (m.Kind != VideoMarkKind.Zoom) { EditorRender.Draw(dc, AnnotationOf(m), null); return; }
            // En el editor solo se ve el marco de lo que se ampliará (en el video exportado se acerca de verdad).
            var r = ZoomRect(m);
            dc.DrawRectangle(null, new Pen(Brushes.White, LineWidth * 0.8) { DashStyle = new DashStyle(new double[] { 3, 2 }, 0) }, r);
            var ft = new FormattedText($" Zoom ×{(VideoSize.Width / Math.Max(1, r.Width)).ToString("0.0", CultureInfo.InvariantCulture)} ", CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), FontSize * 0.5, Brushes.White, 1.0);
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(140, 0, 0, 0)), null, new Rect(r.X + LineWidth, r.Y + LineWidth, ft.Width, ft.Height));
            dc.DrawText(ft, new Point(r.X + LineWidth, r.Y + LineWidth));
        }

        /// <summary>Imagen transparente del tamaño del video con una marca (para ponerla encima al exportar).</summary>
        /// <summary>Dibuja la marca como se ve en el instante t (con su entrada y salida).</summary>
        public void DrawAnimated(DrawingContext dc, VideoMark m, double t)
        {
            if (m.Kind == VideoMarkKind.Zoom) { if (m.Id != ZoomPreviewing) Draw(dc, m); return; }
            var (alpha, dx, dy) = Appearance(m, t);
            if (alpha <= 0.001) return;
            dc.PushOpacity(alpha);
            dc.PushTransform(new TranslateTransform(dx, dy));
            Draw(dc, m);
            dc.Pop(); dc.Pop();
        }

        public BitmapSource Frame(VideoMark m, int w, int h)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
                Draw(dc, m);
            }
            var rt = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rt.Render(dv);
            rt.Freeze();
            return rt;
        }

        /// <summary>
        /// Exporta un MP4 con las marcas encima (FFmpeg): cada una aparece entre sus dos tiempos.
        /// a y b: el recorte del video (los tiempos del video exportado empiezan en 0).
        /// </summary>
        public async Task<string> Export(string input, string output, double a, double b, bool mute)
        {
            string ci(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            int w = (int)Math.Round(VideoSize.Width), h = (int)Math.Round(VideoSize.Height);
            if (w < 2 || h < 2) return null;
            var tmp = Path.Combine(Path.GetTempPath(), "Captura de L", "marcas-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            var inputs = new StringBuilder();
            var filter = new StringBuilder();
            string last = "0:v";
            int k = 0, zc = 0;
            // Zoom primero (las flechas y textos quedan encima, sin agrandarse): la cámara se acerca, se mueve y
            // se aleja suave. «zoompan» toma, cuadro por cuadro, lo que ve la cámara (con el video al doble, para que no tiemble).
            if (Marks.Any(q => q.Kind == VideoMarkKind.Zoom && q.To > a && q.From < b))
            {
                var keys = CameraKeys();
                double vw = Math.Max(1, VideoSize.Width), vh = Math.Max(1, VideoSize.Height);
                string T = $"(in/30+{ci(a)})";
                string FX = CameraExpr(keys, r => r.X / vw, T), FY = CameraExpr(keys, r => r.Y / vh, T);
                string FW = CameraExpr(keys, r => r.Width / vw, T);
                zc++;
                filter.Append($"[{last}]fps=30,scale=iw*2:ih*2:flags=bicubic,zoompan=z='1/({FW})':x='iw*({FX})':y='ih*({FY})':d=1:s={w}x{h}:fps=30,setsar=1[z{zc}];");
                last = $"z{zc}";
            }
            foreach (var m in Marks.Where(q => q.Kind != VideoMarkKind.Zoom))
            {
                double f = Math.Max(0, m.From - a), t = Math.Min(b - a, m.To - a);
                if (t <= f) continue;
                string png = Path.Combine(tmp, $"m{k}.png");
                Imaging.Save(Frame(m, w, h), png);
                k++;
                string outLabel = $"v{k}";
                if (m.AnimIn == VideoMarkAnim.None && m.AnimOut == VideoMarkAnim.None)
                {
                    inputs.Append($" -i \"{png}\"");
                    filter.Append($"[{last}][{k}:v]overlay=0:0:enable='between(t,{ci(f)},{ci(t)})'[{outLabel}];");
                }
                else
                {
                    // Entrada y salida, cada una con su efecto: la imagen se repite como video, se desvanece y se mueve.
                    var (fdi, fdo) = Ramps(m, t - f);
                    inputs.Append($" -loop 1 -framerate 30 -t {ci(b - a)} -i \"{png}\"");
                    string fades = "format=rgba";
                    if (m.AnimIn != VideoMarkAnim.None) fades += $",fade=t=in:st={ci(f)}:d={ci(fdi)}:alpha=1";
                    if (m.AnimOut != VideoMarkAnim.None) fades += $",fade=t=out:st={ci(t - fdo)}:d={ci(fdo)}:alpha=1";
                    filter.Append($"[{k}:v]{fades}[mk{k}];");
                    var ui = m.AnimIn.Motion(); var uo = m.AnimOut.Motion();
                    // Desplazamiento: al entrar llega desde -u (suave) y al salir se va hacia +u.
                    string Off(bool isX, double dist)
                    {
                        double vi = isX ? ui.X : ui.Y, vo = isX ? uo.X : uo.Y;
                        string Ki = $"clip((t-{ci(f)})/{ci(fdi)}\\,0\\,1)", Ko = $"clip(({ci(t)}-t)/{ci(fdo)}\\,0\\,1)";
                        string inPart = Math.Abs(vi) < 1e-9 ? "0" : $"({ci(-vi * dist)})*(1-{Ki}*{Ki}*(3-2*{Ki}))";
                        string outPart = Math.Abs(vo) < 1e-9 ? "0" : $"({ci(vo * dist)})*(1-{Ko}*{Ko}*(3-2*{Ko}))";
                        return $"if(lt(t\\,{ci(f + fdi)})\\,{inPart}\\,if(gt(t\\,{ci(t - fdo)})\\,{outPart}\\,0))";
                    }
                    string x = Off(true, SlideX), y = Off(false, SlideY);
                    filter.Append($"[{last}][mk{k}]overlay=x={x}:y={y}:enable='between(t,{ci(f)},{ci(t)})'[{outLabel}];");
                }
                last = outLabel;
            }
            string audio = mute ? "-an" : "-c:a aac -b:a 160k";
            string args;
            if (k == 0 && zc == 0)
                args = $"-hide_banner -y -ss {ci(a)} -to {ci(b)} -i \"{input}\" {FFmpeg.EncoderArgs()} {audio} \"{output}\"";
            else
            {
                string fc = filter.ToString().TrimEnd(';');
                args = $"-hide_banner -y -ss {ci(a)} -to {ci(b)} -i \"{input}\"{inputs} -filter_complex \"{fc}\" -map \"[{last}]\" -map 0:a? {FFmpeg.EncoderArgs()} {audio} \"{output}\"";
            }
            var r = await FFmpeg.RunAsync(args).ConfigureAwait(false);
            try { Directory.Delete(tmp, true); } catch { }
            return r.code == 0 && File.Exists(output) ? output : null;
        }
    }

    /// <summary>Capa sobre el video: dibuja las marcas y, con «Anotar», permite crearlas y moverlas.</summary>
    public class VideoMarksLayer : FrameworkElement
    {
        readonly VideoMarksModel model;
        Point? dragStart;
        VideoMark moving, creating, grabbed, grabbedOrig;
        int grabbedHandle;
        Point moveS, moveE;
        public event Action EditText;

        public VideoMarksLayer(VideoMarksModel m)
        {
            model = m;
            Focusable = true;
        }

        /// <summary>Dónde se ve el video (con su proporción, centrado).</summary>
        Rect VideoRect
        {
            get
            {
                double W = ActualWidth, H = ActualHeight, vw = model.VideoSize.Width, vh = model.VideoSize.Height;
                if (W <= 0 || H <= 0 || vw <= 0 || vh <= 0) return new Rect(0, 0, Math.Max(1, W), Math.Max(1, H));
                double k = Math.Min(W / vw, H / vh);
                return new Rect((W - vw * k) / 2, (H - vh * k) / 2, vw * k, vh * k);
            }
        }
        double K => VideoRect.Width / Math.Max(1, model.VideoSize.Width);
        Point ToVideo(Point p) { var r = VideoRect; return new Point((p.X - r.X) / K, (p.Y - r.Y) / K); }

        protected override HitTestResult HitTestCore(PointHitTestParameters p) =>
            model.Editing ? new PointHitTestResult(this, p.HitPoint) : null;

        protected override void OnRender(DrawingContext dc)
        {
            var r = VideoRect;
            dc.PushClip(new RectangleGeometry(r));
            dc.PushTransform(new TranslateTransform(r.X, r.Y));
            dc.PushTransform(new ScaleTransform(K, K));
            foreach (var m in model.Marks) if (model.Visible(m)) model.DrawAnimated(dc, m, model.Current);
            var s = model.SelectedMark;
            if (model.Editing && s != null && model.Visible(s) && s.Id != model.ZoomPreviewing)
            {
                if (s.Kind != VideoMarkKind.Arrow)
                    dc.DrawRectangle(null, new Pen(Brushes.White, 1.5 / K) { DashStyle = new DashStyle(new double[] { 4, 3 }, 0) }, model.Box(s));
                // Tiradores: se jalan para agrandar o achicar.
                foreach (var h in model.Handles(s)) dc.DrawEllipse(Brushes.White, new Pen(Theme.Accent, 1.6 / K), h, 5.5 / K, 5.5 / K);
            }
            dc.Pop(); dc.Pop(); dc.Pop();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Focus();
            model.PreviewZoom = false;
            var p = ToVideo(e.GetPosition(this));
            dragStart = p;
            var sel = model.SelectedMark;
            if (sel != null && model.Visible(sel))
            {
                var hs = model.Handles(sel);
                int hi = hs.FindIndex(h => (h - p).Length <= 9 / K);
                if (hi >= 0)
                {
                    grabbed = sel; grabbedOrig = sel.Copy(); grabbedHandle = hi;
                    if (sel.Kind == VideoMarkKind.Zoom) { model.AdjustingZoom = true; model.Notify(); }
                    CaptureMouse(); e.Handled = true; return;
                }
            }
            var hit = model.Hit(p);
            if (hit != null)
            {
                model.Selected = hit.Id;
                moving = hit; moveS = hit.Start; moveE = hit.End;
                if (e.ClickCount == 2 && hit.Kind == VideoMarkKind.Text) EditText?.Invoke();
                if (e.ClickCount == 2 && hit.Kind == VideoMarkKind.Layer) { moving = null; dragStart = null; model.OpenEditor(hit); e.Handled = true; return; }
            }
            else
            {
                model.Selected = null;
                // Sin herramienta elegida, un clic en vacío solo quita la selección.
                if (model.Kind == null) { dragStart = null; model.Notify(); e.Handled = true; return; }
                var mark = new VideoMark { Kind = model.Kind.Value, Start = p, End = p, Color = model.Color, From = model.Current, To = Math.Min(model.Duration, model.Current + 3), AnimIn = model.AnimIn, AnimOut = model.AnimOut, Fade = model.FadeSeconds, FadeOut = model.FadeOutSeconds };
                if (model.Kind == VideoMarkKind.Text) { model.Add(mark); EditText?.Invoke(); }
                else { model.Marks.Add(mark); model.Selected = mark.Id; creating = mark; if (mark.Kind == VideoMarkKind.Zoom) model.AdjustingZoom = true; }
            }
            CaptureMouse();
            model.Notify();
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragStart == null) return;
            var p = ToVideo(e.GetPosition(this));
            if (grabbed != null) { model.DragHandle(grabbed, grabbedOrig, grabbedHandle, p); return; }
            if (creating != null) creating.End = p;
            else if (moving != null)
            {
                var d = p - dragStart.Value;
                moving.Start = moveS + d; moving.End = moveE + d;
            }
            model.Notify();
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (creating != null && (creating.End - creating.Start).Length < 6 / K)
            {
                // Un clic sin arrastrar: una flecha o un rectángulo de tamaño cómodo.
                double d = model.VideoSize.Width / 10;
                creating.End = creating.Kind == VideoMarkKind.Arrow ? new Point(creating.Start.X - d, creating.Start.Y + d * 0.6) : new Point(creating.Start.X + d, creating.Start.Y + d * 0.6);
            }
            creating = null; moving = null; dragStart = null; grabbed = null; grabbedOrig = null;
            model.AdjustingZoom = false;
            ReleaseMouseCapture();
            model.Notify();
        }

    }
}
