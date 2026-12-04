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
    /// <summary>Un trozo del video original puesto en la línea de tiempo.</summary>
    public class VideoSegment
    {
        public Guid Id = Guid.NewGuid();
        public double SrcStart, SrcEnd;   // segundos del video original
        public double Position;           // dónde empieza en la línea de tiempo
        public double Length => SrcEnd - SrcStart;
        public double End => Position + Length;
        public VideoSegment Copy() => (VideoSegment)MemberwiseClone();
    }

    /// <summary>Herramienta de la línea de tiempo: ninguna (elegir y mover) o recortar (jalar los bordes).</summary>
    public enum TimelineTool { None, Trim }

    /// <summary>Cortes del video: los trozos, el imán y deshacer.</summary>
    public class VideoCutModel
    {
        public List<VideoSegment> Segments = new List<VideoSegment>();
        public TimelineTool Tool = TimelineTool.None;
        public Guid? Selected;
        public double SourceDuration = 1;
        public List<BitmapSource> Thumbs = new List<BitmapSource>();
        public int ThumbCount = 1;
        /// <summary>Los trozos cambiaron de verdad (al soltar): se rehace lo que se ve.</summary>
        public event Action Committed;
        readonly List<List<VideoSegment>> undo = new List<List<VideoSegment>>();

        /// <summary>Imán: los trozos quedan pegados (sin huecos). Sin imán se pueden separar (el hueco sale en negro).</summary>
        public bool Magnet
        {
            get => Settings.Current.VideoMagnet;
            set
            {
                bool was = Settings.Current.VideoMagnet;
                Settings.Current.VideoMagnet = value; Settings.Save();
                if (value && !was) { Snapshot(); Pack(); Commit(); }
            }
        }

        public double Total => Math.Max(0.1, Segments.Count == 0 ? 0.1 : Segments.Max(s => s.End));

        public void Reset(double duration)
        {
            SourceDuration = duration;
            Segments = new List<VideoSegment> { new VideoSegment { SrcStart = 0, SrcEnd = duration, Position = 0 } };
        }

        /// <summary>¿Quedó igual que el video original (sin cortes ni huecos)?</summary>
        public bool IsOriginal => Segments.Count == 1 && Segments[0].Position < 0.001 && Segments[0].SrcStart < 0.001 && Math.Abs(Segments[0].SrcEnd - SourceDuration) < 0.02;

        public void Commit() => Committed?.Invoke();

        public void Snapshot()
        {
            undo.Add(Segments.Select(s => s.Copy()).ToList());
            if (undo.Count > 60) undo.RemoveAt(0);
        }

        /// <summary>Ctrl+Z: deshace el último corte, recorte o movimiento.</summary>
        public bool Undo()
        {
            if (undo.Count == 0) return false;
            Segments = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            Selected = null;
            Commit();
            return true;
        }

        /// <summary>Pega los trozos uno tras otro, en su orden.</summary>
        public void Pack()
        {
            Segments = Segments.OrderBy(s => s.Position).ToList();
            double t = 0;
            foreach (var s in Segments) { s.Position = t; t += s.Length; }
        }

        public int SegmentAt(double t) => Segments.FindIndex(s => t >= s.Position && t < s.End);

        /// <summary>Corta en el segundo t (el trozo que está ahí se parte en dos).</summary>
        public bool Cut(double t)
        {
            int i = SegmentAt(t);
            if (i < 0) return false;
            var s = Segments[i];
            double k = t - s.Position;
            if (k <= 0.05 || s.Length - k <= 0.05) return false;
            Snapshot();
            var b = new VideoSegment { SrcStart = s.SrcStart + k, SrcEnd = s.SrcEnd, Position = t };
            s.SrcEnd = s.SrcStart + k;
            Segments.Insert(i + 1, b);
            Selected = null;
            Commit();
            return true;
        }

        /// <summary>Recorta en el cabezal (Ctrl+C): el trozo pierde la parte entre su borde más cercano y el cabezal.
        /// Devuelve dónde queda el cabezal (null si no se pudo).</summary>
        public double? Trim(double t)
        {
            int i = SegmentAt(t);
            if (i < 0) return null;
            var s = Segments[i];
            double k = t - s.Position;
            if (k <= 0.05 || s.Length - k <= 0.05) return null;
            Snapshot();
            double r = t;
            if (k < s.Length / 2)
            {
                // Más cerca del inicio: se quita el comienzo.
                s.SrcStart += k;
                if (Magnet) { Pack(); r = s.Position; } else s.Position = t;
            }
            else
            {
                // Más cerca del final: se quita el final.
                s.SrcEnd = s.SrcStart + k;
                if (Magnet) Pack();
            }
            Selected = null;
            Commit();
            return r;
        }

        /// <summary>Pega una copia del trozo en t: si cae dentro de otro, lo parte ahí; lo que sigue se corre.</summary>
        public void Insert(VideoSegment s, double t)
        {
            var n = s.Copy();   // antes de partir nada (puede ser el mismo trozo)
            Snapshot();
            int i = SegmentAt(t);
            if (i >= 0)
            {
                var seg = Segments[i];
                double k = t - seg.Position;
                if (k > 0.05 && seg.Length - k > 0.05)
                {
                    var b = new VideoSegment { SrcStart = seg.SrcStart + k, SrcEnd = seg.SrcEnd, Position = t };
                    seg.SrcEnd = seg.SrcStart + k;
                    Segments.Insert(i + 1, b);
                }
            }
            n.Id = Guid.NewGuid();
            n.Position = t;
            foreach (var x in Segments) if (x.Position >= t - 0.0005) x.Position += n.Length;
            Segments.Add(n);
            Segments = Segments.OrderBy(x => x.Position).ToList();
            if (Magnet) Pack();
            Selected = n.Id;
            Commit();
        }

        public bool DeleteSelected()
        {
            int i = Segments.FindIndex(s => s.Id == Selected);
            if (i < 0 || Segments.Count < 2) return false;
            Snapshot();
            Segments.RemoveAt(i);
            Selected = null;
            if (Magnet) Pack();
            Commit();
            return true;
        }

        /// <summary>Ancho y alto del video (Size.Empty si no se pudo leer).</summary>
        public static Size ProbeSize(string file)
        {
            var r = FFmpeg.Run($"-hide_banner -i \"{file}\"", 20000);
            var m = System.Text.RegularExpressions.Regex.Match(r.output ?? "", @"Video:.*?, (\d{2,5})x(\d{2,5})");
            return m.Success ? new Size(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)) : Size.Empty;
        }

        /// <summary>¿El video tiene audio?</summary>
        public static bool HasAudio(string file)
        {
            var r = FFmpeg.Run($"-hide_banner -i \"{file}\"", 20000);
            return r.output != null && r.output.Contains("Audio:");
        }

        /// <summary>Arma un MP4 con los trozos en su lugar (los huecos en negro y en silencio).</summary>
        public async Task<string> Build(string input, string output, Size videoSize, bool mute)
        {
            string ci(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            int w = Math.Max(2, (int)Math.Round(videoSize.Width) / 2 * 2), h = Math.Max(2, (int)Math.Round(videoSize.Height) / 2 * 2);
            bool audio = !mute && await Task.Run(() => HasAudio(input)).ConfigureAwait(false);
            var f = new StringBuilder();
            var parts = new StringBuilder();
            int n = 0;
            double cursor = 0;
            void Gap(double g)
            {
                f.Append($"color=c=black:s={w}x{h}:r=30:d={ci(g)},format=yuv420p,setsar=1[v{n}];");
                if (audio) f.Append($"anullsrc=r=48000:cl=stereo,atrim=duration={ci(g)},aformat=sample_fmts=fltp:channel_layouts=stereo[a{n}];");
                parts.Append(audio ? $"[v{n}][a{n}]" : $"[v{n}]");
                n++;
            }
            foreach (var s in Segments.OrderBy(x => x.Position))
            {
                if (s.Position > cursor + 0.01) Gap(s.Position - cursor);
                f.Append($"[0:v]trim=start={ci(s.SrcStart)}:end={ci(s.SrcEnd)},setpts=PTS-STARTPTS,fps=30,scale={w}:{h},setsar=1,format=yuv420p[v{n}];");
                if (audio) f.Append($"[0:a]atrim=start={ci(s.SrcStart)}:end={ci(s.SrcEnd)},asetpts=PTS-STARTPTS,aresample=48000,aformat=sample_fmts=fltp:channel_layouts=stereo[a{n}];");
                parts.Append(audio ? $"[v{n}][a{n}]" : $"[v{n}]");
                n++;
                cursor = Math.Max(cursor, s.End);
            }
            f.Append(parts).Append($"concat=n={n}:v=1:a={(audio ? 1 : 0)}[vo]" + (audio ? "[ao]" : ""));
            string maps = audio ? "-map \"[vo]\" -map \"[ao]\" -c:a aac -b:a 160k" : "-map \"[vo]\" -an";
            var r = await FFmpeg.RunAsync($"-hide_banner -y -i \"{input}\" -filter_complex \"{f}\" {maps} {FFmpeg.EncoderArgs()} \"{output}\"").ConfigureAwait(false);
            return r.code == 0 && File.Exists(output) ? output : null;
        }

        /// <summary>Miniaturas para la pista del video (a lo largo del original, a intervalos iguales).</summary>
        public async Task LoadThumbs(string input, double duration, Action progress)
        {
            int n = Math.Max(8, Math.Min(80, (int)(duration * 2)));
            ThumbCount = n;
            var dir = Path.Combine(Path.GetTempPath(), "Captura de L", "miniaturas-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string rate = (n / Math.Max(0.1, duration)).ToString("0.####", CultureInfo.InvariantCulture);
            await FFmpeg.RunAsync($"-hide_banner -y -i \"{input}\" -vf fps={rate},scale=-2:84 -frames:v {n} \"{Path.Combine(dir, "m%03d.png")}\"");
            var list = new List<BitmapSource>();
            foreach (var file in Directory.GetFiles(dir, "m*.png").OrderBy(x => x))
            {
                var b = Imaging.Load(file);
                if (b != null) { b.Freeze(); list.Add(b); }
            }
            try { Directory.Delete(dir, true); } catch { }
            Thumbs = list;
            progress?.Invoke();
        }
    }

    /// <summary>Línea de tiempo: regla con el cabezal, el video (con sus cortes) y las anotaciones.</summary>
    public class VideoTimelineView : FrameworkElement
    {
        readonly VideoCutModel cut;
        readonly VideoMarksModel marks;
        public Action<double> Seek = _ => { };

        double zoom = 1;          // 1 = todo el video a la vista
        double scrollT;           // segundo que se ve en el borde izquierdo
        const double Inset = 8, RulerH = 20, TrackY = 24, TrackH = 46, LaneY0 = 78, LaneH = 18;

        enum DragKind { None, Playhead, SegMove, SegTrim, Mark }
        DragKind drag;
        VideoSegment dragSeg, dragOrig;
        bool dragLeft, moved;
        double grab, downT;
        VideoMark dragMark;
        int markPart;
        double markFrom, markTo;
        double? trimLineX, flashT;

        public VideoTimelineView(VideoCutModel c, VideoMarksModel m)
        {
            cut = c; marks = m;
            ClipToBounds = true;
            Focusable = false;
        }

        int Lanes => Math.Min(marks.Marks.Count, 4);
        protected override Size MeasureOverride(Size s) => new Size(0, Lanes > 0 ? LaneY0 + Lanes * LaneH + 2 : TrackY + TrackH + 6);

        double Total => cut.Total;
        double W => Math.Max(1, ActualWidth - Inset * 2);
        double Pps => W / Total * zoom;
        double VisibleDur => W / Pps;
        void ClampScroll() => scrollT = Math.Min(Math.Max(0, scrollT), Math.Max(0, Total - VisibleDur));
        double X(double t) => Inset + (t - scrollT) * Pps;
        double T(double x) => scrollT + (x - Inset) / Pps;

        /// <summary>Acercar o alejar, dejando quieto el segundo que está bajo el puntero.</summary>
        public void ZoomBy(double f, double px)
        {
            if (double.IsNaN(f) || f <= 0) return;
            double anchor = T(px);
            zoom = Math.Min(400, Math.Max(1, zoom * f));
            scrollT = anchor - (px - Inset) / Pps;
            ClampScroll();
            InvalidateVisual();
        }

        public void ZoomStep(double f)
        {
            double xp = X(marks.Current);
            ZoomBy(f, xp >= Inset && xp <= ActualWidth - Inset ? xp : ActualWidth / 2);
        }

        public void Fit() { zoom = 1; scrollT = 0; InvalidateVisual(); }

        void Pan(double points) { scrollT -= points / Pps; ClampScroll(); InvalidateVisual(); }

        /// <summary>Reproduciendo con zoom: la vista sigue al cabezal.</summary>
        public void Follow()
        {
            if (zoom <= 1.001) return;
            double xp = X(marks.Current);
            if (xp > ActualWidth - Inset - 12 || xp < Inset) { scrollT = marks.Current - VisibleDur * 0.1; ClampScroll(); InvalidateVisual(); }
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            double px = e.GetPosition(this).X;
            // Ctrl + rueda (o pellizcar en el touchpad): zoom. La rueda sola mueve la línea de tiempo.
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) ZoomBy(Math.Exp(e.Delta / 120.0 * 0.25), px);
            else Pan(e.Delta / 120.0 * 40);
            e.Handled = true;
        }

        /// <summary>Rueda horizontal (la del pulgar del MX Master): zoom.</summary>
        public void HorizontalWheel(int delta, Point p) => ZoomBy(Math.Exp(delta / 120.0 * 0.25), p.X);

        // ---------- Dibujo ----------

        Rect SegRect(VideoSegment s) => new Rect(X(s.Position), TrackY, Math.Max(2, s.Length * Pps), TrackH);

        Rect LaneRect(int i, VideoMark m)
        {
            double x0 = X(m.From), x1 = Math.Max(x0 + 6, X(m.To));
            return new Rect(x0, LaneY0 + (i % 4) * LaneH, x1 - x0, 14);
        }

        static string Clock(double s, double step)
        {
            s = Math.Max(0, s);
            int m = (int)(s / 60);
            double sec = s - m * 60;
            return step < 1 ? $"{m}:{sec.ToString("00.0", CultureInfo.InvariantCulture)}" : $"{m}:{(int)Math.Round(sec):00}";
        }

        protected override void OnRender(DrawingContext dc)
        {
            ClampScroll();
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
            // Regla con los segundos.
            double[] steps = { 0.1, 0.2, 0.5, 1, 2, 5, 10, 15, 30, 60, 120, 300, 600 };
            double step = steps.FirstOrDefault(v => v * Pps >= 64);
            if (step <= 0) step = 600;
            var tickBrush = Theme.Brush(0x000000, 70);
            var tf = new Typeface(Theme.Font, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            // Regla: una franja suave, para ver hasta dónde se puede hacer clic para mover el cabezal.
            dc.DrawRoundedRectangle(Theme.Brush(0x000000, 15), new Pen(Theme.Brush(0x000000, 36), 0.5), new Rect(Inset, 0, W, RulerH), 5, 5);
            for (double tk = Math.Floor(scrollT / step) * step; tk <= scrollT + VisibleDur + step; tk += step)
            {
                double xx = X(tk);
                if (xx < Inset - 1) continue;
                dc.DrawRectangle(tickBrush, null, new Rect(xx, RulerH - 7, 1, 7));
                dc.DrawRectangle(tickBrush, null, new Rect(X(tk + step / 2), RulerH - 4, 1, 4));
                dc.DrawText(new FormattedText(Clock(tk, step), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 9.5, Theme.TextSoft, dpi), new Point(xx + 3, 2));
            }
            // Pista del video.
            dc.DrawRoundedRectangle(Theme.Brush(0x000000, 12), null, new Rect(Inset, TrackY, W, TrackH), 7, 7);
            dc.PushClip(new RectangleGeometry(new Rect(Inset, 0, W, ActualHeight)));
            var durTf = new Typeface(Theme.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            foreach (var s in cut.Segments)
            {
                // Cada trozo separado del siguiente, con su borde y sus asas de inicio y fin: se ve dónde empieza y termina.
                var r = SegRect(s); r.Inflate(-2, 0);
                if (r.Width <= 0 || r.Right < 0 || r.Left > ActualWidth) continue;
                bool sel = cut.Selected == s.Id;
                var geo = new RectangleGeometry(r, 6, 6);
                dc.PushClip(geo);
                dc.DrawRectangle(Theme.Brush(0x29292B), null, r);
                DrawThumbs(dc, s, r);
                if (r.Width > 90)
                {
                    var ft = new FormattedText(s.Length.ToString("0.0", CultureInfo.InvariantCulture) + " s", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, durTf, 9, Brushes.White, dpi);
                    var pill = new Rect(r.Left + r.Width / 2 - (ft.Width + 8) / 2, r.Bottom - ft.Height - 7, ft.Width + 8, ft.Height + 2);
                    dc.DrawRoundedRectangle(Theme.Brush(0x000000, 140), null, pill, 4, 4);
                    dc.DrawText(ft, new Point(pill.Left + 4, pill.Top + 1));
                }
                dc.Pop();
                dc.DrawRoundedRectangle(null, new Pen(sel ? Theme.Accent : Theme.Brush(0x000000, 140), sel ? 2.5 : 1.5), r, 6, 6);
                // Corchetes [ ] en las puntas: dónde empieza y termina el trozo (se jalan para recortar).
                if (r.Width > 16) DrawBrackets(dc, r, sel ? (Brush)Theme.Accent : Brushes.White);
            }
            // Anotaciones (cada una en su fila).
            for (int i = 0; i < marks.Marks.Count; i++)
            {
                var m = marks.Marks[i];
                bool sel = marks.Selected == m.Id;
                var c = m.Color;
                var lr = LaneRect(i, m);
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)(sel ? 242 : 153), c.R, c.G, c.B)), sel ? new Pen(Theme.Brush(0x000000, 120), 1) : null, lr, 4, 4);
                // Entrada y salida (en el zoom: acercar y alejar) más claras en las puntas de la barra.
                if (m.HasRamps && lr.Width > 8)
                {
                    var (fi, fo) = marks.Ramps(m);
                    dc.PushClip(new RectangleGeometry(lr, 4, 4));
                    var light = Theme.Brush(0xFFFFFF, 102);
                    dc.DrawRectangle(light, null, new Rect(lr.Left, lr.Top, Math.Min(lr.Width, fi * Pps), lr.Height));
                    double wo = Math.Min(lr.Width, fo * Pps);
                    dc.DrawRectangle(light, null, new Rect(lr.Right - wo, lr.Top, wo, lr.Height));
                    // Tiradores finos donde termina la entrada (acercar) y empieza la salida (alejar): se jalan.
                    foreach (double hx in new[] { lr.Left + fi * Pps, lr.Right - fo * Pps })
                        if (hx > lr.Left + 2 && hx < lr.Right - 2) dc.DrawRoundedRectangle(Brushes.White, null, new Rect(hx - 1, lr.Top + 2, 2, lr.Height - 4), 1, 1);
                    dc.Pop();
                }
            }
            dc.Pop();
            // Línea larga de recortar: se ve dónde va a quedar el corte.
            double? lx = trimLineX ?? (flashT.HasValue ? X(flashT.Value) : (double?)null);
            if (lx.HasValue)
                dc.DrawRectangle(Theme.Brush(0xFF9500), null, new Rect(lx.Value - 0.75, 0, 1.5, ActualHeight));
            // Cabezal: una línea notable que se toma desde cualquier punto (también encima de una anotación).
            double xp = X(marks.Current);
            if (xp >= Inset - 2 && xp <= ActualWidth - Inset + 2)
            {
                dc.DrawRectangle(Theme.Accent, null, new Rect(xp - 1, RulerH - 4, 2, ActualHeight - RulerH + 4));
                var g = new StreamGeometry();
                using (var gc = g.Open())
                {
                    gc.BeginFigure(new Point(xp - 6, 2), true, true);
                    gc.LineTo(new Point(xp + 6, 2), true, false);
                    gc.LineTo(new Point(xp + 6, 11), true, false);
                    gc.LineTo(new Point(xp, 17), true, false);
                    gc.LineTo(new Point(xp - 6, 11), true, false);
                }
                g.Freeze();
                dc.DrawGeometry(Theme.Accent, new Pen(Brushes.White, 1), g);
            }
        }

        /// <summary>Corchetes rectos y gruesos, como [ ], con un borde oscuro para que se vean sobre cualquier imagen.</summary>
        static void DrawBrackets(DrawingContext dc, Rect r, Brush color)
        {
            // Asas oscuras en las puntas (se ven sobre imágenes claras y son fáciles de tomar), con el corchete encima.
            const double tab = 16, stem = 3, arm = 8, inset = 6;
            dc.PushClip(new RectangleGeometry(r, 6, 6));
            var dark = Theme.Brush(0x000000, 140);
            dc.DrawRectangle(dark, null, new Rect(r.Left, r.Top, tab, r.Height));
            dc.DrawRectangle(dark, null, new Rect(r.Right - tab, r.Top, tab, r.Height));
            dc.Pop();
            double top = r.Top + inset, bottom = r.Bottom - inset;
            var rects = new[]
            {
                new Rect(r.Left + 5, top, stem, bottom - top), new Rect(r.Left + 5, top, arm, stem), new Rect(r.Left + 5, bottom - stem, arm, stem),
                new Rect(r.Right - 5 - stem, top, stem, bottom - top), new Rect(r.Right - 5 - arm, top, arm, stem), new Rect(r.Right - 5 - arm, bottom - stem, arm, stem),
            };
            foreach (var q in rects) dc.DrawRectangle(color, null, q);
        }

        void DrawThumbs(DrawingContext dc, VideoSegment s, Rect r)
        {
            if (cut.Thumbs.Count == 0) return;
            var first = cut.Thumbs[0];
            double aspect = first.PixelWidth / (double)Math.Max(1, first.PixelHeight);
            double tw = Math.Max(12, TrackH * aspect);
            for (double xk = r.Left; xk < r.Right; xk += tw)
            {
                if (xk + tw < 0 || xk > ActualWidth) continue;
                double ts = s.SrcStart + (xk - r.Left + tw / 2) / Pps;
                int idx = Math.Min(cut.Thumbs.Count - 1, Math.Max(0, (int)(ts / Math.Max(0.01, cut.SourceDuration) * cut.ThumbCount)));
                dc.DrawImage(cut.Thumbs[idx], new Rect(xk, r.Top, tw, r.Height));
            }
        }

        // ---------- Mouse ----------

        VideoSegment Edge(Point p, out bool left)
        {
            left = false;
            VideoSegment best = null; double bs = double.MaxValue;
            foreach (var s in cut.Segments)
            {
                foreach (var (isLeft, ex) in new[] { (true, X(s.Position)), (false, X(s.End)) })
                {
                    double d = Math.Abs(p.X - ex);
                    if (d > 18) continue;                                   // área amplia para tomar el borde
                    // Donde se juntan dos tramos: el inicio del de la derecha se toma desde su lado ([),
                    // y el final del de la izquierda desde el suyo (]).
                    bool wrongSide = isLeft ? p.X < ex - 1 : p.X > ex + 1;
                    double score = d + (wrongSide ? 20 : 0);
                    if (score < bs) { bs = score; best = s; left = isLeft; }
                }
            }
            return best;
        }

        VideoMark MarkHit(Point p, out int part)
        {
            part = 0;
            for (int i = marks.Marks.Count - 1; i >= 0; i--)
            {
                var r = LaneRect(i, marks.Marks[i]);
                var rr = r; rr.Inflate(3, 2);
                if (!rr.Contains(p)) continue;
                var m = marks.Marks[i];
                part = p.X < r.Left + 6 ? 1 : p.X > r.Right - 6 ? 2 : 0;
                // 3 = fin de la entrada (acercar), 4 = inicio de la salida (alejar).
                if (part == 0 && m.HasRamps)
                {
                    var (fi, fo) = marks.Ramps(m);
                    if (Math.Abs(p.X - (r.Left + fi * Pps)) <= 5) part = 3;
                    else if (Math.Abs(p.X - (r.Right - fo * Pps)) <= 5) part = 4;
                }
                return m;
            }
            return null;
        }

        /// <summary>En la regla siempre se mueve el cabezal; en la pista del video, los corchetes de los tramos tienen prioridad
        /// (después de cortar con Ctrl+T el cabezal queda justo en el borde y no dejaba recortar).</summary>
        bool OnPlayhead(Point p)
        {
            if (p.Y < RulerH) return true;
            if (Math.Abs(p.X - X(marks.Current)) > 5) return false;
            return !(OnTrack(p) && Edge(p, out _) != null);
        }

        /// <summary>La línea larga se ve un momento en t (después de cortar o recortar con el teclado).</summary>
        public void Flash(double t)
        {
            flashT = t;
            InvalidateVisual();
            var tm = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            tm.Tick += (s, e) => { tm.Stop(); if (flashT == t) { flashT = null; InvalidateVisual(); } };
            tm.Start();
        }
        bool OnTrack(Point p) => p.Y >= TrackY - 2 && p.Y <= TrackY + TrackH + 2;

        void SeekTo(double t)
        {
            marks.PreviewZoom = true;
            double c = Math.Max(0, Math.Min(Total, t));
            marks.Current = c;
            Seek(c);
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            var p = e.GetPosition(this);
            double tp = T(p.X);
            downT = tp; moved = false; drag = DragKind.None;
            CaptureMouse();
            e.Handled = true;
            if (OnPlayhead(p)) { drag = DragKind.Playhead; SeekTo(tp); return; }
            if (OnTrack(p))
            {
                // Los bordes de cada trozo se jalan para recortar (siempre, sin activar nada).
                {
                    var es = Edge(p, out bool left);
                    if (es != null)
                    {
                        cut.Snapshot();
                        drag = DragKind.SegTrim; dragSeg = es; dragOrig = es.Copy(); dragLeft = left;
                        trimLineX = X(left ? es.Position : es.End);
                        InvalidateVisual();
                        return;
                    }
                }
                int i = cut.SegmentAt(tp);
                if (i >= 0)
                {
                    var s = cut.Segments[i];
                    cut.Selected = s.Id; marks.Selected = null;
                    drag = DragKind.SegMove; dragSeg = s; dragOrig = s.Copy(); grab = tp - s.Position;
                }
                else { cut.Selected = null; drag = DragKind.Playhead; SeekTo(tp); }
                marks.Notify();
                InvalidateVisual();
                return;
            }
            var mk = MarkHit(p, out int part);
            if (mk != null)
            {
                marks.Selected = mk.Id; cut.Selected = null;
                drag = DragKind.Mark; dragMark = mk; markPart = part; markFrom = mk.From; markTo = mk.To;
                marks.Notify();
                return;
            }
            drag = DragKind.Playhead;
            SeekTo(tp);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p = e.GetPosition(this);
            double tp = T(p.X);
            if (drag == DragKind.None || e.LeftButton != MouseButtonState.Pressed) { Hover(p); return; }
            switch (drag)
            {
                case DragKind.Playhead:
                    SeekTo(tp);
                    break;
                case DragKind.SegMove:
                {
                    if (!moved) { cut.Snapshot(); moved = true; }
                    double newPos = tp - grab;
                    if (cut.Magnet)
                    {
                        // Con imán: el trozo cambia de lugar entre los demás y todo queda pegado.
                        var others = cut.Segments.Where(x => x.Id != dragSeg.Id).ToList();
                        double acc = 0, center = newPos + dragSeg.Length / 2; int to = 0;
                        foreach (var o in others) { if (acc + o.Length / 2 < center) to++; acc += o.Length; }
                        others.Insert(to, dragSeg);
                        double t0 = 0;
                        foreach (var o in others) { o.Position = t0; t0 += o.Length; }
                        cut.Segments = others;
                    }
                    else
                    {
                        // Sin imán: se mueve libre, sin pisar a sus vecinos (se pega a ellos al acercarse).
                        var others = cut.Segments.Where(x => x.Id != dragSeg.Id).ToList();
                        double lo = others.Where(x => x.End <= dragOrig.Position + 0.001).Select(x => x.End).DefaultIfEmpty(0).Max();
                        double hi = others.Where(x => x.Position >= dragOrig.End - 0.001).Select(x => x.Position).DefaultIfEmpty(double.PositiveInfinity).Min();
                        double pos = Math.Min(Math.Max(lo, newPos), hi - dragSeg.Length);
                        double snap = 8 / Pps;
                        if (Math.Abs(pos - lo) < snap) pos = lo;
                        if (!double.IsInfinity(hi) && Math.Abs(pos + dragSeg.Length - hi) < snap) pos = hi - dragSeg.Length;
                        dragSeg.Position = Math.Max(0, pos);
                    }
                    break;
                }
                case DragKind.SegTrim:
                {
                    moved = true;
                    double dt = tp - downT;
                    var others = cut.Segments.Where(x => x.Id != dragSeg.Id).ToList();
                    var o = dragOrig;
                    if (dragLeft)
                    {
                        double ns = Math.Max(0, Math.Min(o.SrcEnd - 0.1, o.SrcStart + dt));
                        if (!cut.Magnet)
                        {
                            double lo = others.Where(x => x.End <= o.Position + 0.001).Select(x => x.End).DefaultIfEmpty(0).Max();
                            double pos = Math.Max(lo, o.Position + (ns - o.SrcStart));
                            ns = o.SrcStart + (pos - o.Position);
                            dragSeg.Position = pos;
                        }
                        dragSeg.SrcStart = ns;
                    }
                    else
                    {
                        double ne = Math.Min(cut.SourceDuration, Math.Max(o.SrcStart + 0.1, o.SrcEnd + dt));
                        if (!cut.Magnet)
                        {
                            double hi = others.Where(x => x.Position >= o.End - 0.001).Select(x => x.Position).DefaultIfEmpty(double.PositiveInfinity).Min();
                            if (!double.IsInfinity(hi)) ne = Math.Min(ne, o.SrcStart + (hi - o.Position));
                        }
                        dragSeg.SrcEnd = ne;
                    }
                    if (cut.Magnet) cut.Pack();
                    trimLineX = X(dragLeft ? dragSeg.Position : dragSeg.End);
                    break;
                }
                case DragKind.Mark when markPart >= 3:
                {
                    // Entrada (acercar) o salida (alejar) jalando su tirador en la barra.
                    double len = dragMark.To - dragMark.From;
                    if (markPart == 3) { dragMark.Fade = Math.Min(Math.Max(0.1, tp - dragMark.From), Math.Max(0.1, len - dragMark.FadeOut)); marks.FadeSeconds = dragMark.Fade; }
                    else { dragMark.FadeOut = Math.Min(Math.Max(0.1, dragMark.To - tp), Math.Max(0.1, len - dragMark.Fade)); marks.FadeOutSeconds = dragMark.FadeOut; }
                    marks.Notify();
                    break;
                }
                case DragKind.Mark:
                {
                    double dt = tp - downT, tot = Total;
                    // Se pega a los bordes de las otras anotaciones y al cabezal (para encadenar zooms sin hueco).
                    double snap = 8 / Pps;
                    var targets = marks.Marks.Where(x => x != dragMark).SelectMany(x => new[] { x.From, x.To }).Concat(new[] { marks.Current }).ToList();
                    double edgeT = markPart == 2 ? markTo + dt : markFrom + dt, endT = markTo + dt;
                    double best = targets.OrderBy(v => Math.Abs(v - edgeT)).FirstOrDefault();
                    if (targets.Count > 0 && Math.Abs(best - edgeT) < snap) dt += best - edgeT;
                    else if (markPart == 0 && targets.Count > 0)
                    {
                        double b2 = targets.OrderBy(v => Math.Abs(v - endT)).First();
                        if (Math.Abs(b2 - endT) < snap) dt += b2 - endT;
                    }
                    if (markPart == 1) dragMark.From = Math.Max(0, Math.Min(markTo - 0.2, markFrom + dt));
                    else if (markPart == 2) dragMark.To = Math.Min(tot, Math.Max(markFrom + 0.2, markTo + dt));
                    else { double len = markTo - markFrom; double f = Math.Max(0, Math.Min(tot - len, markFrom + dt)); dragMark.From = f; dragMark.To = f + len; }
                    SeekTo(markPart == 2 ? dragMark.To : dragMark.From);
                    marks.Notify();
                    break;
                }
            }
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if ((drag == DragKind.SegMove || drag == DragKind.SegTrim) && moved) cut.Commit();
            drag = DragKind.None; trimLineX = null; moved = false;
            ReleaseMouseCapture();
            Hover(e.GetPosition(this));
        }

        void Hover(Point p)
        {
            if (drag == DragKind.None) trimLineX = null;
            if (OnPlayhead(p)) Cursor = Cursors.SizeWE;
            else if (OnTrack(p) && Edge(p, out bool left) is VideoSegment es)
            {
                trimLineX = X(left ? es.Position : es.End);
                Cursor = MarkCursors.Trim(left);
            }
            else if (!OnTrack(p) && MarkHit(p, out int part) != null)
                Cursor = part == 1 ? MarkCursors.Trim(true) : part == 2 ? MarkCursors.Trim(false) : part >= 3 ? Cursors.SizeWE : Cursors.Hand;
            else Cursor = Cursors.Arrow;
            InvalidateVisual();
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            if (drag == DragKind.None) trimLineX = null;
            InvalidateVisual();
        }
    }
}
