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
    public enum VideoMarkAnim { None, Fade, Rise }

    public class VideoMark
    {
        public Guid Id = Guid.NewGuid();
        public VideoMarkKind Kind;
        public Point Start, End;          // en píxeles del video (origen arriba-izquierda)
        public string Text = "Texto";
        public Color Color;
        public double From, To;           // segundos
        public double Size = 1;           // texto: tamaño (1 = el normal)
        public VideoMarkAnim Anim = VideoMarkAnim.Fade;
        public double Fade = 0.4;         // segundos de la entrada y de la salida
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
        public VideoMarkKind Kind = VideoMarkKind.Arrow;
        public Color Color = Theme.Hex(0xFF2D2D);
        public double Current, Duration = 1;
        public bool Playing;
        public Action TogglePlay = () => { };
        /// <summary>Abre el editor de imágenes sobre el fotograma (null = dibujo nuevo; si no, ese dibujo para cambiarlo).</summary>
        public Action<VideoMark> OpenEditor = _ => { };

        /// <summary>Entrada y salida de las marcas nuevas (se recuerdan).</summary>
        public VideoMarkAnim Anim
        {
            get => Enum.TryParse(Settings.Current.VideoMarkAnim, out VideoMarkAnim a) ? a : VideoMarkAnim.Fade;
            set { Settings.Current.VideoMarkAnim = value.ToString(); Settings.Save(); }
        }
        public double FadeSeconds
        {
            get => Settings.Current.VideoMarkFade <= 0 ? 0.4 : Settings.Current.VideoMarkFade;
            set { Settings.Current.VideoMarkFade = value; Settings.Save(); }
        }

        /// <summary>Cuánto se ve (0…1) y cuánto baja (0…1 del recorrido) en el tiempo t, según su entrada y salida.</summary>
        public (double alpha, double lift) Appearance(VideoMark m, double t)
        {
            if (t < m.From - 0.001 || t > m.To + 0.001) return (0, 0);
            if (m.Anim == VideoMarkAnim.None) return (1, 0);
            double f = Math.Max(0.01, Math.Min(m.Fade, (m.To - m.From) / 2));
            double k = Math.Min(1, Math.Max(0, Math.Min((t - m.From) / f, (m.To - t) / f)));
            double e = k * k * (3 - 2 * k);
            return (e, m.Anim == VideoMarkAnim.Rise ? 1 - e : 0);
        }

        /// <summary>Distancia que sube al entrar (y baja al salir) con «Subir suave».</summary>
        public double RiseDistance => VideoSize.Height * 0.03;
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
                if (!Visible(m)) continue;
                var b = Box(m); b.Inflate(8, 8);
                if (b.Contains(p)) return m;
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
            if (m.Kind == VideoMarkKind.Zoom) { Draw(dc, m); return; }
            var (alpha, lift) = Appearance(m, t);
            if (alpha <= 0.001) return;
            dc.PushOpacity(alpha);
            dc.PushTransform(new TranslateTransform(0, lift * RiseDistance));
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
            // Zoom primero (las flechas y textos quedan encima, sin agrandarse).
            foreach (var z in Marks.Where(q => q.Kind == VideoMarkKind.Zoom).OrderBy(q => q.From))
            {
                double f = Math.Max(0, z.From - a), t = Math.Min(b - a, z.To - a);
                if (t <= f) continue;
                var zr = ZoomRect(z);
                int zw = Math.Max(2, (int)Math.Round(zr.Width) / 2 * 2), zh = Math.Max(2, (int)Math.Round(zr.Height) / 2 * 2);
                int zx = Math.Max(0, Math.Min(w - zw, (int)Math.Round(zr.X))), zy = Math.Max(0, Math.Min(h - zh, (int)Math.Round(zr.Y)));
                zc++;
                filter.Append($"[{last}]split[za{zc}][zb{zc}];[zb{zc}]crop={zw}:{zh}:{zx}:{zy},scale={w}:{h},setsar=1[zc{zc}];[za{zc}][zc{zc}]overlay=0:0:enable='between(t,{ci(f)},{ci(t)})'[z{zc}];");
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
                if (m.Anim == VideoMarkAnim.None)
                {
                    inputs.Append($" -i \"{png}\"");
                    filter.Append($"[{last}][{k}:v]overlay=0:0:enable='between(t,{ci(f)},{ci(t)})'[{outLabel}];");
                }
                else
                {
                    // Entrada y salida suaves: la imagen se repite como video y se desvanece (y sube) a su tiempo.
                    double fd = Math.Max(0.01, Math.Min(m.Fade, (t - f) / 2));
                    inputs.Append($" -loop 1 -framerate 30 -t {ci(b - a)} -i \"{png}\"");
                    filter.Append($"[{k}:v]format=rgba,fade=t=in:st={ci(f)}:d={ci(fd)}:alpha=1,fade=t=out:st={ci(t - fd)}:d={ci(fd)}:alpha=1[mk{k}];");
                    string y = "0";
                    if (m.Anim == VideoMarkAnim.Rise)
                    {
                        string d = ci(RiseDistance);
                        y = $"if(lt(t\\,{ci(f + fd)})\\,(1-(t-{ci(f)})/{ci(fd)})*{d}\\,if(gt(t\\,{ci(t - fd)})\\,(t-{ci(t - fd)})/{ci(fd)}*{d}\\,0))";
                    }
                    filter.Append($"[{last}][mk{k}]overlay=x=0:y={y}:enable='between(t,{ci(f)},{ci(t)})'[{outLabel}];");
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
            if (model.Editing && s != null && model.Visible(s))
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
            var p = ToVideo(e.GetPosition(this));
            dragStart = p;
            var sel = model.SelectedMark;
            if (sel != null && model.Visible(sel))
            {
                var hs = model.Handles(sel);
                int hi = hs.FindIndex(h => (h - p).Length <= 9 / K);
                if (hi >= 0) { grabbed = sel; grabbedOrig = sel.Copy(); grabbedHandle = hi; CaptureMouse(); e.Handled = true; return; }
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
                var mark = new VideoMark { Kind = model.Kind, Start = p, End = p, Color = model.Color, From = model.Current, To = Math.Min(model.Duration, model.Current + 3), Anim = model.Anim, Fade = model.FadeSeconds };
                if (model.Kind == VideoMarkKind.Text) { model.Add(mark); EditText?.Invoke(); }
                else { model.Marks.Add(mark); model.Selected = mark.Id; creating = mark; }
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
            ReleaseMouseCapture();
            model.Notify();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Delete || e.Key == Key.Back) { model.DeleteSelected(); e.Handled = true; }
            else if (e.Key == Key.Space) { model.TogglePlay(); e.Handled = true; }   // reproducir o pausar (anotar en tiempo real)
        }
    }

    /// <summary>Línea de tiempo de las marcas: se mueven arrastrándolas y se alargan o acortan por sus puntas.</summary>
    public class VideoMarksTimeline : FrameworkElement
    {
        readonly VideoMarksModel model;
        readonly Action<double> seek;
        VideoMark drag;
        int part;                 // 0 = toda, 1 = inicio, 2 = fin
        double downX, from0, to0;
        bool seeking;

        public VideoMarksTimeline(VideoMarksModel m, Action<double> seek)
        {
            model = m; this.seek = seek;
        }

        const double Lane = 18;
        double X(double t) => t / Math.Max(0.01, model.Duration) * ActualWidth;
        int LaneOf(int i) => i % 4;

        protected override Size MeasureOverride(Size s) => new Size(0, Math.Max(28, Math.Min(model.Marks.Count, 4) * Lane + 14));

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRoundedRectangle(Theme.Brush(0x000000, 12), null, new Rect(0, 0, ActualWidth, ActualHeight), 6, 6);
            for (int i = 0; i < model.Marks.Count; i++)
            {
                var m = model.Marks[i];
                double x0 = X(m.From), x1 = Math.Max(x0 + 6, X(m.To));
                bool sel = model.Selected == m.Id;
                var c = m.Color;
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)(sel ? 242 : 153), c.R, c.G, c.B)), sel ? new Pen(Theme.Brush(0x000000, 120), 1) : null,
                    new Rect(x0, 7 + LaneOf(i) * Lane, x1 - x0, 14), 4, 4);
            }
            double px = X(model.Current);
            dc.DrawRectangle(Theme.Accent, null, new Rect(px - 1, 0, 2, ActualHeight));
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            var p = e.GetPosition(this);
            drag = null; seeking = false;
            for (int i = model.Marks.Count - 1; i >= 0; i--)
            {
                var m = model.Marks[i];
                double x0 = X(m.From), x1 = Math.Max(x0 + 6, X(m.To)), y = 7 + LaneOf(i) * Lane;
                if (p.Y >= y - 2 && p.Y <= y + 16 && p.X >= x0 - 3 && p.X <= x1 + 3)
                {
                    drag = m; model.Selected = m.Id;
                    part = p.X < x0 + 7 ? 1 : p.X > x1 - 7 ? 2 : 0;
                    downX = p.X; from0 = m.From; to0 = m.To;
                    break;
                }
            }
            if (drag == null) { seeking = true; seek(Math.Max(0, Math.Min(model.Duration, p.X / Math.Max(1, ActualWidth) * model.Duration))); }
            CaptureMouse();
            model.Notify();
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p = e.GetPosition(this);
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                // En los bordes de una barra, el cursor de recorte de tiempo «[ ]»; en el medio, la mano.
                Cursor = Cursors.Arrow;
                for (int i = model.Marks.Count - 1; i >= 0; i--)
                {
                    var m = model.Marks[i];
                    double x0 = X(m.From), x1 = Math.Max(x0 + 6, X(m.To)), y = 7 + LaneOf(i) * Lane;
                    if (p.Y < y - 2 || p.Y > y + 16 || p.X < x0 - 3 || p.X > x1 + 3) continue;
                    Cursor = p.X < x0 + 7 ? MarkCursors.Trim(true) : p.X > x1 - 7 ? MarkCursors.Trim(false) : Cursors.Hand;
                    break;
                }
                return;
            }
            if (seeking) { seek(Math.Max(0, Math.Min(model.Duration, p.X / Math.Max(1, ActualWidth) * model.Duration))); return; }
            if (drag == null) return;
            double dt = (p.X - downX) / Math.Max(1, ActualWidth) * model.Duration;
            if (part == 1) drag.From = Math.Max(0, Math.Min(to0 - 0.2, from0 + dt));
            else if (part == 2) drag.To = Math.Min(model.Duration, Math.Max(from0 + 0.2, to0 + dt));
            else { double len = to0 - from0; double f = Math.Max(0, Math.Min(model.Duration - len, from0 + dt)); drag.From = f; drag.To = f + len; }
            seek(part == 2 ? drag.To : drag.From);
            model.Notify();
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            drag = null; seeking = false;
            ReleaseMouseCapture();
        }
    }
}
