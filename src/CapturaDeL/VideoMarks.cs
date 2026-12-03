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

    public enum VideoMarkKind { Arrow, Rect, Text }

    public class VideoMark
    {
        public Guid Id = Guid.NewGuid();
        public VideoMarkKind Kind;
        public Point Start, End;          // en píxeles del video (origen arriba-izquierda)
        public string Text = "Texto";
        public Color Color;
        public double From, To;           // segundos
    }

    public class VideoMarksModel
    {
        public readonly List<VideoMark> Marks = new List<VideoMark>();
        public Guid? Selected;
        public bool Editing;
        public VideoMarkKind Kind = VideoMarkKind.Arrow;
        public Color Color = Theme.Hex(0xFF2D2D);
        public double Current, Duration = 1;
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
                a.FontSize = FontSize;
                a.TextStyle = TextStyle.Box;
            }
            return a;
        }

        /// <summary>Caja que ocupa (para tocarla).</summary>
        public Rect Box(VideoMark m)
        {
            var a = AnnotationOf(m);
            if (m.Kind == VideoMarkKind.Text) return new Rect(m.Start, EditorRender.TextSize(a));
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

        public void Draw(DrawingContext dc, VideoMark m) => EditorRender.Draw(dc, AnnotationOf(m), null);

        /// <summary>Imagen transparente del tamaño del video con una marca (para ponerla encima al exportar).</summary>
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
            int k = 0;
            foreach (var m in Marks)
            {
                double f = Math.Max(0, m.From - a), t = Math.Min(b - a, m.To - a);
                if (t <= f) continue;
                string png = Path.Combine(tmp, $"m{k}.png");
                Imaging.Save(Frame(m, w, h), png);
                k++;
                inputs.Append($" -i \"{png}\"");
                string outLabel = $"v{k}";
                filter.Append($"[{last}][{k}:v]overlay=0:0:enable='between(t,{ci(f)},{ci(t)})'[{outLabel}];");
                last = outLabel;
            }
            string audio = mute ? "-an" : "-c:a aac -b:a 160k";
            string args;
            if (k == 0)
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
        VideoMark moving, creating;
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
            foreach (var m in model.Marks) if (model.Visible(m)) model.Draw(dc, m);
            var s = model.SelectedMark;
            if (model.Editing && s != null && model.Visible(s))
                dc.DrawRectangle(null, new Pen(Brushes.White, 1.5 / K) { DashStyle = new DashStyle(new double[] { 4, 3 }, 0) }, model.Box(s));
            dc.Pop(); dc.Pop(); dc.Pop();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Focus();
            var p = ToVideo(e.GetPosition(this));
            dragStart = p;
            var hit = model.Hit(p);
            if (hit != null)
            {
                model.Selected = hit.Id;
                moving = hit; moveS = hit.Start; moveE = hit.End;
                if (e.ClickCount == 2 && hit.Kind == VideoMarkKind.Text) EditText?.Invoke();
            }
            else
            {
                var mark = new VideoMark { Kind = model.Kind, Start = p, End = p, Color = model.Color, From = model.Current, To = Math.Min(model.Duration, model.Current + 3) };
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
            creating = null; moving = null; dragStart = null;
            ReleaseMouseCapture();
            model.Notify();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Delete || e.Key == Key.Back) { model.DeleteSelected(); e.Handled = true; }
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
            Cursor = Cursors.Hand;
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
            if (e.LeftButton != MouseButtonState.Pressed) return;
            var p = e.GetPosition(this);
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
