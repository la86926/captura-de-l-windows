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
        /// <summary>Velocidad (×0.5 … ×4): a ×2 el tramo dura la mitad.</summary>
        public double Speed = 1;
        /// <summary>Imagen congelada: el cuadro de ese segundo del original, quieto (SrcStart…SrcEnd solo mide cuánto dura).</summary>
        public double? FreezeAt;
        public double Length => (SrcEnd - SrcStart) / Speed;
        public double End => Position + Length;
        public VideoSegment Copy() => (VideoSegment)MemberwiseClone();
        /// <summary>Corta en k segundos (de la línea de tiempo) desde su inicio: esta queda como la primera parte y devuelve la segunda.</summary>
        public VideoSegment SplitAt(double k)
        {
            var b = Copy();
            b.Id = Guid.NewGuid();
            SrcEnd = SrcStart + k * Speed;
            b.SrcStart = SrcEnd;
            b.Position = Position + k;
            return b;
        }
    }

    /// <summary>Transición entre dos tramos pegados: un fundido suave (a negro y de vuelta) centrado en la unión.</summary>
    public class VideoTransition
    {
        public Guid Id = Guid.NewGuid();
        public Guid After;               // el tramo de la izquierda
        public double Duration = 0.8;
        public VideoTransition Copy() => (VideoTransition)MemberwiseClone();
    }

    /// <summary>Música de fondo: un trozo de un archivo de audio puesto en la línea de tiempo, con su volumen y sus fundidos.</summary>
    public class VideoMusic
    {
        public string Path;
        public double Duration;           // lo que dura el archivo
        public double Position;           // dónde empieza en el video
        public double SrcStart;           // desde qué segundo del archivo
        public double SrcEnd;
        public double Volume = 0.8;       // 0…1
        public double FadeIn = 0.5, FadeOut = 1.5;
        public double Length => SrcEnd - SrcStart;
        public double End => Position + Length;
        /// <summary>Lo que suena de verdad (no pasa del final del video).</summary>
        public double VisibleEnd(double total) => Math.Min(End, total);
        /// <summary>Fundidos de entrada y salida que caben en lo que suena.</summary>
        public (double fin, double fout) Ramps(double total)
        {
            double len = Math.Max(0.02, VisibleEnd(total) - Position);
            double fi = Math.Max(0, FadeIn), fo = Math.Max(0, FadeOut);
            if (fi + fo > len) { double k = len / (fi + fo); fi *= k; fo *= k; }
            return (fi, fo);
        }
        /// <summary>Volumen en t (con sus fundidos); 0 fuera de la música.</summary>
        public double VolumeAt(double t, double total)
        {
            double e = VisibleEnd(total);
            if (t < Position || t >= e) return 0;
            var (fi, fo) = Ramps(total);
            double k = 1;
            if (fi > 0.01 && t < Position + fi) k = (t - Position) / fi;
            if (fo > 0.01 && t > e - fo) k = Math.Min(k, (e - t) / fo);
            return Volume * Math.Max(0, Math.Min(1, k));
        }
        public VideoMusic Copy() => (VideoMusic)MemberwiseClone();
    }

    /// <summary>Herramienta de la línea de tiempo: ninguna (elegir y mover) o recortar (jalar los bordes).</summary>
    public enum TimelineTool { None, Trim }

    /// <summary>Cortes del video: los trozos, el imán, las transiciones y deshacer.</summary>
    public class VideoCutModel
    {
        public List<VideoSegment> Segments = new List<VideoSegment>();
        public List<VideoTransition> Transitions = new List<VideoTransition>();
        public TimelineTool Tool = TimelineTool.None;
        public Guid? Selected, SelectedTransition;
        public VideoMusic Music;
        public bool MusicSelected;
        /// <summary>Forma de onda de la música (picos 0…1, PeaksPerSecond por segundo del archivo).</summary>
        public float[] MusicPeaks = Array.Empty<float>();
        public string MusicPeaksPath;
        public const double PeaksPerSecond = 20;
        public double SourceDuration = 1;
        public List<BitmapSource> Thumbs = new List<BitmapSource>();
        public int ThumbCount = 1;
        /// <summary>Los trozos cambiaron de verdad (al soltar): se rehace lo que se ve.</summary>
        public event Action Committed;
        readonly List<(List<VideoSegment>, List<VideoTransition>, VideoMusic)> undo = new List<(List<VideoSegment>, List<VideoTransition>, VideoMusic)>();
        public static readonly double[] Speeds = { 0.5, 1, 1.5, 2, 2.5, 3, 3.5, 4 };
        public static string SpeedText(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);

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
            Transitions = new List<VideoTransition>();
        }

        /// <summary>¿Quedó igual que el video original (sin cortes, huecos, velocidad, congelados ni transiciones)?</summary>
        public bool IsOriginal => Segments.Count == 1 && Segments[0].Position < 0.001 && Segments[0].SrcStart < 0.001 && Math.Abs(Segments[0].SrcEnd - SourceDuration) < 0.02
            && Segments[0].FreezeAt == null && Math.Abs(Segments[0].Speed - 1) < 0.001 && ActiveTransitions().Count == 0 && Music == null;

        public void Commit() => Committed?.Invoke();

        public void Snapshot()
        {
            undo.Add((Segments.Select(s => s.Copy()).ToList(), Transitions.Select(t => t.Copy()).ToList(), Music?.Copy()));
            if (undo.Count > 60) undo.RemoveAt(0);
        }

        /// <summary>Ctrl+Z: deshace el último corte, recorte, movimiento, congelado, velocidad o transición.</summary>
        public bool Undo()
        {
            if (undo.Count == 0) return false;
            (Segments, Transitions, Music) = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            Selected = null; SelectedTransition = null; MusicSelected = false;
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

        /// <summary>Sin imán: si un tramo creció y pisa al siguiente, el siguiente se corre.</summary>
        public void ResolveOverlaps()
        {
            Segments = Segments.OrderBy(s => s.Position).ToList();
            for (int i = 1; i < Segments.Count; i++)
                if (Segments[i].Position < Segments[i - 1].End - 0.0005) Segments[i].Position = Segments[i - 1].End;
        }

        public int SegmentAt(double t) => Segments.FindIndex(s => t >= s.Position && t < s.End);

        /// <summary>El segundo del video original que se ve en t (null en un hueco).</summary>
        public double? SourceTime(double t)
        {
            int i = SegmentAt(t);
            if (i < 0) return null;
            var s = Segments[i];
            return s.FreezeAt ?? s.SrcStart + (t - s.Position) * s.Speed;
        }

        /// <summary>Corta en el segundo t (el trozo que está ahí se parte en dos).</summary>
        public bool Cut(double t)
        {
            int i = SegmentAt(t);
            if (i < 0) return false;
            var s = Segments[i];
            double k = t - s.Position;
            if (k <= 0.05 || s.Length - k <= 0.05) return false;
            Snapshot();
            var b = s.SplitAt(k);
            Segments.Insert(i + 1, b);
            // Una transición que salía de este tramo ahora sale de la segunda parte.
            foreach (var tr in Transitions) if (tr.After == s.Id) tr.After = b.Id;
            Selected = null;
            Commit();
            return true;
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
                    var b = seg.SplitAt(k);
                    Segments.Insert(i + 1, b);
                    foreach (var tr in Transitions) if (tr.After == seg.Id) tr.After = b.Id;
                }
            }
            n.Id = Guid.NewGuid();
            n.Position = t;
            foreach (var x in Segments) if (x.Position >= t - 0.0005) x.Position += n.Length;
            Segments.Add(n);
            Segments = Segments.OrderBy(x => x.Position).ToList();
            if (Magnet) Pack();
            Selected = n.Id; SelectedTransition = null;
            Commit();
        }

        /// <summary>Congela el cuadro del segundo `frame` del original en t, por 3 s (se alarga o acorta jalando sus bordes).</summary>
        public void Freeze(double t, double frame) => Insert(new VideoSegment { SrcStart = 0, SrcEnd = 3, Position = t, FreezeAt = frame }, t);

        /// <summary>Velocidad del tramo elegido.</summary>
        public void SetSpeed(double v)
        {
            var s = Segments.FirstOrDefault(x => x.Id == Selected);
            if (s == null || s.FreezeAt != null) return;
            Snapshot();
            s.Speed = v;
            if (Magnet) Pack(); else ResolveOverlaps();
            ClampTransitions();
            Commit();
        }

        public bool DeleteSelected()
        {
            if (MusicSelected && Music != null)
            {
                Snapshot();
                Music = null;
                MusicSelected = false;
                Commit();
                return true;
            }
            if (SelectedTransition != null)
            {
                Snapshot();
                Transitions.RemoveAll(t => t.Id == SelectedTransition);
                SelectedTransition = null;
                Commit();
                return true;
            }
            int i = Segments.FindIndex(s => s.Id == Selected);
            if (i < 0 || Segments.Count < 2) return false;
            Snapshot();
            var id = Segments[i].Id;
            Segments.RemoveAt(i);
            Transitions.RemoveAll(t => t.After == id);
            Selected = null;
            if (Magnet) Pack();
            Commit();
            return true;
        }

        // ---------- Transiciones ----------

        /// <summary>Las transiciones que valen (su tramo tiene otro pegado a la derecha), con su unión y su duración.</summary>
        public List<(VideoTransition tr, double at, double duration)> ActiveTransitions()
        {
            var list = new List<(VideoTransition, double, double)>();
            foreach (var tr in Transitions)
            {
                var a = Segments.FirstOrDefault(s => s.Id == tr.After);
                if (a == null) continue;
                var b = Segments.FirstOrDefault(s => s.Id != a.Id && Math.Abs(s.Position - a.End) < 0.02);
                if (b == null) continue;
                list.Add((tr, a.End, Math.Min(tr.Duration, Math.Min(a.Length, b.Length))));
            }
            return list;
        }

        public void ClampTransitions()
        {
            foreach (var (tr, _, d) in ActiveTransitions()) tr.Duration = Math.Max(0.2, d);
        }

        /// <summary>Todas las uniones (cortes) donde dos tramos quedan pegados.</summary>
        public List<(Guid after, double at)> Junctions()
        {
            var sorted = Segments.OrderBy(s => s.Position).ToList();
            var list = new List<(Guid, double)>();
            for (int i = 0; i + 1 < sorted.Count; i++)
                if (Math.Abs(sorted[i + 1].Position - sorted[i].End) < 0.02) list.Add((sorted[i].Id, sorted[i].End));
            return list;
        }

        /// <summary>Lleva una transición a otro corte (si allí ya hay una, intercambian lugares).</summary>
        public void MoveTransition(Guid id, Guid after)
        {
            var tr = Transitions.FirstOrDefault(x => x.Id == id);
            if (tr == null || tr.After == after) return;
            var other = Transitions.FirstOrDefault(x => x.After == after);
            if (other != null) other.After = tr.After;
            tr.After = after;
            ClampTransitions();
        }

        /// <summary>Agrega una transición en la unión más cercana a t (si ya hay, la elige).</summary>
        public bool AddTransition(double t)
        {
            var sorted = Segments.OrderBy(s => s.Position).ToList();
            VideoSegment best = null;
            for (int i = 0; i + 1 < sorted.Count; i++)
                if (Math.Abs(sorted[i + 1].Position - sorted[i].End) < 0.02 && (best == null || Math.Abs(sorted[i].End - t) < Math.Abs(best.End - t)))
                    best = sorted[i];
            if (best == null) return false;
            var ex = Transitions.FirstOrDefault(x => x.After == best.Id);
            if (ex != null) { SelectedTransition = ex.Id; Selected = null; return true; }
            Snapshot();
            var tr = new VideoTransition { After = best.Id };
            Transitions.Add(tr);
            ClampTransitions();
            SelectedTransition = tr.Id; Selected = null;
            Commit();
            return true;
        }

        /// <summary>Cuánto negro hay en t por las transiciones (0 = nada, 1 = todo negro).</summary>
        public double Dip(double t)
        {
            double v = 0;
            foreach (var (_, j, d) in ActiveTransitions())
            {
                double h = d / 2;
                if (h <= 0.001 || Math.Abs(t - j) >= h) continue;
                double k = 1 - Math.Abs(t - j) / h;
                v = Math.Max(v, k * k * (3 - 2 * k));
            }
            return v;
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
            double tot = Total;
            var mus = Music != null && File.Exists(Music.Path) && Music.Position < tot - 0.05 ? Music : null;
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
            // Fundido de las transiciones: la mitad al final del tramo de la izquierda y la mitad al inicio del siguiente.
            var trs = ActiveTransitions();
            string Atempo(double sp)
            {
                var list = new List<string>();
                while (sp > 2.0001) { list.Add("atempo=2"); sp /= 2; }
                while (sp < 0.4999) { list.Add("atempo=0.5"); sp /= 0.5; }
                if (Math.Abs(sp - 1) > 0.0001) list.Add("atempo=" + ci(sp));
                return list.Count == 0 ? "" : "," + string.Join(",", list);
            }
            foreach (var s in Segments.OrderBy(x => x.Position))
            {
                if (s.Position > cursor + 0.01) Gap(s.Position - cursor);
                double len = s.Length;
                double fin = trs.Where(x => Math.Abs(x.at - s.Position) < 0.02).Select(x => x.duration / 2).DefaultIfEmpty(0).Max();
                double fout = trs.Where(x => x.tr.After == s.Id).Select(x => x.duration / 2).DefaultIfEmpty(0).Max();
                string vf = "", af = "";
                if (fin > 0.01) { vf += $",fade=t=in:st=0:d={ci(fin)}"; af += $",afade=t=in:st=0:d={ci(fin)}"; }
                if (fout > 0.01) { vf += $",fade=t=out:st={ci(Math.Max(0, len - fout))}:d={ci(fout)}"; af += $",afade=t=out:st={ci(Math.Max(0, len - fout))}:d={ci(fout)}"; }
                if (s.FreezeAt is double fz)
                {
                    // Imagen congelada: un cuadro que se repite todo lo que dura (y en silencio).
                    f.Append($"[0:v]trim=start={ci(fz)}:duration=0.2,setpts=PTS-STARTPTS,fps=30,trim=end_frame=1,scale={w}:{h},setsar=1,format=yuv420p,tpad=stop_mode=clone:stop_duration={ci(len)},trim=duration={ci(len)}{vf}[v{n}];");
                    if (audio) f.Append($"anullsrc=r=48000:cl=stereo,atrim=duration={ci(len)},aformat=sample_fmts=fltp:channel_layouts=stereo[a{n}];");
                }
                else
                {
                    string pts = Math.Abs(s.Speed - 1) > 0.001 ? $"(PTS-STARTPTS)/{ci(s.Speed)}" : "PTS-STARTPTS";
                    f.Append($"[0:v]trim=start={ci(s.SrcStart)}:end={ci(s.SrcEnd)},setpts={pts},fps=30,scale={w}:{h},setsar=1,format=yuv420p{vf}[v{n}];");
                    if (audio) f.Append($"[0:a]atrim=start={ci(s.SrcStart)}:end={ci(s.SrcEnd)},asetpts=PTS-STARTPTS{Atempo(s.Speed)},aresample=48000,aformat=sample_fmts=fltp:channel_layouts=stereo{af}[a{n}];");
                }
                if (s.FreezeAt != null && audio && af != "") { /* el silencio no necesita fundido */ }
                parts.Append(audio ? $"[v{n}][a{n}]" : $"[v{n}]");
                n++;
                cursor = Math.Max(cursor, s.End);
            }
            f.Append(parts).Append($"concat=n={n}:v=1:a={(audio ? 1 : 0)}[vo]" + (audio ? "[ao]" : ""));
            string aout = audio ? "[ao]" : null;
            if (mus != null)
            {
                // Música de fondo: su trozo, con su volumen y sus fundidos, puesta en su lugar y mezclada con el audio del video.
                double len = Math.Min(mus.Length, tot - mus.Position);
                var (mfi, mfo) = mus.Ramps(tot);
                long ms = (long)Math.Round(mus.Position * 1000);
                f.Append($";[1:a]atrim=start={ci(mus.SrcStart)}:duration={ci(len)},asetpts=PTS-STARTPTS,aresample=48000,aformat=sample_fmts=fltp:channel_layouts=stereo,volume={ci(mus.Volume)}");
                if (mfi > 0.01) f.Append($",afade=t=in:st=0:d={ci(mfi)}");
                if (mfo > 0.01) f.Append($",afade=t=out:st={ci(Math.Max(0, len - mfo))}:d={ci(mfo)}");
                if (ms > 0) f.Append($",adelay={ms}|{ms}");
                f.Append($",apad=whole_dur={ci(tot)},atrim=duration={ci(tot)}[mus]");
                if (audio) { f.Append(";[ao][mus]amix=inputs=2:duration=first:dropout_transition=0:normalize=0[am]"); aout = "[am]"; }
                else aout = "[mus]";
            }
            string maps = aout != null ? $"-map \"[vo]\" -map \"{aout}\" -c:a aac -b:a 160k" : "-map \"[vo]\" -an";
            string musIn = mus != null ? $" -i \"{mus.Path}\"" : "";
            var r = await FFmpeg.RunAsync($"-hide_banner -y -i \"{input}\"{musIn} -filter_complex \"{f}\" {maps} {FFmpeg.EncoderArgs()} \"{output}\"").ConfigureAwait(false);
            return r.code == 0 && File.Exists(output) ? output : null;
        }

        /// <summary>Forma de onda de la música: el pico de cada 1/20 s del archivo.</summary>
        public static float[] ReadPeaks(string file)
        {
            string raw = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Captura de L", "onda-" + Guid.NewGuid().ToString("N") + ".raw");
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(raw));
                var r = FFmpeg.Run($"-hide_banner -y -i \"{file}\" -vn -ac 1 -ar 8000 -f s16le \"{raw}\"");
                if (r.code != 0 || !File.Exists(raw)) return Array.Empty<float>();
                var bytes = File.ReadAllBytes(raw);
                int per = (int)(8000 / PeaksPerSecond);
                var peaks = new List<float>();
                int cur = 0, n = 0;
                for (int i = 0; i + 1 < bytes.Length; i += 2)
                {
                    int v = Math.Abs((int)BitConverter.ToInt16(bytes, i));
                    if (v > cur) cur = v;
                    if (++n == per) { peaks.Add(cur / 32768f); cur = 0; n = 0; }
                }
                if (n > 0) peaks.Add(cur / 32768f);
                float mx = Math.Max(0.05f, peaks.Count == 0 ? 1 : peaks.Max());
                return peaks.Select(x => Math.Min(1, x / mx)).ToArray();
            }
            catch { return Array.Empty<float>(); }
            finally { try { File.Delete(raw); } catch { } }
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
        const double Inset = 8, RulerH = 20, TrackY = 24, TrackH = 46, LaneH = 18, MusicY = 76, MusicH = 24;
        /// <summary>Las filas de anotaciones van debajo del video (y de la música, si hay).</summary>
        double LaneY0 => cut.Music == null ? 78 : MusicY + MusicH + 6;

        enum DragKind { None, Playhead, SegMove, SegTrim, Mark, Transition, TransitionMove, Music }
        int musicPart;
        VideoMusic musicOrig;
        VideoTransition dragTr;
        double dragTrAt, dragTrGrab;
        double? moveTrT;          // transición que se arrastra a otro corte: dónde va
        Guid? moveTrTarget;       // el corte donde va a caer

        // Colores: anotaciones celeste, zoom verde caña (pasto) pastel, transiciones verde azulado.
        static readonly Color MarkColor = Color.FromRgb(0x7D, 0xC7, 0xF5);
        static readonly Color ZoomColor = Color.FromRgb(0x99, 0xD6, 0x85);
        static readonly Color TransitionColor = Color.FromRgb(0x33, 0xA8, 0x9E);
        static readonly Color MusicColor = Color.FromRgb(0xC2, 0xA3, 0xF2);

        Rect MusicRect(VideoMusic m)
        {
            double x0 = X(m.Position), x1 = Math.Max(x0 + 8, X(m.VisibleEnd(Total)));
            return new Rect(x0, MusicY, x1 - x0, MusicH);
        }

        /// <summary>Música bajo el puntero: 0 = el medio, 1/2 = sus puntas, 3/4 = tiradores de los fundidos; -1 = nada.</summary>
        int MusicHit(Point p)
        {
            var m = cut.Music;
            if (m == null) return -1;
            var r = MusicRect(m);
            var rr = r; rr.Inflate(6, 2);
            if (!rr.Contains(p)) return -1;
            if (Math.Abs(p.X - r.Left) <= 7) return 1;
            if (Math.Abs(p.X - r.Right) <= 7) return 2;
            var (fi, fo) = m.Ramps(Total);
            if (Math.Abs(p.X - (r.Left + fi * Pps)) <= 5) return 3;
            if (Math.Abs(p.X - (r.Right - fo * Pps)) <= 5) return 4;
            return 0;
        }

        Rect TransitionRect(double at, double d)
        {
            double w = Math.Max(14, d * Pps);
            return new Rect(X(at) - w / 2, TrackY + TrackH / 2 - 9, w, 18);
        }

        /// <summary>Transición bajo el puntero: 0 = el medio, 1/2 = sus puntas (se jalan para alargarla o acortarla).</summary>
        VideoTransition TransitionHit(Point p, out double at, out int part)
        {
            at = 0; part = 0;
            foreach (var (tr, j, d) in cut.ActiveTransitions())
            {
                var r = TransitionRect(j, d);
                var rr = r; rr.Inflate(4, 4);
                if (!rr.Contains(p)) continue;
                at = j;
                part = Math.Abs(p.X - r.Left) <= 6 ? 1 : Math.Abs(p.X - r.Right) <= 6 ? 2 : 0;
                return tr;
            }
            return null;
        }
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
        protected override Size MeasureOverride(Size s) => new Size(0, Lanes > 0 ? LaneY0 + Lanes * LaneH + 2 : (cut.Music == null ? TrackY + TrackH + 6 : MusicY + MusicH + 6));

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
                    string tag = s.FreezeAt != null ? "❄ " : Math.Abs(s.Speed - 1) > 0.001 ? "×" + VideoCutModel.SpeedText(s.Speed) + " · " : "";
                    var ft = new FormattedText(tag + s.Length.ToString("0.0", CultureInfo.InvariantCulture) + " s", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, durTf, 9, Brushes.White, dpi);
                    var pill = new Rect(r.Left + r.Width / 2 - (ft.Width + 8) / 2, r.Bottom - ft.Height - 7, ft.Width + 8, ft.Height + 2);
                    dc.DrawRoundedRectangle(Theme.Brush(0x000000, 140), null, pill, 4, 4);
                    dc.DrawText(ft, new Point(pill.Left + 4, pill.Top + 1));
                }
                dc.Pop();
                dc.DrawRoundedRectangle(null, new Pen(sel ? Theme.Accent : Theme.Brush(0x000000, 140), sel ? 2.5 : 1.5), r, 6, 6);
                // Corchetes [ ] en las puntas: dónde empieza y termina el trozo (se jalan para recortar).
                if (r.Width > 16) DrawBrackets(dc, r, sel ? (Brush)Theme.Accent : Brushes.White);
            }
            // Transiciones (verde azulado) sobre la unión de dos tramos.
            foreach (var (tr, j0, d) in cut.ActiveTransitions())
            {
                double j = j0;
                if (drag == DragKind.TransitionMove && dragTr != null && dragTr.Id == tr.Id && moveTrT.HasValue)
                {
                    // Mientras se arrastra: una marca en el corte donde va a caer y la cápsula sigue al puntero.
                    foreach (var jj in cut.Junctions())
                        if (moveTrTarget == jj.after)
                            dc.DrawRoundedRectangle(new SolidColorBrush(TransitionColor), null, new Rect(X(jj.at) - 1.5, TrackY - 4, 3, TrackH + 8), 1.5, 1.5);
                    j = moveTrT.Value;
                }
                var r = TransitionRect(j, d);
                bool tsel = cut.SelectedTransition == tr.Id;
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)(tsel ? 255 : 225), TransitionColor.R, TransitionColor.G, TransitionColor.B)),
                    new Pen(tsel ? Brushes.White : Theme.Brush(0x000000, 90), tsel ? 2 : 1), r, 9, 9);
                var pen = new Pen(Brushes.White, 1.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                double cx = r.Left + r.Width / 2, cy = r.Top + r.Height / 2;
                dc.DrawLine(pen, new Point(cx - 5, cy - 4), new Point(cx, cy)); dc.DrawLine(pen, new Point(cx, cy), new Point(cx - 5, cy + 4));
                dc.DrawLine(pen, new Point(cx + 5, cy - 4), new Point(cx, cy)); dc.DrawLine(pen, new Point(cx, cy), new Point(cx + 5, cy + 4));
            }
            // Música de fondo (lila), con su forma de onda y sus fundidos.
            if (cut.Music != null)
            {
                var m = cut.Music;
                var r = MusicRect(m);
                bool msel = cut.MusicSelected;
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)(msel ? 255 : 205), MusicColor.R, MusicColor.G, MusicColor.B)), null, r, 6, 6);
                dc.PushClip(new RectangleGeometry(r, 6, 6));
                if (cut.MusicPeaks.Length > 0 && cut.MusicPeaksPath == m.Path)
                {
                    var wave = Theme.Brush(0x6B4DB3, 140);
                    double mid = r.Top + r.Height / 2, amp = (r.Height - 6) / 2;
                    for (double xx = Math.Max(r.Left, 0); xx < Math.Min(r.Right, ActualWidth); xx += 2)
                    {
                        double src = m.SrcStart + (xx - r.Left) / Pps;
                        int i = (int)(src * VideoCutModel.PeaksPerSecond);
                        double v = i >= 0 && i < cut.MusicPeaks.Length ? cut.MusicPeaks[i] : 0;
                        double hh = Math.Max(1, v * amp);
                        dc.DrawRectangle(wave, null, new Rect(xx, mid - hh, 1.4, hh * 2));
                    }
                }
                var (mfi, mfo) = m.Ramps(Total);
                double mxi = Math.Min(r.Right, r.Left + mfi * Pps), mxo = Math.Max(r.Left, r.Right - mfo * Pps);
                var mshade = Theme.Brush(0x000000, 36);
                dc.DrawRectangle(mshade, null, new Rect(r.Left, r.Top, mxi - r.Left, r.Height));
                dc.DrawRectangle(mshade, null, new Rect(mxo, r.Top, r.Right - mxo, r.Height));
                var mpen = new Pen(Theme.Brush(0x000000, 115), 1.2);
                dc.DrawLine(mpen, new Point(r.Left, r.Bottom), new Point(mxi, r.Top));
                dc.DrawLine(mpen, new Point(mxo, r.Top), new Point(r.Right, r.Bottom));
                foreach (double hx in new[] { mxi, mxo })
                    if (hx > r.Left + 3 && hx < r.Right - 3) dc.DrawRoundedRectangle(Theme.Brush(0x000000, 153), null, new Rect(hx - 1.25, r.Top + 2, 2.5, r.Height - 4), 1, 1);
                dc.Pop();
                if (r.Width > 60)
                {
                    var ft = new FormattedText("♪ " + System.IO.Path.GetFileNameWithoutExtension(m.Path) + "  " + (int)Math.Round(m.Volume * 100) + "%",
                        CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(Theme.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                        9.5, Theme.Brush(0x000000, 180), VisualTreeHelper.GetDpi(this).PixelsPerDip);
                    double tx = Math.Max(r.Left + 8, Math.Min(r.Right - ft.Width - 8, Inset + 4));
                    if (ft.Width < r.Width - 16) dc.DrawText(ft, new Point(tx, r.Top + 1));
                }
                dc.DrawRoundedRectangle(null, new Pen(msel ? Brushes.White : Theme.Brush(0x000000, 77), msel ? 2 : 1), r, 6, 6);
                if (r.Width > 16) DrawBrackets(dc, r, msel ? (Brush)Theme.Accent : Brushes.White);
            }
            // Anotaciones (cada una en su fila).
            for (int i = 0; i < marks.Marks.Count; i++)
            {
                var m = marks.Marks[i];
                bool sel = marks.Selected == m.Id;
                var c = m.Kind == VideoMarkKind.Zoom ? ZoomColor : MarkColor;
                var lr = LaneRect(i, m);
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)(sel ? 255 : 192), c.R, c.G, c.B)), sel ? new Pen(Theme.Brush(0x000000, 120), 1) : null, lr, 4, 4);
                // Entrada y salida (en el zoom: acercar y alejar) más claras en las puntas de la barra.
                if (m.HasRamps && lr.Width > 8)
                {
                    var (fi, fo) = marks.Ramps(m);
                    dc.PushClip(new RectangleGeometry(lr, 4, 4));
                    // Rampa de entrada (aparece / acercar) y de salida (desaparece / alejar): zona más oscura con su diagonal.
                    double xi = Math.Min(lr.Right, lr.Left + fi * Pps), xo = Math.Max(lr.Left, lr.Right - fo * Pps);
                    var shade = Theme.Brush(0x000000, 41);
                    dc.DrawRectangle(shade, null, new Rect(lr.Left, lr.Top, xi - lr.Left, lr.Height));
                    dc.DrawRectangle(shade, null, new Rect(xo, lr.Top, lr.Right - xo, lr.Height));
                    var rampPen = new Pen(Theme.Brush(0x000000, 115), 1.2);
                    dc.DrawLine(rampPen, new Point(lr.Left, lr.Bottom), new Point(xi, lr.Top));
                    dc.DrawLine(rampPen, new Point(xo, lr.Top), new Point(lr.Right, lr.Bottom));
                    // Tiradores donde termina la entrada y empieza la salida: se jalan.
                    foreach (double hx in new[] { xi, xo })
                        if (hx > lr.Left + 2 && hx < lr.Right - 2) dc.DrawRoundedRectangle(Theme.Brush(0x000000, 153), null, new Rect(hx - 1.25, lr.Top + 1, 2.5, lr.Height - 2), 1, 1);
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
                double ts = s.FreezeAt ?? s.SrcStart + (xk - r.Left + tw / 2) / Pps * s.Speed;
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
            if (MusicHit(p) > 0) return false;
            return !(OnTrack(p) && (Edge(p, out _) != null || TransitionHit(p, out _, out _) != null));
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
            int mpart = MusicHit(p);
            if (mpart >= 0)
            {
                cut.MusicSelected = true; cut.Selected = null; cut.SelectedTransition = null; marks.Selected = null;
                musicOrig = cut.Music.Copy();
                // Si la música pasa del final del video, su fin se toma donde se ve.
                if (mpart == 2 && musicOrig.End > Total) musicOrig.SrcEnd = musicOrig.SrcStart + (Total - musicOrig.Position);
                drag = DragKind.Music; musicPart = mpart;
                marks.Notify();
                InvalidateVisual();
                return;
            }
            cut.MusicSelected = false;
            if (OnTrack(p))
            {
                // Transición: se elige; sus puntas se jalan para alargarla o acortarla.
                var th = TransitionHit(p, out double tat, out int tpart);
                if (th != null)
                {
                    cut.SelectedTransition = th.Id; cut.Selected = null; marks.Selected = null;
                    dragTr = th; dragTrAt = tat;
                    if (tpart != 0) drag = DragKind.Transition;
                    else { drag = DragKind.TransitionMove; dragTrGrab = tp - tat; }
                    marks.Notify();
                    InvalidateVisual();
                    return;
                }
                cut.SelectedTransition = null;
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
                case DragKind.Music:
                {
                    if (!moved) { cut.Snapshot(); moved = true; }
                    var o = musicOrig;
                    var m = cut.Music;
                    if (m == null) break;
                    double d = tp - downT;
                    switch (musicPart)
                    {
                        case 0:
                        {
                            // Se pega al inicio y al cabezal.
                            double pos = Math.Max(0, o.Position + d), snap = 8 / Pps;
                            foreach (var target in new[] { 0, marks.Current }) if (Math.Abs(pos - target) < snap) pos = target;
                            m.Position = pos;
                            break;
                        }
                        case 1:
                        {
                            double ns = Math.Min(Math.Max(0, o.SrcStart + d), o.SrcEnd - 0.3);
                            if (o.Position + (ns - o.SrcStart) < 0) ns = o.SrcStart - o.Position;
                            m.SrcStart = ns; m.Position = o.Position + (ns - o.SrcStart);
                            break;
                        }
                        case 2: m.SrcEnd = Math.Min(o.Duration, Math.Max(o.SrcStart + 0.3, o.SrcEnd + d)); break;
                        case 3: m.FadeIn = Math.Max(0, Math.Min(tp - o.Position, o.VisibleEnd(Total) - o.Position - o.FadeOut)); break;
                        default: m.FadeOut = Math.Max(0, Math.Min(o.VisibleEnd(Total) - tp, o.VisibleEnd(Total) - o.Position - o.FadeIn)); break;
                    }
                    marks.Notify();
                    break;
                }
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
                    // Congelado: sus bordes solo cambian cuánto dura (hasta 60 s). Con velocidad, el original avanza más rápido.
                    double sp = o.Speed;
                    double minSrc = o.FreezeAt != null ? o.SrcEnd - 60 : 0;
                    double maxSrc = o.FreezeAt != null ? o.SrcStart + 60 : cut.SourceDuration;
                    if (dragLeft)
                    {
                        double ns = Math.Max(minSrc, Math.Min(o.SrcEnd - 0.1 * sp, o.SrcStart + dt * sp));
                        if (!cut.Magnet)
                        {
                            double lo = others.Where(x => x.End <= o.Position + 0.001).Select(x => x.End).DefaultIfEmpty(0).Max();
                            double pos = Math.Max(lo, o.Position + (ns - o.SrcStart) / sp);
                            ns = o.SrcStart + (pos - o.Position) * sp;
                            dragSeg.Position = pos;
                        }
                        dragSeg.SrcStart = ns;
                    }
                    else
                    {
                        double ne = Math.Min(maxSrc, Math.Max(o.SrcStart + 0.1 * sp, o.SrcEnd + dt * sp));
                        if (!cut.Magnet)
                        {
                            double hi = others.Where(x => x.Position >= o.End - 0.001).Select(x => x.Position).DefaultIfEmpty(double.PositiveInfinity).Min();
                            if (!double.IsInfinity(hi)) ne = Math.Min(ne, o.SrcStart + (hi - o.Position) * sp);
                        }
                        dragSeg.SrcEnd = ne;
                    }
                    if (cut.Magnet) cut.Pack();
                    cut.ClampTransitions();
                    trimLineX = X(dragLeft ? dragSeg.Position : dragSeg.End);
                    break;
                }
                case DragKind.Transition:
                {
                    // Más larga o más corta, siempre centrada en la unión.
                    if (!moved) { cut.Snapshot(); moved = true; }
                    dragTr.Duration = Math.Max(0.2, Math.Min(3, 2 * Math.Abs(tp - dragTrAt)));
                    cut.ClampTransitions();
                    break;
                }
                case DragKind.TransitionMove:
                {
                    // Se arrastra a cualquier corte: al soltar se pega al más cercano.
                    double c = tp - dragTrGrab;
                    var js = cut.Junctions();
                    moveTrT = c;
                    moveTrTarget = js.Count == 0 ? (Guid?)null : js.OrderBy(j => Math.Abs(j.at - c)).First().after;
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
            if ((drag == DragKind.SegMove || drag == DragKind.SegTrim || drag == DragKind.Transition || drag == DragKind.Music) && moved) cut.Commit();
            if (drag == DragKind.TransitionMove && moveTrTarget.HasValue && dragTr != null && dragTr.After != moveTrTarget.Value)
            {
                cut.Snapshot();
                cut.MoveTransition(dragTr.Id, moveTrTarget.Value);
                cut.Commit();
            }
            drag = DragKind.None; trimLineX = null; moved = false; moveTrT = null; moveTrTarget = null;
            ReleaseMouseCapture();
            Hover(e.GetPosition(this));
        }

        void Hover(Point p)
        {
            if (drag == DragKind.None) trimLineX = null;
            int mh = MusicHit(p);
            if (OnPlayhead(p)) Cursor = Cursors.SizeWE;
            else if (mh >= 0) Cursor = mh == 1 ? MarkCursors.Trim(true) : mh == 2 ? MarkCursors.Trim(false) : mh >= 3 ? Cursors.SizeWE : Cursors.SizeAll;
            else if (OnTrack(p) && TransitionHit(p, out _, out int tp2) != null) Cursor = tp2 == 0 ? Cursors.SizeAll : Cursors.SizeWE;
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
