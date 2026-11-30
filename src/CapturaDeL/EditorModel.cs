using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CapturaDeL
{
    public enum Tool { Select, Rect, FilledRect, Ellipse, Line, Arrow, Text, Pixelate, Spotlight, Counter, Pencil, Highlighter, Image }
    public enum ArrowStyle { Standard, Fancy, Curved, Double }
    public enum TextStyle { Standard, Rounded, Outlined, Mono, Box, MonoBox, RoundedBox }
    public enum BlurMode { Pixelate, Secure, Smooth, Blackout }
    public enum SpotShape { Rounded, Rect, Ellipse }
    public enum CounterStyle { Numbers, Upper, Roman, Lower }
    public enum CropRatio { Free, Original, Square, R4x3, R3x2, R16x9, R16x10, R3x4, R9x16 }
    public enum BGRatio { Auto, Square, R4x3, R3x2, R16x9, R16x10, R4x5, R9x16 }
    public enum BGKind { None, Gradient, Wallpaper, Blurred, Color }

    public static class ToolInfo
    {
        public static readonly Tool[] Toolbar = { Tool.Select, Tool.Rect, Tool.FilledRect, Tool.Ellipse, Tool.Line, Tool.Arrow, Tool.Text, Tool.Pixelate, Tool.Spotlight, Tool.Counter, Tool.Pencil, Tool.Highlighter };

        public static string Title(Tool t) => t switch
        {
            Tool.Select => "Seleccionar", Tool.Rect => "Rectángulo", Tool.FilledRect => "Rectángulo relleno",
            Tool.Ellipse => "Elipse", Tool.Line => "Línea", Tool.Arrow => "Flecha", Tool.Text => "Texto",
            Tool.Pixelate => "Ocultar", Tool.Spotlight => "Foco", Tool.Counter => "Números", Tool.Pencil => "Lápiz",
            Tool.Highlighter => "Resaltador", Tool.Image => "Imagen", _ => t.ToString(),
        };

        public static string Icon(Tool t) => t switch
        {
            Tool.Select => "select", Tool.Rect => "rect", Tool.FilledRect => "filledRect", Tool.Ellipse => "ellipse",
            Tool.Line => "line", Tool.Arrow => "arrow", Tool.Text => "text", Tool.Pixelate => "pixelate",
            Tool.Spotlight => "spotlight", Tool.Counter => "counter", Tool.Pencil => "pencil", Tool.Highlighter => "highlighter",
            _ => "image",
        };

        public static bool UsesWidth(Tool t) => t is Tool.Rect or Tool.Ellipse or Tool.Line or Tool.Arrow or Tool.Pencil or Tool.Highlighter or Tool.Counter;
        public static bool UsesColor(Tool t) => !(t is Tool.Select or Tool.Pixelate or Tool.Spotlight or Tool.Image);

        public static string Title(ArrowStyle s) => s switch { ArrowStyle.Fancy => "Elegante", ArrowStyle.Curved => "Curva", ArrowStyle.Double => "Doble", _ => "Normal" };
        public static string Icon(ArrowStyle s) => s switch { ArrowStyle.Fancy => "arrowFancy", ArrowStyle.Curved => "arrowCurved", ArrowStyle.Double => "arrowDouble", _ => "arrowStd" };
        public static string Title(TextStyle s) => s switch
        {
            TextStyle.Rounded => "Redondeado", TextStyle.Outlined => "Contorno", TextStyle.Mono => "Mono",
            TextStyle.Box => "Caja", TextStyle.MonoBox => "Caja mono", TextStyle.RoundedBox => "Caja redondeada", _ => "Normal",
        };
        public static bool HasBox(TextStyle s) => s is TextStyle.Box or TextStyle.MonoBox or TextStyle.RoundedBox;
        public static string Title(BlurMode m) => m switch { BlurMode.Secure => "Desenfoque seguro", BlurMode.Smooth => "Desenfoque suave", BlurMode.Blackout => "Tapar en negro", _ => "Pixelar" };
        public static string Icon(BlurMode m) => m switch { BlurMode.Secure => "blurSecure", BlurMode.Smooth => "blurSmooth", BlurMode.Blackout => "blackout", _ => "pixelate" };
        public static string Title(SpotShape s) => s switch { SpotShape.Rect => "Rectángulo", SpotShape.Ellipse => "Elipse", _ => "Rectángulo redondeado" };
        public static string Icon(SpotShape s) => s switch { SpotShape.Rect => "shapeRect", SpotShape.Ellipse => "shapeEllipse", _ => "shapeRounded" };
        public static string Title(CounterStyle s) => s switch { CounterStyle.Upper => "A, B, C, D …", CounterStyle.Roman => "I, II, III, IV …", CounterStyle.Lower => "a, b, c, d …", _ => "1, 2, 3, 4 …" };

        public static string Label(CounterStyle s, int n)
        {
            switch (s)
            {
                case CounterStyle.Upper: return Letters(n);
                case CounterStyle.Lower: return Letters(n).ToLowerInvariant();
                case CounterStyle.Roman: return Roman(n);
                default: return n.ToString();
            }
        }

        static string Letters(int n)
        {
            if (n <= 0) return n.ToString();
            string o = "";
            while (n > 0) { int r = (n - 1) % 26; o = (char)('A' + r) + o; n = (n - 1) / 26; }
            return o;
        }

        static string Roman(int n)
        {
            if (n <= 0 || n >= 4000) return n.ToString();
            var t = new (int, string)[] { (1000, "M"), (900, "CM"), (500, "D"), (400, "CD"), (100, "C"), (90, "XC"), (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I") };
            string o = "";
            foreach (var (k, s) in t) while (n >= k) { o += s; n -= k; }
            return o;
        }

        public static string Title(CropRatio r) => r switch
        {
            CropRatio.Free => "Libre", CropRatio.Original => "Original", CropRatio.Square => "1:1", CropRatio.R4x3 => "4:3",
            CropRatio.R3x2 => "3:2", CropRatio.R16x9 => "16:9", CropRatio.R16x10 => "16:10", CropRatio.R3x4 => "3:4", _ => "9:16",
        };

        public static double? Value(CropRatio r, Size original) => r switch
        {
            CropRatio.Free => null,
            CropRatio.Original => original.Height > 0 ? original.Width / original.Height : (double?)null,
            CropRatio.Square => 1, CropRatio.R4x3 => 4.0 / 3, CropRatio.R3x2 => 1.5, CropRatio.R16x9 => 16.0 / 9,
            CropRatio.R16x10 => 1.6, CropRatio.R3x4 => 0.75, _ => 9.0 / 16,
        };

        public static string Title(BGRatio r) => r switch
        {
            BGRatio.Auto => "Auto", BGRatio.Square => "1:1", BGRatio.R4x3 => "4:3", BGRatio.R3x2 => "3:2", BGRatio.R16x9 => "16:9",
            BGRatio.R16x10 => "16:10", BGRatio.R4x5 => "4:5", _ => "9:16",
        };

        public static double? Value(BGRatio r) => r switch
        {
            BGRatio.Auto => null, BGRatio.Square => 1, BGRatio.R4x3 => 4.0 / 3, BGRatio.R3x2 => 1.5, BGRatio.R16x9 => 16.0 / 9,
            BGRatio.R16x10 => 1.6, BGRatio.R4x5 => 0.8, _ => 9.0 / 16,
        };
    }

    /// <summary>Formato de una parte del texto.</summary>
    public class TextSpan
    {
        public int Start { get; set; }
        public int Length { get; set; }
        public bool? Bold { get; set; }
        public bool? Italic { get; set; }
        public bool Underline { get; set; }
        public bool Strike { get; set; }
        public string Color { get; set; }
        public TextSpan Clone() => (TextSpan)MemberwiseClone();
    }

    public class Annotation
    {
        public Guid Id = Guid.NewGuid();
        public Tool Tool;
        public Point Start, End;
        public Point? Control;
        public List<Point> Points = new List<Point>();
        public Color Color = Colors.Red;
        public double Width = 3;
        public string Text = "";
        public double FontSize = 48;
        public TextStyle TextStyle;
        public ArrowStyle ArrowStyle;
        public BlurMode BlurMode;
        public double Intensity = 0.5;
        public SpotShape SpotShape;
        public double Radius;
        public string Name;
        public int Number;
        public CounterStyle CounterStyle;
        public List<TextSpan> Spans = new List<TextSpan>();
        public BitmapSource Image;
        public double Rotation;       // grados, positivo = sentido horario
        public bool Hidden;

        public Annotation Clone()
        {
            var a = (Annotation)MemberwiseClone();
            a.Points = new List<Point>(Points);
            a.Spans = Spans.Select(s => s.Clone()).ToList();
            return a;
        }

        public Rect Rect => new Rect(new Point(Math.Min(Start.X, End.X), Math.Min(Start.Y, End.Y)), new Point(Math.Max(Start.X, End.X), Math.Max(Start.Y, End.Y)));

        public Rect PointsBounds
        {
            get
            {
                if (Points.Count == 0) return Rect;
                double x0 = Points.Min(p => p.X), x1 = Points.Max(p => p.X), y0 = Points.Min(p => p.Y), y1 = Points.Max(p => p.Y);
                return new Rect(x0, y0, x1 - x0, y1 - y0);
            }
        }

        public bool IsCurved => Tool == Tool.Arrow && ArrowStyle == ArrowStyle.Curved;
        public bool CanRotate => !(Tool is Tool.Pixelate or Tool.Spotlight or Tool.Select);
        public bool IsRotated => CanRotate && Math.Abs(Rotation) > 0.001;

        public static Point DefaultControl(Point a, Point b)
        {
            var m = new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1) return m;
            return new Point(m.X - dy / len * len * 0.25, m.Y + dx / len * len * 0.25);
        }

        public Point CurveMid
        {
            get
            {
                var c = Control ?? DefaultControl(Start, End);
                return new Point(0.25 * Start.X + 0.5 * c.X + 0.25 * End.X, 0.25 * Start.Y + 0.5 * c.Y + 0.25 * End.Y);
            }
        }

        public List<Point> CurvePoints(int n = 24)
        {
            var c = Control ?? DefaultControl(Start, End);
            var l = new List<Point>();
            for (int i = 0; i <= n; i++)
            {
                double t = (double)i / n, u = 1 - t;
                l.Add(new Point(u * u * Start.X + 2 * u * t * c.X + t * t * End.X, u * u * Start.Y + 2 * u * t * c.Y + t * t * End.Y));
            }
            return l;
        }

        /// <summary>Caja sin girar.</summary>
        public Rect FrameBox
        {
            get
            {
                switch (Tool)
                {
                    case Tool.Pencil: case Tool.Highlighter: return PointsBounds;
                    case Tool.Text: case Tool.Counter: return Bounds();
                    case Tool.Arrow when IsCurved: return Bounds();
                    default: return Rect;
                }
            }
        }

        public Point Pivot
        {
            get
            {
                if (Tool is Tool.Arrow or Tool.Line) return new Point((Start.X + End.X) / 2, (Start.Y + End.Y) / 2);
                var b = FrameBox;
                return new Point(b.X + b.Width / 2, b.Y + b.Height / 2);
            }
        }

        public Point ToWorld(Point p)
        {
            if (!IsRotated) return p;
            var c = Pivot; double t = Rotation * Math.PI / 180, dx = p.X - c.X, dy = p.Y - c.Y;
            return new Point(c.X + dx * Math.Cos(t) - dy * Math.Sin(t), c.Y + dx * Math.Sin(t) + dy * Math.Cos(t));
        }

        public Point ToLocal(Point p)
        {
            if (!IsRotated) return p;
            var c = Pivot; double t = -Rotation * Math.PI / 180, dx = p.X - c.X, dy = p.Y - c.Y;
            return new Point(c.X + dx * Math.Cos(t) - dy * Math.Sin(t), c.Y + dx * Math.Sin(t) + dy * Math.Cos(t));
        }

        public Rect Bounds()
        {
            switch (Tool)
            {
                case Tool.Pencil:
                case Tool.Highlighter:
                    { var b = PointsBounds; b.Inflate(Width * 2, Width * 2); return b; }
                case Tool.Text: return new Rect(Start, EditorRender.TextSize(this));
                case Tool.Counter:
                    { var s = EditorRender.CounterSize(this); return new Rect(Start.X - s.Width / 2, Start.Y - s.Height / 2, s.Width, s.Height); }
                case Tool.Arrow when IsCurved:
                    {
                        var pts = CurvePoints(12);
                        var r = new Rect(pts[0], pts[0]);
                        foreach (var q in pts) r.Union(q);
                        r.Inflate(Width * 2, Width * 2);
                        return r;
                    }
                case Tool.Arrow:
                case Tool.Line:
                    { var r = Rect; r.Inflate(Width * 2, Width * 2); return r; }
                default: return Rect;
            }
        }

        static double DistSeg(Point p, Point a, Point b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
            if (l2 < 0.0001) return (p - a).Length;
            double t = Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2));
            return (p - new Point(a.X + t * dx, a.Y + t * dy)).Length;
        }

        public bool Hits(Point world, double tol, bool generous)
        {
            var p = ToLocal(world);
            switch (Tool)
            {
                case Tool.Arrow when IsCurved:
                    {
                        var pts = CurvePoints();
                        for (int i = 1; i < pts.Count; i++) if (DistSeg(p, pts[i - 1], pts[i]) <= Width + tol) return true;
                        return false;
                    }
                case Tool.Arrow:
                case Tool.Line:
                    return DistSeg(p, Start, End) <= Math.Max(Width, 4) / 2 + tol + (Tool == Tool.Arrow && ArrowStyle == ArrowStyle.Fancy ? Width * 2 : 0);
                case Tool.Pencil:
                case Tool.Highlighter:
                    {
                        double w = (Tool == Tool.Highlighter ? Width * 4 : Width) / 2 + tol;
                        if (Points.Count == 1) return (p - Points[0]).Length <= w;
                        for (int i = 1; i < Points.Count; i++) if (DistSeg(p, Points[i - 1], Points[i]) <= w) return true;
                        return false;
                    }
                case Tool.Rect:
                case Tool.Ellipse:
                case Tool.Spotlight:
                    {
                        var r = Rect;
                        if (generous) { r.Inflate(tol, tol); return r.Contains(p); }
                        double pad = Math.Max(Width, 4) / 2 + tol;
                        var outer = r; outer.Inflate(pad, pad);
                        var inner = r;
                        if (inner.Width > pad * 2 && inner.Height > pad * 2) { inner.Inflate(-pad, -pad); return outer.Contains(p) && !inner.Contains(p); }
                        return outer.Contains(p);
                    }
                default:
                    {
                        var b = Bounds(); b.Inflate(tol, tol);
                        return b.Contains(p);
                    }
            }
        }

        public void Move(double dx, double dy) => TransformPoints(q => new Point(q.X + dx, q.Y + dy));

        public void TransformPoints(Func<Point, Point> f)
        {
            Start = f(Start); End = f(End);
            if (Control.HasValue) Control = f(Control.Value);
            Points = Points.Select(f).ToList();
        }
    }

    /// <summary>Estado del editor de anotaciones.</summary>
    public class EditorModel
    {
        public static readonly double[] WidthPresets = { 1, 2, 3, 5, 8, 12 };
        public static readonly double[] TextSizes = { 10, 12, 16, 20, 24, 30, 36, 48, 72, 96, 144, 216, 288 };

        public event Action Changed;          // algo que se dibuja cambió
        public event Action OptionsChanged;   // cambió la herramienta u opciones

        public BitmapSource Image { get; private set; }
        public BitmapSource Original { get; }
        public double Scale { get; private set; }
        public int ImageVersion { get; private set; }
        public List<Annotation> Annotations = new List<Annotation>();
        public Guid? SelectedId;
        public Annotation Selected => SelectedId.HasValue ? Annotations.FirstOrDefault(a => a.Id == SelectedId.Value) : null;

        Tool tool = Tool.Arrow;
        public Tool Tool
        {
            get => tool;
            set
            {
                if (value != Tool.Select && value != tool) SelectedId = null;
                tool = value;
                if (value != Tool.Select && value != Tool.Image) LastDrawTool = value;
                OptionsChanged?.Invoke();
                Changed?.Invoke();
            }
        }
        public Tool LastDrawTool = Tool.Arrow;

        // Opciones (también se aplican a la anotación seleccionada)
        public Color Color = Theme.Hex(0xFF2D2D);
        public double WidthPt = 3;
        public double FontSizePt = 24;
        public ArrowStyle ArrowStyle = ArrowStyle.Standard;
        public TextStyle TextStyle = TextStyle.Standard;
        public BlurMode BlurMode = BlurMode.Pixelate;
        public double BlurIntensity = 0.5;
        public SpotShape SpotShape = SpotShape.Rounded;
        public double SpotRadius = 18;
        public double SpotIntensity = 0.55;
        public CounterStyle CounterStyle = CounterStyle.Numbers;
        public int CounterStart = 1;

        // Fondo
        public BGKind BgKind = BGKind.None;
        public int BgGradient;
        public string BgWallpaper;
        public int BgBlur;          // 0 normal, 1 claro, 2 oscuro
        public Color BgColor = Colors.White;
        public double Padding = 48;
        public double Inset = 0;
        public bool AutoBalance;
        public double Shadow = 0.5;
        public double Corners = 10;
        public int Alignment = 4;
        public BGRatio BgRatio = BGRatio.Auto;
        public bool HasBackground => BgKind != BGKind.None;

        // Recorte
        public bool CropMode;
        public Rect CropDraft;
        public CropRatio CropRatio = CropRatio.Free;

        // Caché
        public readonly Dictionary<string, BitmapSource> HideCache = new Dictionary<string, BitmapSource>();
        BitmapSource blurredBg;
        int blurredVersion = -1;
        Color? edgeColor;

        class Snap { public List<Annotation> Ann; public BitmapSource Img; public double Scale; }
        readonly Stack<Snap> undo = new Stack<Snap>();
        readonly Stack<Snap> redo = new Stack<Snap>();
        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;

        public EditorModel(BitmapSource img, double scale)
        {
            Image = Imaging.ToBgra(img);
            Original = Image;
            Scale = Math.Max(1, scale);
            LoadLast();
        }

        public void Notify() => Changed?.Invoke();
        public void NotifyOptions() { OptionsChanged?.Invoke(); Changed?.Invoke(); SaveLast(); }

        // ---------- Deshacer ----------

        public void PushUndo()
        {
            undo.Push(new Snap { Ann = Annotations.Select(a => a.Clone()).ToList(), Img = Image, Scale = Scale });
            if (undo.Count > 80) { var arr = undo.ToArray(); undo.Clear(); for (int i = arr.Length - 2; i >= 0; i--) undo.Push(arr[i]); }
            redo.Clear();
        }

        /// <summary>Quita el último punto de deshacer sin cambiar nada (un clic que no movió nada).</summary>
        public void DiscardUndo() { if (undo.Count > 0) undo.Pop(); }

        public void Undo()
        {
            if (undo.Count == 0) return;
            redo.Push(new Snap { Ann = Annotations.Select(a => a.Clone()).ToList(), Img = Image, Scale = Scale });
            Restore(undo.Pop());
        }

        public void Redo()
        {
            if (redo.Count == 0) return;
            undo.Push(new Snap { Ann = Annotations.Select(a => a.Clone()).ToList(), Img = Image, Scale = Scale });
            Restore(redo.Pop());
        }

        void Restore(Snap s)
        {
            Annotations = s.Ann;
            if (!ReferenceEquals(Image, s.Img)) { Image = s.Img; ImageVersion++; HideCache.Clear(); edgeColor = null; }
            Scale = s.Scale;
            if (SelectedId.HasValue && Selected == null) SelectedId = null;
            Changed?.Invoke();
            OptionsChanged?.Invoke();
        }

        // ---------- Anotaciones ----------

        public Annotation NewAnnotation(Tool t, Point p)
        {
            var a = new Annotation
            {
                Tool = t, Start = p, End = p, Color = Color, Width = WidthPt * Scale,
                FontSize = FontSizePt * Scale, TextStyle = TextStyle, ArrowStyle = ArrowStyle, BlurMode = BlurMode,
                Intensity = t == Tool.Spotlight ? SpotIntensity : BlurIntensity, SpotShape = SpotShape, Radius = SpotRadius * Scale,
                CounterStyle = CounterStyle,
            };
            if (t == Tool.Pencil || t == Tool.Highlighter) a.Points.Add(p);
            if (t == Tool.Counter) a.Number = NextCounterNumber();
            return a;
        }

        public int NextCounterNumber()
        {
            int n = Annotations.Count(a => a.Tool == Tool.Counter);
            return CounterStart + n;
        }

        public void RenumberCounters()
        {
            int n = CounterStart;
            foreach (var a in Annotations.Where(a => a.Tool == Tool.Counter)) a.Number = n++;
            Changed?.Invoke();
        }

        public void Add(Annotation a)
        {
            PushUndo();
            Annotations.Add(a);
            Changed?.Invoke();
        }

        public void Delete(Guid id)
        {
            var a = Annotations.FirstOrDefault(x => x.Id == id);
            if (a == null) return;
            PushUndo();
            Annotations.Remove(a);
            if (SelectedId == id) SelectedId = null;
            if (a.Tool == Tool.Counter) RenumberCounters();
            Changed?.Invoke();
            OptionsChanged?.Invoke();
        }

        public void Duplicate()
        {
            var s = Selected;
            if (s == null) return;
            PushUndo();
            var c = s.Clone();
            c.Id = Guid.NewGuid();
            c.Name = null;
            c.Move(12 * Scale, 12 * Scale);
            if (c.Tool == Tool.Counter) c.Number = NextCounterNumber();
            Annotations.Add(c);
            SelectedId = c.Id;
            Changed?.Invoke();
        }

        public void Reorder(Guid id, int newIndex)
        {
            var a = Annotations.FirstOrDefault(x => x.Id == id);
            if (a == null) return;
            PushUndo();
            Annotations.Remove(a);
            newIndex = Math.Max(0, Math.Min(Annotations.Count, newIndex));
            Annotations.Insert(newIndex, a);
            if (a.Tool == Tool.Counter) RenumberCounters();
            Changed?.Invoke();
        }

        /// <summary>Lleva la capa delante de todas (último lugar de la lista).</summary>
        public void BringToFront(Guid id)
        {
            var a = Annotations.FirstOrDefault(x => x.Id == id);
            if (a == null || Annotations.IndexOf(a) == Annotations.Count - 1) return;
            PushUndo();
            Annotations.Remove(a);
            Annotations.Add(a);
            if (a.Tool == Tool.Counter) RenumberCounters();
            Changed?.Invoke();
        }

        /// <summary>Lleva la capa detrás de todas (primer lugar de la lista).</summary>
        public void SendToBack(Guid id)
        {
            var a = Annotations.FirstOrDefault(x => x.Id == id);
            if (a == null || Annotations.IndexOf(a) == 0) return;
            PushUndo();
            Annotations.Remove(a);
            Annotations.Insert(0, a);
            if (a.Tool == Tool.Counter) RenumberCounters();
            Changed?.Invoke();
        }

        public void ToggleHidden(Guid id)
        {
            var a = Annotations.FirstOrDefault(x => x.Id == id);
            if (a == null) return;
            PushUndo();
            a.Hidden = !a.Hidden;
            if (a.Hidden && SelectedId == id) SelectedId = null;
            Changed?.Invoke();
            OptionsChanged?.Invoke();
        }

        public void Rename(Guid id, string name)
        {
            var a = Annotations.FirstOrDefault(x => x.Id == id);
            if (a == null) return;
            a.Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
            Changed?.Invoke();
        }

        public string LayerName(Annotation a)
        {
            if (!string.IsNullOrEmpty(a.Name)) return a.Name;
            if (a.Tool == Tool.Text && !string.IsNullOrWhiteSpace(a.Text)) return a.Text.Split('\n')[0];
            if (a.Tool == Tool.Counter) return $"{ToolInfo.Title(a.Tool)} {ToolInfo.Label(a.CounterStyle, a.Number)}";
            int n = Annotations.Where(x => x.Tool == a.Tool).ToList().IndexOf(a) + 1;
            return $"{ToolInfo.Title(a.Tool)} {n}";
        }

        /// <summary>Aplica las opciones actuales a la anotación seleccionada.</summary>
        public void ApplyToSelected(Action<Annotation> f)
        {
            var s = Selected;
            if (s == null) { NotifyOptions(); return; }
            PushUndo();
            f(s);
            NotifyOptions();
        }

        public void SetColor(Color c) { Color = c; ApplyToSelected(a => { if (ToolInfo.UsesColor(a.Tool)) a.Color = c; }); }
        public void SetWidth(double w) { WidthPt = w; ApplyToSelected(a => { if (ToolInfo.UsesWidth(a.Tool)) a.Width = w * Scale; }); }
        public void SetFontSize(double f) { FontSizePt = f; ApplyToSelected(a => { if (a.Tool == Tool.Text) a.FontSize = f * Scale; }); }
        public void SetArrowStyle(ArrowStyle st)
        {
            ArrowStyle = st;
            ApplyToSelected(a =>
            {
                if (a.Tool != Tool.Arrow) return;
                a.ArrowStyle = st;
                if (st == ArrowStyle.Curved && a.Control == null) a.Control = Annotation.DefaultControl(a.Start, a.End);
            });
        }
        public void SetTextStyle(TextStyle st) { TextStyle = st; ApplyToSelected(a => { if (a.Tool == Tool.Text) a.TextStyle = st; }); }
        public void SetBlurMode(BlurMode m) { BlurMode = m; ApplyToSelected(a => { if (a.Tool == Tool.Pixelate) a.BlurMode = m; }); }
        public void SetBlurIntensity(double v) { BlurIntensity = v; var s = Selected; if (s != null && s.Tool == Tool.Pixelate) s.Intensity = v; NotifyOptions(); }
        public void SetSpotShape(SpotShape v) { SpotShape = v; ApplyToSelected(a => { if (a.Tool == Tool.Spotlight) a.SpotShape = v; }); }
        public void SetSpotRadius(double v) { SpotRadius = v; var s = Selected; if (s != null && s.Tool == Tool.Spotlight) s.Radius = v * Scale; NotifyOptions(); }
        public void SetSpotIntensity(double v) { SpotIntensity = v; var s = Selected; if (s != null && s.Tool == Tool.Spotlight) s.Intensity = v; NotifyOptions(); }
        public void SetCounterStyle(CounterStyle st)
        {
            CounterStyle = st;
            if (Annotations.Any(a => a.Tool == Tool.Counter && a.CounterStyle != st))
            {
                PushUndo();
                foreach (var a in Annotations.Where(a => a.Tool == Tool.Counter)) a.CounterStyle = st;
            }
            NotifyOptions();
        }
        public void SetCounterStart(int v) { CounterStart = Math.Max(0, Math.Min(9999, v)); RenumberCounters(); NotifyOptions(); }

        /// <summary>Tecla ¿ y ': cambia el tamaño de la herramienta activa.</summary>
        public void BumpSize(int d)
        {
            var t = Selected?.Tool ?? Tool;
            double Step(double[] list, double v)
            {
                int i = 0; double best = double.MaxValue;
                for (int k = 0; k < list.Length; k++) if (Math.Abs(list[k] - v) < best) { best = Math.Abs(list[k] - v); i = k; }
                return list[Math.Max(0, Math.Min(list.Length - 1, i + d))];
            }
            switch (t)
            {
                case Tool.Text: SetFontSize(Step(TextSizes, FontSizePt)); break;
                case Tool.Spotlight: SetSpotRadius(Math.Max(0, Math.Min(80, SpotRadius + d * 4))); break;
                case Tool.Pixelate: SetBlurIntensity(Math.Max(0, Math.Min(1, BlurIntensity + d * 0.1))); break;
                default: SetWidth(Step(WidthPresets, WidthPt)); break;
            }
        }

        // ---------- Imagen: girar, voltear, recortar, cambiar tamaño ----------

        public void Orient(string op)
        {
            PushUndo();
            int w = Image.PixelWidth, h = Image.PixelHeight;
            Transform t; Func<Point, Point> f;
            switch (op)
            {
                case "left": t = new RotateTransform(-90); f = p => new Point(p.Y, w - p.X); break;
                case "right": t = new RotateTransform(90); f = p => new Point(h - p.Y, p.X); break;
                case "flipH": t = new ScaleTransform(-1, 1); f = p => new Point(w - p.X, p.Y); break;
                default: t = new ScaleTransform(1, -1); f = p => new Point(p.X, h - p.Y); break;
            }
            Image = Imaging.Transform(Image, t);
            ImageVersion++; HideCache.Clear(); edgeColor = null;
            foreach (var a in Annotations)
            {
                if (a.Tool == Tool.Text || a.Tool == Tool.Counter)
                {
                    // El texto y los números no se voltean: solo se mueve su centro.
                    var b = a.Bounds();
                    var c = f(new Point(b.X + b.Width / 2, b.Y + b.Height / 2));
                    a.Move(c.X - (b.X + b.Width / 2), c.Y - (b.Y + b.Height / 2));
                }
                else a.TransformPoints(f);
                if (op == "left" || op == "right")
                {
                    if (a.Tool is Tool.Rect or Tool.FilledRect or Tool.Ellipse or Tool.Pixelate or Tool.Spotlight or Tool.Image)
                    {
                        var r = a.Rect; a.Start = r.TopLeft; a.End = r.BottomRight;
                    }
                }
            }
            Changed?.Invoke();
        }

        public void EnterCrop()
        {
            CropMode = true;
            SelectedId = null;
            CropDraft = new Rect(0, 0, Image.PixelWidth, Image.PixelHeight);
            ApplyRatioToDraft();
            Changed?.Invoke();
            OptionsChanged?.Invoke();
        }

        public void CancelCrop() { CropMode = false; Changed?.Invoke(); OptionsChanged?.Invoke(); }

        public void ApplyRatioToDraft()
        {
            var v = ToolInfo.Value(CropRatio, new Size(Original.PixelWidth, Original.PixelHeight));
            if (v == null || !CropMode) { Changed?.Invoke(); return; }
            var r = CropDraft;
            double cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            double w = r.Width, h = w / v.Value;
            if (h > r.Height) { h = r.Height; w = h * v.Value; }
            w = Math.Min(w, Image.PixelWidth); h = Math.Min(h, Image.PixelHeight);
            CropDraft = new Rect(Math.Max(0, Math.Min(Image.PixelWidth - w, cx - w / 2)), Math.Max(0, Math.Min(Image.PixelHeight - h, cy - h / 2)), w, h);
            Changed?.Invoke();
        }

        public void ApplyCrop()
        {
            var r = CropDraft;
            int x = (int)Math.Round(r.X), y = (int)Math.Round(r.Y), w = (int)Math.Round(r.Width), h = (int)Math.Round(r.Height);
            CropMode = false;
            if (w < 2 || h < 2 || (x == 0 && y == 0 && w == Image.PixelWidth && h == Image.PixelHeight)) { Changed?.Invoke(); OptionsChanged?.Invoke(); return; }
            PushUndo();
            Image = Imaging.Crop(Image, new Int32Rect(x, y, w, h));
            ImageVersion++; HideCache.Clear(); edgeColor = null;
            foreach (var a in Annotations) a.Move(-x, -y);
            Changed?.Invoke();
            OptionsChanged?.Invoke();
        }

        public void ResizeImage(int w, int h)
        {
            if (w < 2 || h < 2 || (w == Image.PixelWidth && h == Image.PixelHeight)) return;
            PushUndo();
            double fx = (double)w / Image.PixelWidth, fy = (double)h / Image.PixelHeight;
            Image = Imaging.Resize(Image, w, h);
            ImageVersion++; HideCache.Clear(); edgeColor = null;
            foreach (var a in Annotations)
            {
                a.TransformPoints(p => new Point(p.X * fx, p.Y * fy));
                double f = Math.Sqrt(fx * fy);
                a.Width *= f; a.FontSize *= f; a.Radius *= f;
            }
            CropDraft = new Rect(0, 0, w, h);
            Changed?.Invoke();
        }

        public void InsertImage(BitmapSource img)
        {
            if (img == null) return;
            double maxW = Image.PixelWidth * 0.6, maxH = Image.PixelHeight * 0.6;
            double f = Math.Min(1, Math.Min(maxW / img.PixelWidth, maxH / img.PixelHeight));
            double w = img.PixelWidth * f, h = img.PixelHeight * f;
            var a = new Annotation
            {
                Tool = Tool.Image, Image = img,
                Start = new Point((Image.PixelWidth - w) / 2, (Image.PixelHeight - h) / 2),
            };
            a.End = new Point(a.Start.X + w, a.Start.Y + h);
            Add(a);
            SelectedId = a.Id;
            Tool = Tool.Select;
        }

        // ---------- Fondo y lienzo ----------

        public Color EdgeColor
        {
            get
            {
                if (!AutoBalance) return Colors.White;
                edgeColor ??= Imaging.AverageEdgeColor(Image);
                return edgeColor.Value;
            }
        }

        public BitmapSource BlurredImage
        {
            get
            {
                if (blurredBg == null || blurredVersion != ImageVersion)
                {
                    blurredBg = Imaging.FastBlur(Image, Math.Max(Image.PixelWidth, Image.PixelHeight) * 0.06);
                    blurredVersion = ImageVersion;
                }
                return blurredBg;
            }
        }

        /// <summary>Lienzo sin fondo: la imagen más lo que se salga (si «Ampliar el lienzo» está activo).</summary>
        /// <summary>Mientras se arrastra, el lienzo no cambia de tamaño (evita saltos).</summary>
        public Rect? FrozenExtent;

        public Rect CanvasExtent
        {
            get
            {
                if (FrozenExtent.HasValue) return FrozenExtent.Value;
                var r = new Rect(0, 0, Image.PixelWidth, Image.PixelHeight);
                if (!Settings.Current.AutoExpandCanvas || CropMode) return r;
                foreach (var a in Annotations.Where(a => !a.Hidden && a.Tool != Tool.Spotlight && a.Tool != Tool.Pixelate))
                {
                    var b = a.Bounds();
                    if (a.IsRotated)
                    {
                        var c1 = a.ToWorld(b.TopLeft); var bb = new Rect(c1, c1);
                        bb.Union(a.ToWorld(b.TopRight)); bb.Union(a.ToWorld(b.BottomLeft)); bb.Union(a.ToWorld(b.BottomRight));
                        b = bb;
                    }
                    r.Union(b);
                }
                return new Rect(Math.Floor(r.X), Math.Floor(r.Y), Math.Ceiling(r.Width), Math.Ceiling(r.Height));
            }
        }

        public class LayoutInfo
        {
            public Size Size;      // tamaño final en píxeles
            public Rect Content;   // zona de la captura (con borde interior)
            public Rect Image;     // dónde va la imagen
            public Point Origin;   // desplazamiento de las coordenadas de la imagen
        }

        public LayoutInfo Layout()
        {
            double w = Image.PixelWidth, h = Image.PixelHeight;
            if (CropMode) return new LayoutInfo { Size = new Size(w, h), Content = new Rect(0, 0, w, h), Image = new Rect(0, 0, w, h), Origin = new Point(0, 0) };
            if (!HasBackground)
            {
                var ext = CanvasExtent;
                return new LayoutInfo { Size = ext.Size, Content = new Rect(-ext.X, -ext.Y, w, h), Image = new Rect(-ext.X, -ext.Y, w, h), Origin = new Point(-ext.X, -ext.Y) };
            }
            double inset = Inset * Scale, pad = Padding * Scale;
            double cw = w + inset * 2, ch = h + inset * 2;
            double tw = cw + pad * 2, th = ch + pad * 2;
            var ratio = ToolInfo.Value(BgRatio);
            if (ratio.HasValue)
            {
                if (tw / th < ratio.Value) tw = th * ratio.Value; else th = tw / ratio.Value;
            }
            int col = Alignment % 3, row = Alignment / 3;
            double fx = col == 0 ? 0 : col == 1 ? 0.5 : 1, fy = row == 0 ? 0 : row == 1 ? 0.5 : 1;
            double cx = pad + (tw - cw - pad * 2) * fx, cy = pad + (th - ch - pad * 2) * fy;
            var content = new Rect(cx, cy, cw, ch);
            var image = new Rect(cx + inset, cy + inset, w, h);
            return new LayoutInfo { Size = new Size(Math.Round(tw), Math.Round(th)), Content = content, Image = image, Origin = image.TopLeft };
        }

        // ---------- Exportar ----------

        public BitmapSource Export()
        {
            var L = Layout();
            var v = EditorRender.Scene(this, null, null, true);
            return Imaging.Render(v, (int)Math.Round(L.Size.Width), (int)Math.Round(L.Size.Height));
        }

        // ---------- Últimos ajustes ----------

        void LoadLast()
        {
            var d = Settings.Current.EditorLast;
            if (d == null || d.Count == 0) return;
            try
            {
                string S(string k) => d.TryGetValue(k, out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
                double? N(string k) => d.TryGetValue(k, out var e) && e.ValueKind == JsonValueKind.Number ? e.GetDouble() : (double?)null;
                bool? B(string k) => d.TryGetValue(k, out var e) && (e.ValueKind == JsonValueKind.True || e.ValueKind == JsonValueKind.False) ? e.GetBoolean() : (bool?)null;
                if (Enum.TryParse(S("tool"), out Tool t) && t != Tool.Select && t != Tool.Image) { tool = t; LastDrawTool = t; }
                if (S("color") != null) Color = Theme.FromHexString(S("color"));
                WidthPt = N("width") ?? WidthPt;
                FontSizePt = N("font") ?? FontSizePt;
                if (Enum.TryParse(S("arrow"), out ArrowStyle a)) ArrowStyle = a;
                if (Enum.TryParse(S("textStyle"), out TextStyle ts)) TextStyle = ts;
                if (Enum.TryParse(S("blur"), out BlurMode bm)) BlurMode = bm;
                BlurIntensity = N("blurIntensity") ?? BlurIntensity;
                if (Enum.TryParse(S("spotShape"), out SpotShape ss)) SpotShape = ss;
                SpotRadius = N("spotRadius") ?? SpotRadius;
                SpotIntensity = N("spotIntensity") ?? SpotIntensity;
                if (Enum.TryParse(S("counterStyle"), out CounterStyle cs)) CounterStyle = cs;
                if (Enum.TryParse(S("bgKind"), out BGKind bk)) BgKind = bk;
                BgGradient = (int)(N("bgGradient") ?? 0);
                BgWallpaper = S("bgWallpaper");
                BgBlur = (int)(N("bgBlur") ?? 0);
                if (S("bgColor") != null) BgColor = Theme.FromHexString(S("bgColor"));
                Padding = N("padding") ?? Padding;
                Inset = N("inset") ?? Inset;
                AutoBalance = B("autoBalance") ?? AutoBalance;
                Shadow = N("shadow") ?? Shadow;
                Corners = N("corners") ?? Corners;
                Alignment = (int)(N("alignment") ?? Alignment);
                if (Enum.TryParse(S("bgRatio"), out BGRatio br)) BgRatio = br;
                if (BgKind == BGKind.Wallpaper && (BgWallpaper == null || !System.IO.File.Exists(BgWallpaper))) BgKind = BGKind.None;
            }
            catch { }
        }

        public void SaveLast()
        {
            var o = new Dictionary<string, object>
            {
                ["tool"] = LastDrawTool.ToString(), ["color"] = Theme.ToHex(Color), ["width"] = WidthPt, ["font"] = FontSizePt,
                ["arrow"] = ArrowStyle.ToString(), ["textStyle"] = TextStyle.ToString(), ["blur"] = BlurMode.ToString(),
                ["blurIntensity"] = BlurIntensity, ["spotShape"] = SpotShape.ToString(), ["spotRadius"] = SpotRadius,
                ["spotIntensity"] = SpotIntensity, ["counterStyle"] = CounterStyle.ToString(), ["bgKind"] = BgKind.ToString(),
                ["bgGradient"] = BgGradient, ["bgWallpaper"] = BgWallpaper ?? "", ["bgBlur"] = BgBlur, ["bgColor"] = Theme.ToHex(BgColor),
                ["padding"] = Padding, ["inset"] = Inset, ["autoBalance"] = AutoBalance, ["shadow"] = Shadow, ["corners"] = Corners,
                ["alignment"] = Alignment, ["bgRatio"] = BgRatio.ToString(),
            };
            var json = JsonSerializer.Serialize(o);
            Settings.Current.EditorLast = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
            Settings.Save();
        }
    }
}
