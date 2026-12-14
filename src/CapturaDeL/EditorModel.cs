using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CapturaDeL
{
    public enum Tool { Select, Rect, FilledRect, Ellipse, Polygon, Star, Line, Arrow, Text, Pixelate, Spotlight, Magnifier, Counter, Pencil, Highlighter, Image, Stamp, Formula, TextGrab, Eyedropper }
    public enum ArrowStyle { Standard, Fancy, Curved, Double }
    public enum TextStyle { Standard, Rounded, Outlined, Mono, Box, MonoBox, RoundedBox, Bubble }
    public enum BlurMode { Pixelate, Secure, Smooth, Blackout }
    public enum SpotShape { Rounded, Rect, Ellipse }
    public enum CounterStyle { Numbers, Upper, Roman, Lower }
    public enum CropRatio { Free, Original, Square, R4x3, R3x2, R16x9, R16x10, R3x4, R9x16 }
    public enum BGRatio { Auto, Square, R4x3, R3x2, R16x9, R16x10, R4x5, R9x16 }
    public enum BGKind { None, Gradient, Wallpaper, Blurred, Color }

    public static class ToolInfo
    {
        /// <summary>Herramientas de la barra (igual que en Mac). El rectángulo relleno se elige con «Relleno».</summary>
        public static readonly Tool[] Toolbar = { Tool.Select, Tool.Ellipse, Tool.Rect, Tool.Polygon, Tool.Star, Tool.Line, Tool.Arrow, Tool.Text, Tool.Formula, Tool.Stamp, Tool.Pixelate, Tool.Spotlight, Tool.Magnifier, Tool.Counter, Tool.Pencil, Tool.Highlighter, Tool.TextGrab, Tool.Eyedropper };

        public static string Title(Tool t) => t switch
        {
            Tool.Select => "Mover", Tool.Rect => "Rectángulo", Tool.FilledRect => "Rectángulo",
            Tool.Ellipse => "Elipse", Tool.Polygon => "Polígono", Tool.Star => "Estrella", Tool.Line => "Línea", Tool.Arrow => "Flecha", Tool.Text => "Texto",
            Tool.Pixelate => "Ocultar", Tool.Spotlight => "Foco", Tool.Magnifier => "Lupa", Tool.Counter => "Números", Tool.Pencil => "Dibujar",
            Tool.Highlighter => "Resaltador", Tool.Image => "Imagen",
            Tool.Stamp => "Sellos", Tool.Formula => "Fórmula", Tool.TextGrab => "Copiar texto", Tool.Eyedropper => "Cuentagotas", _ => t.ToString(),
        };

        public static string Icon(Tool t) => t switch
        {
            Tool.Select => "select", Tool.Rect => "rect", Tool.FilledRect => "filledRect", Tool.Ellipse => "ellipse",
            Tool.Polygon => "polygon", Tool.Star => "star7", Tool.Magnifier => "magnifier",
            Tool.Line => "line", Tool.Arrow => "arrow", Tool.Text => "text", Tool.Pixelate => "pixelate",
            Tool.Spotlight => "spotlight", Tool.Counter => "counter", Tool.Pencil => "pencil", Tool.Highlighter => "highlighter",
            Tool.Stamp => "stamp", Tool.Formula => "formula", Tool.TextGrab => "textGrab", Tool.Eyedropper => "eyedropper",
            _ => "image",
        };

        /// <summary>Elementos que llevan sombra (se puede quitar o cambiar desde la barra de arriba o el clic derecho).</summary>
        public static bool HasShadow(Tool t) => !(t is Tool.Select or Tool.Pixelate or Tool.Spotlight or Tool.Highlighter or Tool.TextGrab or Tool.Eyedropper);
        public static bool UsesWidth(Tool t) => t is Tool.Rect or Tool.Ellipse or Tool.Polygon or Tool.Star or Tool.Line or Tool.Arrow or Tool.Pencil or Tool.Highlighter or Tool.Counter or Tool.Magnifier;
        public static bool UsesColor(Tool t) => !(t is Tool.Select or Tool.Pixelate or Tool.Spotlight or Tool.Image or Tool.TextGrab or Tool.Eyedropper);
        public static bool CanFill(Tool t) => t is Tool.Rect or Tool.FilledRect or Tool.Ellipse or Tool.Polygon or Tool.Star;

        public static string Title(ArrowStyle s) => s switch { ArrowStyle.Fancy => "Elegante", ArrowStyle.Curved => "Curva", ArrowStyle.Double => "Doble", _ => "Normal" };
        public static string Icon(ArrowStyle s) => s switch { ArrowStyle.Fancy => "arrowFancy", ArrowStyle.Curved => "arrowCurved", ArrowStyle.Double => "arrowDouble", _ => "arrowStd" };
        public static string Title(TextStyle s) => s switch
        {
            TextStyle.Rounded => "Redondeado", TextStyle.Outlined => "Contorno", TextStyle.Mono => "Mono",
            TextStyle.Box => "Caja", TextStyle.MonoBox => "Caja mono", TextStyle.RoundedBox => "Caja redondeada", TextStyle.Bubble => "Globo", _ => "Normal",
        };
        public static bool HasBox(TextStyle s) => s is TextStyle.Box or TextStyle.MonoBox or TextStyle.RoundedBox or TextStyle.Bubble;
        /// <summary>Estilos con un color «de fondo» propio: las cajas y el contorno.</summary>
        public static bool HasBackdrop(TextStyle s) => HasBox(s) || s == TextStyle.Outlined;
        /// <summary>Redondeo por defecto de la caja (0 = rectas, 1 = cápsula).</summary>
        public static double DefaultBoxRound(TextStyle s) => s switch { TextStyle.MonoBox => 0, TextStyle.RoundedBox => 1, TextStyle.Bubble => 0.55, _ => 0.4 };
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
        /// <summary>Tipo de letra propio de esta parte (nombre de la familia).</summary>
        public string Font { get; set; }
        /// <summary>Tamaño propio de esta parte (píxeles de la imagen).</summary>
        public double? Size { get; set; }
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
        public int Sides = 5;         // polígono: lados; estrella: puntas
        public double StarRatio = 0.5;
        public bool Filled;           // elipse, polígono y estrella con relleno
        public double? BoxRound;      // texto con caja: redondeo (0 rectas … 1 cápsula)
        public Color? BoxColor;       // texto: color de la caja o del contorno
        public double? OutlineSize;   // texto con contorno: grosor (fracción del tamaño de letra)
        public double Zoom = 2.5;     // lupa: aumento
        public Guid? GroupId;         // elementos agrupados se eligen y mueven juntos
        public bool Locked;           // bloqueado: no se mueve ni se elige con un clic
        public string FontName;       // texto: tipo de letra (null = el del estilo)
        public Rect? ImageCrop;       // imagen: parte visible (0…1 de la imagen original; null = toda)
        public double Shadow = 1;     // sombra: 0 = sin sombra, 1 = la de siempre, 2 = el doble

        /// <summary>La imagen tal como se ve (con su recorte).</summary>
        public BitmapSource VisibleImage
        {
            get
            {
                if (Image == null || !ImageCrop.HasValue) return Image;
                var c = ImageCrop.Value;
                int W = Image.PixelWidth, H = Image.PixelHeight;
                var r = Imaging.Clamp(new Int32Rect((int)Math.Round(c.X * W), (int)Math.Round(c.Y * H), (int)Math.Round(c.Width * W), (int)Math.Round(c.Height * H)), W, H);
                if (r.Width < 1 || r.Height < 1) return Image;
                return new CroppedBitmap(Image, r);
            }
        }

        /// <summary>Dónde quedaría la imagen entera (sin recorte), con el mismo tamaño en pantalla.</summary>
        public Rect FullImageRect
        {
            get
            {
                var r = Rect;
                if (!ImageCrop.HasValue || ImageCrop.Value.Width <= 0 || ImageCrop.Value.Height <= 0) return r;
                var c = ImageCrop.Value;
                double fw = r.Width / c.Width, fh = r.Height / c.Height;
                return new Rect(r.X - c.X * fw, r.Y - c.Y * fh, fw, fh);
            }
        }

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
        public bool CanRotate => !(Tool is Tool.Pixelate or Tool.Spotlight or Tool.Magnifier or Tool.Select);
        public bool IsRotated => CanRotate && Math.Abs(Rotation) > 0.001;
        public bool IsPolygonal => Tool == Tool.Polygon || Tool == Tool.Star;
        /// <summary>Figuras con «Tamaño» (deslizador y Ctrl al jalar un vértice o una esquina).</summary>
        public bool CanScale => Tool is Tool.Rect or Tool.FilledRect or Tool.Ellipse or Tool.Polygon or Tool.Star or Tool.Magnifier;

        public static Point DefaultControl(Point a, Point b)
        {
            var m = new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            double dx = b.X - a.X, dy = b.Y - a.Y;
            return new Point(m.X - dy * 0.25, m.Y + dx * 0.25);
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

        // ---------- Polígonos y estrellas ----------

        /// <summary>Vértices: regulares al crearlos; luego, los que el usuario movió.</summary>
        public List<Point> PolygonVertices => Points.Count >= 3 ? Points : RegularVertices(Rect, Sides, Tool == Tool.Star ? StarRatio : (double?)null);

        public Rect PolygonBounds
        {
            get
            {
                var v = PolygonVertices;
                if (v.Count == 0) return Rect;
                var r = new Rect(v[0], v[0]);
                foreach (var q in v) r.Union(q);
                return r;
            }
        }

        /// <summary>Polígono regular (o estrella) dentro del cuadrado mayor que cabe en r.</summary>
        public static List<Point> RegularVertices(Rect r, int sides, double? star)
        {
            int n = Math.Max(3, Math.Min(24, sides));
            var c = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
            double R = Math.Min(r.Width, r.Height) / 2;
            var o = new List<Point>();
            if (star.HasValue)
            {
                for (int i = 0; i < 2 * n; i++)
                {
                    double ang = -Math.PI / 2 + i * Math.PI / n;
                    double rr = i % 2 == 0 ? R : R * Math.Max(0.1, Math.Min(0.95, star.Value));
                    o.Add(new Point(c.X + rr * Math.Cos(ang), c.Y + rr * Math.Sin(ang)));
                }
            }
            else
            {
                // Un vértice arriba si los lados son impares; un lado abajo (apoyado) si son pares.
                double off = -Math.PI / 2 + (n % 2 == 0 ? Math.PI / n : 0);
                for (int i = 0; i < n; i++)
                {
                    double ang = off + i * 2 * Math.PI / n;
                    o.Add(new Point(c.X + R * Math.Cos(ang), c.Y + R * Math.Sin(ang)));
                }
            }
            return o;
        }

        public void MakeRegular()
        {
            var v = PolygonVertices;
            if (v.Count == 0) return;
            var c = new Point(v.Average(p => p.X), v.Average(p => p.Y));
            double R = v.Max(p => (p - c).Length);
            Points = RegularVertices(new Rect(c.X - R, c.Y - R, 2 * R, 2 * R), Sides, Tool == Tool.Star ? StarRatio : (double?)null);
        }

        /// <summary>Largo de la punta de la flecha (Normal y Elegante se ven del mismo tamaño).</summary>
        public double ArrowHeadLength
        {
            get
            {
                double len = (End - Start).Length;
                bool fancy = ArrowStyle == ArrowStyle.Fancy;
                double share = ArrowStyle == ArrowStyle.Double ? 0.28 : (fancy ? 0.41 : 0.36);
                double perWidth = fancy ? 25 : 22;
                return Math.Max(1, Math.Min(len * share, Math.Max(16, Width * perWidth)));
            }
        }

        /// <summary>Caja sin girar.</summary>
        public Rect FrameBox
        {
            get
            {
                switch (Tool)
                {
                    case Tool.Pencil: case Tool.Highlighter: return PointsBounds;
                    case Tool.Polygon: case Tool.Star: return PolygonBounds;
                    case Tool.Text: case Tool.Counter: case Tool.Stamp: case Tool.Formula: return Bounds();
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
                case Tool.Stamp: return Stamps.Bounds(this);
                case Tool.Formula: return new Rect(Start, CapturaDeL.Formula.Size(this));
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
                case Tool.Polygon:
                case Tool.Star:
                    { var r = PolygonBounds; r.Inflate(Width, Width); return r; }
                case Tool.Arrow:
                    { var r = Rect; double pad = Math.Max(Width * 2, ArrowHeadLength * 0.55); r.Inflate(pad, pad); return r; }
                case Tool.Line:
                    {
                        if (Points.Count > 0)
                        {
                            var smp = LineCurve.Samples(this, 10);
                            var rr = new Rect(smp[0], smp[0]);
                            foreach (var q in smp) rr.Union(q);
                            rr.Inflate(Width * 2, Width * 2);
                            return rr;
                        }
                        var r = Rect; r.Inflate(Width * 2, Width * 2); return r;
                    }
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

        static bool InPolygon(Point p, List<Point> v)
        {
            bool inside = false;
            for (int i = 0, j = v.Count - 1; i < v.Count; j = i++)
            {
                if (((v[i].Y > p.Y) != (v[j].Y > p.Y)) && (p.X < (v[j].X - v[i].X) * (p.Y - v[i].Y) / (v[j].Y - v[i].Y + 1e-12) + v[i].X)) inside = !inside;
            }
            return inside;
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
                    {
                        // Cuerpo y punta (la punta es mucho más ancha que el cuerpo).
                        double h = ArrowHeadLength;
                        if (DistSeg(p, Start, End) <= Math.Max(Width, 4) / 2 + tol) return true;
                        if ((p - End).Length <= h * 0.75 + tol) return true;
                        if (ArrowStyle == ArrowStyle.Double && (p - Start).Length <= h * 0.75 + tol) return true;
                        return false;
                    }
                case Tool.Line:
                    if (Points.Count > 0)
                    {
                        var smp = LineCurve.Samples(this);
                        for (int i = 1; i < smp.Count; i++) if (DistSeg(p, smp[i - 1], smp[i]) <= Math.Max(Width, 4) / 2 + tol) return true;
                        return false;
                    }
                    return DistSeg(p, Start, End) <= Math.Max(Width, 4) / 2 + tol;
                case Tool.Pencil:
                case Tool.Highlighter:
                    {
                        double w = (Tool == Tool.Highlighter ? Width * 4 : Width) / 2 + tol;
                        if (Points.Count == 1) return (p - Points[0]).Length <= w;
                        for (int i = 1; i < Points.Count; i++) if (DistSeg(p, Points[i - 1], Points[i]) <= w) return true;
                        return false;
                    }
                case Tool.Polygon:
                case Tool.Star:
                    {
                        var v = PolygonVertices;
                        if (v.Count < 3) return false;
                        if (InPolygon(p, v)) return true;          // también desde adentro, como los demás
                        for (int i = 0; i < v.Count; i++) if (DistSeg(p, v[i], v[(i + 1) % v.Count]) <= Math.Max(Width, 4) / 2 + tol) return true;
                        return false;
                    }
                case Tool.Rect:
                case Tool.Ellipse:
                case Tool.Spotlight:
                    {
                        // Rectángulos y elipses se toman también desde adentro; el foco solo por su borde (salvo si ya está elegido).
                        var r = Rect;
                        if (generous || Tool != Tool.Spotlight) { r.Inflate(tol, tol); return r.Contains(p); }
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

        /// <summary>Mover solo el cuerpo: la lupa separada se mueve sin llevarse el punto que amplía.</summary>
        public void MoveBody(double dx, double dy)
        {
            var keep = Tool == Tool.Magnifier ? Control : null;
            Move(dx, dy);
            if (keep.HasValue) Control = keep;
        }

        /// <summary>Agranda o achica la figura desde un punto (el centro), sin cambiar su forma.</summary>
        /// <summary>La lupa crece o se achica sin tocar el lugar que amplía: ni se mueve ni cambia de tamaño
        /// (el aumento sube o baja para que ese lugar quede igual). Solo se mueve con el mouse.</summary>
        public void ScaleBy(double f, Point c)
        {
            var keep = Tool == Tool.Magnifier ? Control : null;
            TransformPoints(q => new Point(c.X + (q.X - c.X) * f, c.Y + (q.Y - c.Y) * f));
            if (keep.HasValue)
            {
                Control = keep;
                Zoom = Math.Min(30, Math.Max(1.05, Zoom * f));
            }
        }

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

        // ---------- Selección (uno o varios con Ctrl + clic) ----------

        Guid? selectedId;
        bool keepingExtras;
        /// <summary>Elemento elegido (el principal). Cambiarlo deja de lado a los demás elegidos.</summary>
        public Guid? SelectedId
        {
            get => selectedId;
            set { selectedId = value; if (!keepingExtras) Extra.Clear(); }
        }
        public readonly HashSet<Guid> Extra = new HashSet<Guid>();
        public Annotation Selected => SelectedId.HasValue ? Annotations.FirstOrDefault(a => a.Id == SelectedId.Value) : null;

        /// <summary>Todos los elegidos: el principal primero.</summary>
        public List<Guid> SelectionIds
        {
            get
            {
                var o = new List<Guid>();
                if (SelectedId.HasValue) o.Add(SelectedId.Value);
                foreach (var a in Annotations) if (Extra.Contains(a.Id) && a.Id != SelectedId) o.Add(a.Id);
                return o;
            }
        }

        public bool IsSelected(Guid id) => id == SelectedId || Extra.Contains(id);

        /// <summary>El elemento y los demás de su grupo.</summary>
        public HashSet<Guid> GroupMembers(Guid id)
        {
            var g = Annotations.FirstOrDefault(a => a.Id == id)?.GroupId;
            if (g == null) return new HashSet<Guid> { id };
            return new HashSet<Guid>(Annotations.Where(a => a.GroupId == g).Select(a => a.Id));
        }

        /// <summary>Elige uno (con su grupo), dejando de lado los demás.</summary>
        public void SelectOnly(Guid id) => SetSelection(id, GroupMembers(id));

        public void SetSelection(Guid? primary, IEnumerable<Guid> extras)
        {
            keepingExtras = true;
            Select(primary);
            keepingExtras = false;
            Extra.Clear();
            foreach (var e in extras) if (e != primary) Extra.Add(e);
        }

        /// <summary>Ctrl + clic: suma o quita el elemento (y su grupo) de la selección.</summary>
        public void ToggleInSelection(Guid id)
        {
            var members = GroupMembers(id);
            var all = new HashSet<Guid>(SelectionIds);
            if (all.Contains(id))
            {
                all.ExceptWith(members);
                var primary = SelectionIds.Where(all.Contains).Cast<Guid?>().FirstOrDefault();
                SetSelection(primary, all);
            }
            else
            {
                all.UnionWith(members);
                SetSelection(SelectedId ?? id, all);
            }
            Changed?.Invoke(); OptionsChanged?.Invoke();
        }

        public void SelectAll()
        {
            var ids = Annotations.Where(a => !a.Hidden && !a.Locked).Select(a => a.Id).ToList();
            if (ids.Count == 0) return;
            SetSelection(ids.Last(), ids);
            Changed?.Invoke(); OptionsChanged?.Invoke();
        }

        /// <summary>Elige un elemento y pasa sus valores a las opciones de arriba.</summary>
        public void Select(Guid? id)
        {
            SelectedId = id;
            var a = Selected;
            if (a == null) return;
            if (ToolInfo.UsesColor(a.Tool)) Color = a.Color;
            if (ToolInfo.UsesWidth(a.Tool)) WidthPt = Math.Round(a.Width / Scale, 1);
            if (ToolInfo.HasShadow(a.Tool)) ObjShadow = a.Shadow;
            switch (a.Tool)
            {
                case Tool.Text:
                    FontSizePt = Math.Round(a.FontSize / Scale); TextStyle = a.TextStyle;
                    TextBoxRound = a.BoxRound ?? ToolInfo.DefaultBoxRound(a.TextStyle);
                    TextBoxColor = a.BoxColor;
                    TextOutline = a.OutlineSize ?? 0.085;
                    TextFontName = a.FontName;
                    break;
                case Tool.Arrow: ArrowStyle = a.ArrowStyle; break;
                case Tool.Pixelate: BlurMode = a.BlurMode; BlurIntensity = a.Intensity; break;
                case Tool.Spotlight: SpotShape = a.SpotShape; SpotIntensity = a.Intensity; SpotRadius = Math.Round(a.Radius / Scale); break;
                case Tool.Rect: case Tool.FilledRect: RectRadius = Math.Round(a.Radius / Scale); break;
                case Tool.Polygon: PolygonSides = a.Sides; break;
                case Tool.Star: StarPoints = a.Sides; StarRatio = a.StarRatio; break;
                case Tool.Counter: CounterStyle = a.CounterStyle; break;
                case Tool.Magnifier: MagnifierZoom = a.Zoom; MagnifierShape = a.SpotShape; MagnifierDetached = a.Control != null; break;
                case Tool.Stamp: StampGlyph = a.Text; StampSizePt = Math.Round(a.FontSize / Scale); break;
                case Tool.Formula: FontSizePt = Math.Round(a.FontSize / Scale); break;
            }
        }

        /// <summary>Donde apunta la colita de un globo nuevo: abajo, hacia la izquierda de la caja.</summary>
        public static Point DefaultBubbleTip(Annotation a)
        {
            var s = EditorRender.TextSize(a);
            return new Point(a.Start.X + s.Width * 0.22, a.Start.Y + s.Height + Math.Max(24, a.FontSize * 1.1));
        }

        // ---------- Sellos ----------

        public void PlaceStamp(Point p)
        {
            var a = NewAnnotation(Tool.Stamp, p);
            a.Text = StampGlyph;
            a.FontSize = StampSizePt * Scale;
            Add(a);
            SelectedId = a.Id;
        }

        // ---------- Fórmulas ----------

        public Guid NewFormula(Point p)
        {
            var a = NewAnnotation(Tool.Formula, p);
            a.Text = "";
            Add(a);
            SelectedId = a.Id;
            CapturaDeL.Formula.Warm();
            return a.Id;
        }

        /// <summary>Mientras se escribe: solo se pone si MathJax la entiende (si no, queda la última buena). Devuelve el aviso.</summary>
        public string SetFormula(Guid id, string tex, bool wait = false)
        {
            var a = Annotations.FirstOrDefault(x => x.Id == id);
            if (a == null) return null;
            var t = (tex ?? "").Trim();
            if (t.Length == 0) { a.Text = ""; Changed?.Invoke(); return null; }
            var s = wait ? CapturaDeL.Formula.GetNow(t) : CapturaDeL.Formula.Get(t);
            if (s == null) { a.Text = t; Changed?.Invoke(); return null; }   // se está preparando: se verá enseguida
            if (s.Error != null) return s.Error;
            a.Text = t;
            Changed?.Invoke();
            return null;
        }

        /// <summary>Fórmulas que se crearon y quedaron sin escribir: se quitan.</summary>
        public void RemoveEmptyFormulas()
        {
            if (Annotations.RemoveAll(a => a.Tool == Tool.Formula && string.IsNullOrWhiteSpace(a.Text)) > 0) Changed?.Invoke();
        }

        // ---------- Copiar texto de la captura ----------

        public async void CopyText(Rect r)
        {
            var area = Rect.Intersect(r, FullRect);
            if (area.IsEmpty || area.Width < 4 || area.Height < 4) return;
            var src = PixelSource().img;
            var ir = Imaging.Clamp(new Int32Rect((int)Math.Floor(area.X), (int)Math.Floor(area.Y), (int)Math.Ceiling(area.Width), (int)Math.Ceiling(area.Height)), src.PixelWidth, src.PixelHeight);
            var part = new CroppedBitmap(src, ir);
            part.Freeze();
            string text = ((await Ocr.Recognize(part)) ?? "").Trim();
            if (text.Length == 0) { HUD.Toast("No encontré texto ahí", "textGrab"); return; }
            try { System.Windows.Clipboard.SetText(text); } catch { }
            HUD.Toast("Texto copiado", "copy");
        }

        // ---------- Cuentagotas ----------

        /// <summary>Toma el color del punto (tal como se ve, con anotaciones) y lo agrega a «Mis colores».</summary>
        public void SampleColor(Point p)
        {
            Eyedropping = false;
            var img = Export();
            var L = Layout();
            int x = (int)Math.Floor(p.X + L.Origin.X), y = (int)Math.Floor(p.Y + L.Origin.Y);
            if (x < 0 || y < 0 || x >= img.PixelWidth || y >= img.PixelHeight) { NotifyOptions(); return; }
            var px = new byte[4];
            var conv = new FormatConvertedBitmap(new CroppedBitmap(img, new Int32Rect(x, y, 1, 1)), PixelFormats.Bgra32, null, 0);
            conv.CopyPixels(px, 4, 0);
            AddCustomColor(Color.FromRgb(px[2], px[1], px[0]), true);
            HUD.Toast($"#{px[2]:X2}{px[1]:X2}{px[0]:X2} agregado a «Mis colores»", "eyedropper");
        }

        /// <summary>Cuentagotas (herramienta): toma el color del punto sin guardarlo; luego se copia, se usa o se guarda.</summary>
        public void Eyedrop(Point p)
        {
            var img = Export();
            var L = Layout();
            int x = (int)Math.Floor(p.X + L.Origin.X), y = (int)Math.Floor(p.Y + L.Origin.Y);
            if (x < 0 || y < 0 || x >= img.PixelWidth || y >= img.PixelHeight) return;
            var px = new byte[4];
            new FormatConvertedBitmap(new CroppedBitmap(img, new Int32Rect(x, y, 1, 1)), PixelFormats.Bgra32, null, 0).CopyPixels(px, 4, 0);
            PickedColor = Color.FromRgb(px[2], px[1], px[0]);
            OptionsChanged?.Invoke();
        }

        /// <summary>Guarda el color tomado en «Mis colores».</summary>
        public void SavePickedColor()
        {
            if (!PickedColor.HasValue) return;
            AddCustomColor(PickedColor.Value, false);
            HUD.Toast("Guardado en «Mis colores»", "eyedropper");
            OptionsChanged?.Invoke();
        }

        /// <summary>Usa el color tomado para dibujar.</summary>
        public void UsePickedColor()
        {
            if (!PickedColor.HasValue) return;
            Color = PickedColor.Value;
            HUD.Toast("Color listo para dibujar", "eyedropper");
            NotifyOptions();
        }

        // ---------- Recortar una imagen ----------

        /// <summary>Empieza a recortar una imagen (agregada o unida): sus tiradores recortan.</summary>
        public void BeginImageCrop(Guid id)
        {
            var a = Annotations.FirstOrDefault(x => x.Id == id);
            if (a == null || a.Tool != Tool.Image || a.Image == null) return;
            if (a.Locked) a.Locked = false;          // pedirlo a propósito la desbloquea (para poder recortarla)
            CropHintId = null;
            SelectOnly(id);
            ImageCropId = id;
            Changed?.Invoke(); OptionsChanged?.Invoke();
        }

        /// <summary>Vuelve a mostrar la imagen entera (en el mismo lugar y del mismo tamaño en pantalla).</summary>
        public void ResetImageCrop(Guid id)
        {
            var a = Annotations.FirstOrDefault(x => x.Id == id);
            if (a == null || !a.ImageCrop.HasValue) return;
            PushUndo();
            var full = a.FullImageRect;
            a.ImageCrop = null;
            a.Start = full.TopLeft; a.End = full.BottomRight;
            Changed?.Invoke(); OptionsChanged?.Invoke();
        }

        // ---------- Tipo de letra ----------

        /// <summary>Tipo de letra de los textos elegidos (todo el texto) y de los nuevos.</summary>
        public void SetTextFont(string family)
        {
            TextFontName = family;
            var ids = new HashSet<Guid>(SelectionIds);
            var list = Annotations.Where(a => ids.Contains(a.Id) && a.Tool == Tool.Text).ToList();
            if (list.Count > 0)
            {
                PushUndo();
                foreach (var a in list) { a.FontName = family; foreach (var s in a.Spans) s.Font = null; }
            }
            NotifyOptions();
        }

        // ---------- Alinear y repartir ----------

        public enum AlignMode { Left, CenterX, Right, Top, CenterY, Bottom, SpreadX, SpreadY }

        static Rect VisualBox(Annotation a)
        {
            var b = a.Bounds();
            if (!a.IsRotated) return b;
            var pts = new[] { b.TopLeft, b.TopRight, b.BottomLeft, b.BottomRight }.Select(a.ToWorld).ToList();
            double x0 = pts.Min(q => q.X), x1 = pts.Max(q => q.X), y0 = pts.Min(q => q.Y), y1 = pts.Max(q => q.Y);
            return new Rect(x0, y0, x1 - x0, y1 - y0);
        }

        /// <summary>Los elegidos por unidades (un grupo cuenta como uno), con su caja.</summary>
        List<(List<Annotation> items, Rect box)> AlignUnits()
        {
            var ids = new HashSet<Guid>(SelectionIds);
            var units = new List<(List<Annotation> items, Rect box)>();
            var byGroup = new Dictionary<Guid, int>();
            foreach (var a in Annotations)
            {
                if (!ids.Contains(a.Id) || a.Locked) continue;
                var box = VisualBox(a);
                if (a.GroupId.HasValue && byGroup.TryGetValue(a.GroupId.Value, out int u))
                {
                    var cur = units[u]; cur.items.Add(a); cur.box.Union(box); units[u] = (cur.items, cur.box);
                }
                else
                {
                    if (a.GroupId.HasValue) byGroup[a.GroupId.Value] = units.Count;
                    units.Add((new List<Annotation> { a }, box));
                }
            }
            return units;
        }

        /// <summary>¿Cuántas cosas se pueden alinear? (Dos o más; para repartir, tres o más.)</summary>
        public int AlignCount => SelectionIds.Count < 2 ? 0 : AlignUnits().Count;

        public void Align(AlignMode mode)
        {
            var units = AlignUnits();
            if (units.Count < 2) return;
            if ((mode == AlignMode.SpreadX || mode == AlignMode.SpreadY) && units.Count < 3) return;
            var all = units[0].box;
            foreach (var u in units) all.Union(u.box);
            var shifts = new List<(List<Annotation> items, Vector d)>();
            switch (mode)
            {
                case AlignMode.Left: foreach (var u in units) shifts.Add((u.items, new Vector(all.Left - u.box.Left, 0))); break;
                case AlignMode.CenterX: foreach (var u in units) shifts.Add((u.items, new Vector(all.X + all.Width / 2 - (u.box.X + u.box.Width / 2), 0))); break;
                case AlignMode.Right: foreach (var u in units) shifts.Add((u.items, new Vector(all.Right - u.box.Right, 0))); break;
                case AlignMode.Top: foreach (var u in units) shifts.Add((u.items, new Vector(0, all.Top - u.box.Top))); break;
                case AlignMode.CenterY: foreach (var u in units) shifts.Add((u.items, new Vector(0, all.Y + all.Height / 2 - (u.box.Y + u.box.Height / 2)))); break;
                case AlignMode.Bottom: foreach (var u in units) shifts.Add((u.items, new Vector(0, all.Bottom - u.box.Bottom))); break;
                default:
                    {
                        // Mismo espacio entre una y otra (las de los extremos no se mueven).
                        bool horiz = mode == AlignMode.SpreadX;
                        var sorted = units.OrderBy(u => horiz ? u.box.X + u.box.Width / 2 : u.box.Y + u.box.Height / 2).ToList();
                        double total = sorted.Sum(u => horiz ? u.box.Width : u.box.Height);
                        double span = horiz ? sorted.Last().box.Right - sorted[0].box.Left : sorted.Last().box.Bottom - sorted[0].box.Top;
                        double gap = (span - total) / (sorted.Count - 1);
                        double pos = horiz ? sorted[0].box.Left : sorted[0].box.Top;
                        foreach (var u in sorted)
                        {
                            double cur = horiz ? u.box.Left : u.box.Top;
                            shifts.Add((u.items, horiz ? new Vector(pos - cur, 0) : new Vector(0, pos - cur)));
                            pos += (horiz ? u.box.Width : u.box.Height) + gap;
                        }
                        break;
                    }
            }
            if (!shifts.Any(s => Math.Abs(s.d.X) > 0.01 || Math.Abs(s.d.Y) > 0.01)) return;
            PushUndo();
            foreach (var s in shifts) foreach (var a in s.items) a.Move(s.d.X, s.d.Y);
            Changed?.Invoke();
        }

        /// <summary>Solo lo dibujado (sin la captura de fondo), del tamaño de la imagen y en sus coordenadas.</summary>
        public BitmapSource RenderOverlay()
        {
            int w = Image.PixelWidth, h = Image.PixelHeight;
            var root = new ContainerVisual();
            if (CounterArrows)
            {
                var links = new DrawingVisual();
                using (var dc = links.RenderOpen()) EditorRender.CounterLinks(dc, this);
                root.Children.Add(links);
            }
            foreach (var a in Annotations) if (!a.Hidden) root.Children.Add(EditorRender.AnnotationVisual(a, this, true));
            var rt = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rt.Render(root);
            rt.Freeze();
            return rt;
        }

        /// <summary>Copia el código de un color (p. ej. «#FF2D2D»).</summary>
        public void CopyHex(Color c)
        {
            string s = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
            try { System.Windows.Clipboard.SetText(s); } catch { }
            HUD.Toast($"Código {s} copiado", "copy");
        }

        // ---------- Unir capturas ----------

        /// <summary>Pone otras capturas al lado (o debajo) de esta, en una sola imagen.</summary>
        public void JoinImages(bool horizontal, Window owner)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = horizontal ? "Elige las capturas que irán al lado" : "Elige las capturas que irán debajo",
                Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp",
                Multiselect = true,
                InitialDirectory = Settings.Current.SaveFolder,
            };
            if (dlg.ShowDialog(owner) != true) return;
            var imgs = dlg.FileNames.Select(f => { try { return Imaging.Load(f); } catch { return null; } }).Where(i => i != null).ToList();
            if (imgs.Count > 0) Join(imgs, horizontal);
        }

        /// <summary>
        /// Las capturas quedan como imágenes sobre un lienzo blanco: cada una se mueve, se agranda o se achica
        /// (al lado: del mismo alto; debajo: del mismo ancho). Lo ya dibujado queda encima.
        /// </summary>
        public void Join(List<BitmapSource> imgs, bool horizontal)
        {
            double baseW = Image.PixelWidth, baseH = Image.PixelHeight, W = baseW, H = baseH;
            double x = horizontal ? baseW : 0, y = horizontal ? 0 : baseH;
            var placed = new List<Annotation>();
            foreach (var g in imgs)
            {
                double w = g.PixelWidth, h = g.PixelHeight;
                double f = horizontal ? baseH / Math.Max(1, h) : baseW / Math.Max(1, w);
                w = Math.Max(1, Math.Round(w * f)); h = Math.Max(1, Math.Round(h * f));
                var a = new Annotation { Tool = Tool.Image, Image = g, Start = new Point(x, y), End = new Point(x + w, y + h), Name = "Imagen unida", Color = Color };
                placed.Add(a);
                if (horizontal) { x += w; W = x; H = Math.Max(H, h); } else { y += h; H = y; W = Math.Max(W, w); }
            }
            if (placed.Count == 0 || W > 30000 || H > 30000) return;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen()) dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, W, H));
            var blank = Imaging.ToBgra(Imaging.Render(dv, (int)W, (int)H));
            PushUndo();
            var layers = new List<Annotation>(placed);
            // La captura de ahora también pasa a ser una imagen que se mueve (si no era ya un lienzo en blanco).
            if (!IsBlankCanvas(Image))
                layers.Insert(0, new Annotation { Tool = Tool.Image, Image = Image, Start = new Point(0, 0), End = new Point(baseW, baseH), Name = "Captura", Color = Color, Locked = true });
            Annotations.InsertRange(0, layers);
            Image = blank;
            ImageVersion++; HideCache.Clear(); edgeColor = null;
            CropDraft = FullRect;
            Tool = Tool.Select;
            SelectOnly(placed[placed.Count - 1].Id);
            AnnounceImage(placed[placed.Count - 1].Id);
            HUD.Toast(imgs.Count == 1 ? "Captura unida" : imgs.Count + " capturas unidas", horizontal ? "splitH" : "splitV",
                "Al elegir otra herramienta quedan fijas como fondo (se desbloquean en Capas)", 4);
            Changed?.Invoke();
            OptionsChanged?.Invoke();
        }

        /// <summary>¿Es un lienzo en blanco (de una unión anterior)?</summary>
        static bool IsBlankCanvas(BitmapSource img)
        {
            var small = new TransformedBitmap(new FormatConvertedBitmap(img, PixelFormats.Bgra32, null, 0), new ScaleTransform(12.0 / img.PixelWidth, 12.0 / img.PixelHeight));
            int w = small.PixelWidth, h = small.PixelHeight;
            var px = new byte[w * h * 4];
            small.CopyPixels(px, w * 4, 0);
            for (int i = 0; i < px.Length; i++) if (i % 4 != 3 && px[i] < 250) return false;
            return true;
        }

        // ---------- Captura con las imágenes pegadas (para Ocultar, la Lupa y Copiar texto) ----------

        string pixelKey;
        BitmapSource pixelImg;

        /// <summary>La captura tal como se ve con las imágenes agregadas o unidas encima (sin lo demás dibujado).</summary>
        public (BitmapSource img, string key) PixelSource()
        {
            var imgs = Annotations.Where(a => a.Tool == Tool.Image && !a.Hidden && a.Image != null).ToList();
            if (imgs.Count == 0) return (Image, "b" + ImageVersion);
            string key = "c" + ImageVersion + "|" + string.Join(";", imgs.Select(a => $"{a.Id.ToString().Substring(0, 8)}{a.ImageCrop}{(int)a.Rect.X},{(int)a.Rect.Y},{(int)a.Rect.Width},{(int)a.Rect.Height},{(int)a.Rotation}"));
            if (pixelKey == key && pixelImg != null) return (pixelImg, key);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawImage(Image, FullRect);
                foreach (var a in imgs)
                {
                    bool rot = a.IsRotated;
                    if (rot) { var p = a.Pivot; dc.PushTransform(new RotateTransform(a.Rotation, p.X, p.Y)); }
                    dc.DrawImage(a.VisibleImage, a.Rect);
                    if (rot) dc.Pop();
                }
            }
            pixelImg = Imaging.ToBgra(Imaging.Render(dv, Image.PixelWidth, Image.PixelHeight));
            pixelKey = key;
            return (pixelImg, key);
        }

        /// <summary>Vuelve a leer el elemento elegido (tras agrandarlo con el ratón) sin cambiar la selección.</summary>
        public void ResyncSelection()
        {
            keepingExtras = true;
            Select(SelectedId);
            keepingExtras = false;
            OptionsChanged?.Invoke();
        }

        IEnumerable<Annotation> SelectedAnnotations()
        {
            var ids = SelectionIds;
            return Annotations.Where(a => ids.Contains(a.Id));
        }

        // ---------- Grupos y bloqueo ----------

        public bool CanGroup => SelectionIds.Count >= 2;

        public void GroupSelection()
        {
            var ids = new HashSet<Guid>(SelectionIds);
            if (ids.Count < 2) return;
            PushUndo();
            var g = Guid.NewGuid();
            foreach (var a in Annotations) if (ids.Contains(a.Id)) a.GroupId = g;
            HUD.Toast("Agrupados", "group");
            Notify(); OptionsChanged?.Invoke();
        }

        public void UngroupSelection()
        {
            var ids = new HashSet<Guid>(SelectionIds);
            if (!Annotations.Any(a => ids.Contains(a.Id) && a.GroupId != null)) return;
            PushUndo();
            foreach (var a in Annotations) if (ids.Contains(a.Id)) a.GroupId = null;
            HUD.Toast("Desagrupados", "ungroup");
            Notify(); OptionsChanged?.Invoke();
        }

        public void ToggleLock(Guid id)
        {
            var a = Annotations.FirstOrDefault(x => x.Id == id);
            if (a == null) return;
            PushUndo();
            a.Locked = !a.Locked;
            if (a.Locked && IsSelected(id)) SetSelection(null, new Guid[0]);
            Notify(); OptionsChanged?.Invoke();
        }

        // ---------- Herramienta ----------

        Tool tool = Tool.Arrow;
        public Tool Tool
        {
            get => tool;
            set
            {
                if (value != Tool.Select && value != tool) SelectedId = null;
                if (value != tool) ImageCropId = null;
                // Al elegir una herramienta de dibujo, las imágenes quedan fijas como fondo (también al volver a Mover).
                if (value != tool && !(value is Tool.Select or Tool.Image or Tool.Eyedropper)) LockImagesAsBackground();
                tool = value == Tool.FilledRect ? Tool.Rect : value;
                if (FavoriteTemplate != null && FavoriteTemplate.Tool != tool && !(FavoriteTemplate.Tool == Tool.FilledRect && tool == Tool.Rect)) FavoriteTemplate = null;
                if (tool != Tool.Select && tool != Tool.Image && tool != Tool.Eyedropper) LastDrawTool = tool;
                OptionsChanged?.Invoke();
                Changed?.Invoke();
            }
        }
        public Tool LastDrawTool = Tool.Arrow;

        /// <summary>Herramienta cuyas opciones se muestran arriba (la del elemento elegido, si hay).</summary>
        public Tool OptionsTool => Selected?.Tool ?? Tool;

        // Opciones (también se aplican a los elementos elegidos)
        public Color Color = Theme.Hex(0xFF2D2D);
        public double WidthPt = 3;
        /// <summary>Sombra de los elementos (0 = sin sombra, 1 = la de siempre, 2 = el doble). No se guarda: cada editor empieza con la de siempre.</summary>
        public double ObjShadow = 1;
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
        /// <summary>Paso a paso: cada número se une con el siguiente con una flecha suave.</summary>
        public bool CounterArrows;
        /// <summary>Flechas del paso a paso: qué tan visibles (1 = sólidas) y su color (null = el de cada número).</summary>
        public double CounterLinkOpacity = 0.9;
        public Color? CounterLinkColor;
        /// <summary>Sello elegido (símbolo o emoji) y su tamaño.</summary>
        public string StampGlyph = "checkmark";
        public double StampSizePt = 44;
        /// <summary>Cuentagotas: el próximo clic en la captura toma su color.</summary>
        public bool Eyedropping;
        /// <summary>Cuentagotas (herramienta): el último color tomado.</summary>
        public Color? PickedColor;
        /// <summary>Imagen que se está recortando (sus tiradores recortan en lugar de agrandar).</summary>
        public Guid? ImageCropId;
        /// <summary>Tipo de letra de los textos nuevos (null = el del estilo).</summary>
        public string TextFontName;
        /// <summary>Imagen recién agregada: su paleta muestra «Recortar imagen» resaltado (late suave).</summary>
        public Guid? CropHintId;
        /// <summary>El lienzo abre la paleta de una imagen recién agregada.</summary>
        public event Action<Guid> ImageAdded;

        /// <summary>Las imágenes (la captura, las unidas o agregadas) quedan bloqueadas como fondo.</summary>
        public void LockImagesAsBackground()
        {
            foreach (var a in Annotations) if (a.Tool == Tool.Image && !a.Locked) a.Locked = true;
        }

        void AnnounceImage(Guid id)
        {
            ImageCropId = null;
            CropHintId = id;
            ImageAdded?.Invoke(id);
        }
        public double RectRadius = 4;
        public double PolygonSides = 5;
        public double StarPoints = 5;
        public double StarRatio = 0.5;
        public double TextBoxRound = 0.4;
        public Color? TextBoxColor;
        public double TextOutline = 0.085;
        public double MagnifierZoom = 2.5;
        public SpotShape MagnifierShape = SpotShape.Ellipse;
        public bool MagnifierDetached = true;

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
        public double WallpaperBlur;        // 0 … 1
        public double WallpaperZoom = 1;    // 1 … 3
        public double WallpaperOffsetX;     // -1 … 1
        public double WallpaperOffsetY;
        public bool HasBackground => BgKind != BGKind.None;

        public void ResetWallpaperFrame() { WallpaperBlur = 0; WallpaperZoom = 1; WallpaperOffsetX = 0; WallpaperOffsetY = 0; NotifyOptions(); }

        // Recorte
        public bool CropMode;
        public Rect CropDraft;
        public CropRatio CropRatio = CropRatio.Free;
        public Rect FullRect => new Rect(0, 0, Image.PixelWidth, Image.PixelHeight);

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
            lastUsedColor = Color;
            // Cada captura nueva empieza con el Rectángulo; después se cambia a la herramienta que se quiera.
            Tool = Tool.Rect;
        }

        public void Notify() => Changed?.Invoke();
        public void NotifyOptions() { OptionsChanged?.Invoke(); Changed?.Invoke(); SaveLast(); }

        // ---------- Deshacer ----------

        public void PushUndo()
        {
            undo.Push(new Snap { Ann = Annotations.Select(a => a.Clone()).ToList(), Img = Image, Scale = Scale });
            if (undo.Count > 80) { var arr = undo.ToArray(); undo.Clear(); for (int i = arr.Length - 2; i >= 0; i--) undo.Push(arr[i]); }
            redo.Clear();
            lastCoalesce = null;
        }

        string lastCoalesce;
        DateTime lastCoalesceAt;
        /// <summary>Un solo punto de deshacer para un deslizador que se arrastra (mismo nombre, menos de un instante entre cambios).</summary>
        public void PushUndoCoalesced(string key)
        {
            var now = DateTime.UtcNow;
            if (lastCoalesce == key && (now - lastCoalesceAt).TotalMilliseconds < 700) { lastCoalesceAt = now; return; }
            PushUndo();
            lastCoalesce = key; lastCoalesceAt = now;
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
            Extra.RemoveWhere(id => !Annotations.Any(a => a.Id == id));
            lastCoalesce = null;
            Changed?.Invoke();
            OptionsChanged?.Invoke();
        }

        // ---------- Anotaciones ----------

        public Annotation NewAnnotation(Tool t, Point p)
        {
            var a = new Annotation
            {
                Tool = t, Start = p, End = p, Color = RememberColor(t), Width = WidthPt * Scale,
                FontSize = FontSizePt * Scale, TextStyle = TextStyle, ArrowStyle = ArrowStyle, BlurMode = BlurMode,
                Intensity = t == Tool.Spotlight ? SpotIntensity : BlurIntensity,
                SpotShape = t == Tool.Magnifier ? MagnifierShape : SpotShape,
                Radius = (t == Tool.Rect || t == Tool.FilledRect ? RectRadius : SpotRadius) * Scale,
                CounterStyle = CounterStyle, Zoom = MagnifierZoom,
                Sides = (int)Math.Round(t == Tool.Star ? StarPoints : PolygonSides), StarRatio = StarRatio,
                Shadow = ObjShadow,
            };
            if (t == Tool.Text) { a.BoxRound = TextBoxRound; a.BoxColor = TextBoxColor; a.OutlineSize = TextOutline; a.FontName = TextFontName; }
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
            Extra.Remove(id);
            if (a.Tool == Tool.Counter) RenumberCounters();
            Changed?.Invoke();
            OptionsChanged?.Invoke();
        }

        /// <summary>Elimina todos los elegidos.</summary>
        public void DeleteSelected()
        {
            var ids = new HashSet<Guid>(SelectionIds);
            if (ids.Count == 0) return;
            PushUndo();
            bool counters = Annotations.Any(a => ids.Contains(a.Id) && a.Tool == Tool.Counter);
            Annotations.RemoveAll(a => ids.Contains(a.Id));
            SelectedId = null;
            if (counters) RenumberCounters();
            Changed?.Invoke();
            OptionsChanged?.Invoke();
        }

        public void Duplicate() => DuplicateSelected(12 * Scale);

        public void DuplicateSelected(double offset)
        {
            var ids = SelectionIds;
            if (ids.Count == 0) return;
            PushUndo();
            var newIds = new List<Guid>();
            var groups = new Dictionary<Guid, Guid>();      // los duplicados de un grupo forman un grupo nuevo
            foreach (var id in ids)
            {
                var a = Annotations.FirstOrDefault(x => x.Id == id);
                if (a == null) continue;
                var c = a.Clone();
                c.Id = Guid.NewGuid();
                c.Name = null;
                c.Locked = false;
                if (a.GroupId.HasValue)
                {
                    if (!groups.TryGetValue(a.GroupId.Value, out var ng)) { ng = Guid.NewGuid(); groups[a.GroupId.Value] = ng; }
                    c.GroupId = ng;
                }
                c.Move(offset, offset);
                if (c.Tool == Tool.Counter) c.Number = NextCounterNumber();
                Annotations.Add(c);
                newIds.Add(c.Id);
            }
            SetSelection(newIds.FirstOrDefault(), newIds);
            Changed?.Invoke();
            OptionsChanged?.Invoke();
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

        /// <summary>Lleva lo elegido delante de todo.</summary>
        public void BringToFront(Guid id)
        {
            var ids = IsSelected(id) ? new HashSet<Guid>(SelectionIds) : new HashSet<Guid> { id };
            PushUndo();
            Annotations = Annotations.Where(a => !ids.Contains(a.Id)).Concat(Annotations.Where(a => ids.Contains(a.Id))).ToList();
            RenumberCounters();
            Changed?.Invoke();
        }

        /// <summary>Lleva lo elegido detrás de todo.</summary>
        public void SendToBack(Guid id)
        {
            var ids = IsSelected(id) ? new HashSet<Guid>(SelectionIds) : new HashSet<Guid> { id };
            PushUndo();
            Annotations = Annotations.Where(a => ids.Contains(a.Id)).Concat(Annotations.Where(a => !ids.Contains(a.Id))).ToList();
            RenumberCounters();
            Changed?.Invoke();
        }

        /// <summary>Mueve los elegidos (flechas del teclado). Los bloqueados no se mueven.</summary>
        public void MoveSelected(double dx, double dy)
        {
            var ids = new HashSet<Guid>(SelectionIds);
            if (ids.Count == 0) return;
            PushUndo();
            foreach (var a in Annotations) if (ids.Contains(a.Id) && !a.Locked) { if (ids.Count == 1) a.MoveBody(dx, dy); else a.Move(dx, dy); }
            Changed?.Invoke();
        }

        public void ToggleHidden(Guid id)
        {
            var a = Annotations.FirstOrDefault(x => x.Id == id);
            if (a == null) return;
            PushUndo();
            a.Hidden = !a.Hidden;
            if (a.Hidden && IsSelected(id)) SelectedId = null;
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
            if (a.Tool == Tool.Text)
            {
                var t = (a.Text ?? "").Replace("\n", " ");
                return string.IsNullOrWhiteSpace(t) ? "Texto" : $"Texto «{(t.Length > 22 ? t.Substring(0, 22) + "…" : t)}»";
            }
            if (a.Tool == Tool.Counter) return $"Número {ToolInfo.Label(a.CounterStyle, a.Number)}";
            var same = Annotations.Where(x => x.Tool == a.Tool).ToList();
            int n = same.IndexOf(a) + 1;
            return same.Count > 1 ? $"{ToolInfo.Title(a.Tool)} {n}" : ToolInfo.Title(a.Tool);
        }

        // ---------- Opciones: se aplican a todos los elegidos ----------

        /// <summary>Cambia los elegidos (un solo punto de deshacer si se repite seguido, como al arrastrar un deslizador).</summary>
        public void ApplyToSelected(Action<Annotation> f, string undoKey = null)
        {
            var list = SelectedAnnotations().ToList();
            if (list.Count == 0) { NotifyOptions(); return; }
            if (undoKey != null) PushUndoCoalesced(undoKey); else PushUndo();
            foreach (var a in list) f(a);
            NotifyOptions();
        }

        public void SetColor(Color c) { Color = c; lastUsedColor = c; ApplyToSelected(a => { if (ToolInfo.UsesColor(a.Tool)) a.Color = c; }); }
        /// <summary>El último color que de verdad se usó (al elegirlo o al dibujar con él). Es el que trae la próxima captura;
        /// al hacer clic en un elemento ya dibujado (que muestra su color en la barra) no cambia.</summary>
        Color? lastUsedColor;
        /// <summary>Sombra de los elegidos y de los nuevos. Desde la ventanita de la barra no se rearma la barra (se cerraría al arrastrar).</summary>
        public void SetShadow(double k, bool refreshBar = false)
        {
            ObjShadow = Math.Max(0, Math.Min(2, k));
            var list = SelectedAnnotations().Where(a => ToolInfo.HasShadow(a.Tool)).ToList();
            if (list.Count > 0)
            {
                PushUndoCoalesced("shadow");
                foreach (var a in list) a.Shadow = ObjShadow;
            }
            if (refreshBar) NotifyOptions(); else Changed?.Invoke();
        }
        public void SetWidth(double w) { WidthPt = w; ApplyToSelected(a => { if (ToolInfo.UsesWidth(a.Tool)) a.Width = w * Scale; }, "width"); }
        public void SetFontSize(double f) { FontSizePt = f; ApplyToSelected(a => { if (a.Tool is Tool.Text or Tool.Formula) a.FontSize = f * Scale; }); }
        public void SetCounterArrows(bool on) { CounterArrows = on; NotifyOptions(); }
        public void SetCounterLinkOpacity(double v) { CounterLinkOpacity = Math.Max(0.05, Math.Min(1, v)); Changed?.Invoke(); SaveLast(); }
        public void SetCounterLinkColor(Color? c) { CounterLinkColor = c; NotifyOptions(); }
        public void SetStampGlyph(string g) { StampGlyph = g; ApplyToSelected(a => { if (a.Tool == Tool.Stamp) a.Text = g; }); }
        public void SetStampSize(double v) { StampSizePt = v; ApplyToSelected(a => { if (a.Tool == Tool.Stamp) a.FontSize = v * Scale; }, "stampSize"); }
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
        public void SetTextStyle(TextStyle st)
        {
            TextStyle = st;
            TextBoxRound = ToolInfo.DefaultBoxRound(st);
            ApplyToSelected(a =>
            {
                if (a.Tool != Tool.Text) return;
                a.TextStyle = st; a.BoxRound = TextBoxRound;
                // El globo nace con su colita apuntando abajo a la izquierda (el punto verde la mueve).
                if (st == TextStyle.Bubble && a.Control == null) a.Control = DefaultBubbleTip(a);
            });
        }
        public void SetTextBoxRound(double v) { TextBoxRound = v; ApplyToSelected(a => { if (a.Tool == Tool.Text) a.BoxRound = v; }, "boxRound"); }
        public void SetTextOutline(double v) { TextOutline = v; ApplyToSelected(a => { if (a.Tool == Tool.Text) a.OutlineSize = v; }, "outline"); }
        public void SetTextBoxColor(Color? c) { TextBoxColor = c; ApplyToSelected(a => { if (a.Tool == Tool.Text) a.BoxColor = c; }); }
        public void SetBlurMode(BlurMode m) { BlurMode = m; ApplyToSelected(a => { if (a.Tool == Tool.Pixelate) a.BlurMode = m; }); }
        public void SetBlurIntensity(double v) { BlurIntensity = v; ApplyToSelected(a => { if (a.Tool == Tool.Pixelate) a.Intensity = v; }, "blur"); }
        public void SetSpotShape(SpotShape v) { SpotShape = v; ApplyToSelected(a => { if (a.Tool == Tool.Spotlight) a.SpotShape = v; }); }
        public void SetSpotRadius(double v) { SpotRadius = v; ApplyToSelected(a => { if (a.Tool == Tool.Spotlight) a.Radius = v * Scale; }, "spotRadius"); }
        public void SetSpotIntensity(double v) { SpotIntensity = v; ApplyToSelected(a => { if (a.Tool == Tool.Spotlight) a.Intensity = v; }, "spotIntensity"); }
        public void SetRectRadius(double v) { RectRadius = v; ApplyToSelected(a => { if (a.Tool is Tool.Rect or Tool.FilledRect) a.Radius = v * Scale; }, "rectRadius"); }
        public void SetPolygonSides(double v)
        {
            PolygonSides = v;
            ApplyToSelected(a => { if (a.Tool == Tool.Polygon && a.Sides != (int)Math.Round(v)) { a.Sides = (int)Math.Round(v); a.MakeRegular(); } }, "sides");
        }
        public void SetStarPoints(double v)
        {
            StarPoints = v;
            ApplyToSelected(a => { if (a.Tool == Tool.Star && a.Sides != (int)Math.Round(v)) { a.Sides = (int)Math.Round(v); a.MakeRegular(); } }, "points");
        }
        public void SetStarRatio(double v) { StarRatio = v; ApplyToSelected(a => { if (a.Tool == Tool.Star) { a.StarRatio = v; a.MakeRegular(); } }, "starRatio"); }
        public void SetMagnifierZoom(double v) { MagnifierZoom = v; ApplyToSelected(a => { if (a.Tool == Tool.Magnifier) a.Zoom = v; }, "zoom"); }
        public void SetMagnifierShape(SpotShape v) { MagnifierShape = v; ApplyToSelected(a => { if (a.Tool == Tool.Magnifier) a.SpotShape = v; }); }
        public void SetMagnifierDetached(bool on)
        {
            MagnifierDetached = on;
            ApplyToSelected(a =>
            {
                if (a.Tool != Tool.Magnifier) return;
                if (on) { if (a.Control == null) { var r = a.Rect; a.Control = new Point(r.X - r.Width * 0.8, r.Bottom + r.Height * 0.5); } }
                else a.Control = null;
            });
        }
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

        public void SetRotation(double deg)
        {
            deg %= 360; if (deg > 180) deg -= 360; if (deg <= -180) deg += 360;
            ApplyToSelected(a => { if (a.CanRotate) a.Rotation = deg; }, "rotation");
        }

        /// <summary>Relleno: rectángulo ↔ rectángulo relleno; elipse, polígono y estrella con o sin relleno.</summary>
        public void ToggleFill(Guid id)
        {
            var a = Annotations.FirstOrDefault(x => x.Id == id);
            if (a == null || !ToolInfo.CanFill(a.Tool)) return;
            PushUndo();
            if (a.Tool == Tool.Rect) a.Tool = Tool.FilledRect;
            else if (a.Tool == Tool.FilledRect) a.Tool = Tool.Rect;
            else a.Filled = !a.Filled;
            NotifyOptions();
        }

        public bool IsFilled(Guid id)
        {
            var a = Annotations.FirstOrDefault(x => x.Id == id);
            return a != null && (a.Tool == Tool.FilledRect || a.Filled);
        }

        // ---------- Tamaño de las figuras ----------

        /// <summary>Lado más largo (en puntos) de la figura elegida.</summary>
        public double ShapeSize
        {
            get { var p = Selected; if (p == null || !p.CanScale) return 100; var b = p.FrameBox; return Math.Max(b.Width, b.Height) / Scale; }
        }

        public (double min, double max) ShapeSizeRange => (8, Math.Max(40, Math.Max(Image.PixelWidth, Image.PixelHeight) / Scale * 1.2));

        public void SetShapeSize(double pt)
        {
            var p = Selected;
            if (p == null || !p.CanScale) return;
            var pb = p.FrameBox;
            double cur = Math.Max(pb.Width, pb.Height);
            if (cur < 0.5) return;
            double f = pt * Scale / cur;
            if (Math.Abs(f - 1) < 0.0005) return;
            PushUndoCoalesced("size");
            foreach (var a in SelectedAnnotations())
            {
                if (!a.CanScale || a.Locked) continue;
                var b = a.FrameBox;
                a.ScaleBy(f, new Point(b.X + b.Width / 2, b.Y + b.Height / 2));
            }
            if (p.Tool == Tool.Magnifier) MagnifierZoom = p.Zoom;     // el «Aumento» muestra el nuevo valor
            Changed?.Invoke();
        }

        // ---------- Copiar y pegar estilo ----------

        public Annotation CopiedStyle;

        public void CopyStyle()
        {
            var a = Selected;
            if (a == null) return;
            CopiedStyle = a.Clone();
            HUD.Toast("Estilo copiado", "paintbrush");
            OptionsChanged?.Invoke();
        }

        public void PasteStyle()
        {
            if (CopiedStyle == null || SelectionIds.Count == 0) return;
            PushUndo();
            ApplyStyle(CopiedStyle, SelectionIds, false);
            ResyncSelection();
            HUD.Toast("Estilo pegado", "paintbrush");
            NotifyOptions();
        }

        /// <summary>Copia el estilo de s: color y grosor siempre; lo propio de cada herramienta si coincide.
        /// Con whole (favoritos guardados desde un elemento), también el ángulo y la forma.</summary>
        public void ApplyStyle(Annotation s, IList<Guid> ids, bool whole)
        {
            foreach (var a in Annotations.Where(x => ids.Contains(x.Id)))
            {
                if (whole)
                {
                    if (a.CanRotate && s.CanRotate) a.Rotation = s.Rotation;
                    if (a.IsPolygonal && s.IsPolygonal && a.Tool == s.Tool) a.Points = FitShape(s, a.PolygonBounds);
                    if (a.Tool == Tool.Magnifier && s.Tool == Tool.Magnifier) a.Width = s.Width;
                }
                if (ToolInfo.UsesColor(a.Tool) && ToolInfo.UsesColor(s.Tool)) a.Color = s.Color;
                if (ToolInfo.UsesWidth(a.Tool) && ToolInfo.UsesWidth(s.Tool)) a.Width = s.Width;
                if (ToolInfo.HasShadow(a.Tool) && ToolInfo.HasShadow(s.Tool)) a.Shadow = s.Shadow;
                if (ToolInfo.CanFill(a.Tool) && ToolInfo.CanFill(s.Tool))
                {
                    bool sf = s.Tool == Tool.FilledRect || s.Filled;
                    if (a.Tool is Tool.Rect or Tool.FilledRect) a.Tool = sf ? Tool.FilledRect : Tool.Rect; else a.Filled = sf;
                }
                bool sameKind = a.Tool == s.Tool || ((a.Tool is Tool.Rect or Tool.FilledRect) && (s.Tool is Tool.Rect or Tool.FilledRect));
                if (!sameKind) continue;
                switch (a.Tool)
                {
                    case Tool.Arrow: a.ArrowStyle = s.ArrowStyle; if (s.ArrowStyle == ArrowStyle.Curved && a.Control == null) a.Control = Annotation.DefaultControl(a.Start, a.End); break;
                    case Tool.Text: a.TextStyle = s.TextStyle; a.FontSize = s.FontSize; a.BoxRound = s.BoxRound; a.BoxColor = s.BoxColor; a.OutlineSize = s.OutlineSize; break;
                    case Tool.Rect: case Tool.FilledRect: a.Radius = s.Radius; break;
                    case Tool.Spotlight: a.SpotShape = s.SpotShape; a.Radius = s.Radius; a.Intensity = s.Intensity; break;
                    case Tool.Pixelate: a.BlurMode = s.BlurMode; a.Intensity = s.Intensity; break;
                    case Tool.Magnifier: a.SpotShape = s.SpotShape; a.Zoom = s.Zoom; break;
                    case Tool.Counter: a.CounterStyle = s.CounterStyle; break;
                    case Tool.Polygon:
                    case Tool.Star:
                        if (!whole && (a.Sides != s.Sides || Math.Abs(a.StarRatio - s.StarRatio) > 0.001)) { a.Sides = s.Sides; a.StarRatio = s.StarRatio; a.MakeRegular(); }
                        else { a.Sides = s.Sides; a.StarRatio = s.StarRatio; }
                        break;
                }
            }
        }

        /// <summary>Los vértices de un polígono o estrella guardado, llevados a otra caja (mantiene su forma).</summary>
        public static List<Point> FitShape(Annotation s, Rect r)
        {
            var v = s.PolygonVertices;
            var b = s.PolygonBounds;
            if (b.Width < 0.5 || b.Height < 0.5) return new List<Point>(v);
            return v.Select(p => new Point(r.X + (p.X - b.X) / b.Width * r.Width, r.Y + (p.Y - b.Y) / b.Height * r.Height)).ToList();
        }

        // ---------- Favoritos ----------

        /// <summary>Favorito elegido sin nada seleccionado: lo próximo que se dibuje con esa herramienta sale igual.</summary>
        public Annotation FavoriteTemplate;

        public List<FavoriteData> Favorites => Settings.Current.Favorites;

        /// <summary>Guarda el elemento elegido tal cual (o el estilo de la herramienta activa) en Favoritos.</summary>
        public void SaveFavorite()
        {
            var sel = Selected;
            var t = sel?.Tool ?? Tool;
            if (t == Tool.Select || t == Tool.Image) return;
            var parts = new List<string> { ToolInfo.Title(t) };
            if (t == Tool.Arrow) parts[0] = "Flecha " + ToolInfo.Title(ArrowStyle).ToLowerInvariant();
            if (t == Tool.Text) parts[0] = "Texto " + ToolInfo.Title(TextStyle).ToLowerInvariant();
            if (ToolInfo.UsesColor(t)) parts.Add(Theme.ColorName(Color));
            if (ToolInfo.UsesWidth(t)) parts.Add($"{Math.Round(WidthPt)} pt");
            if (t == Tool.Text) parts.Add($"{Math.Round(FontSizePt)} pt");
            if (sel != null && Math.Abs(sel.Rotation) > 0.5) parts.Add($"{Math.Round(sel.Rotation)}°");
            var f = new FavoriteData { Name = string.Join(" · ", parts), Tool = t.ToString(), Settings = StyleSettings() };
            if (sel != null)
            {
                var c = sel.Clone();
                c.Text = ""; c.Spans = new List<TextSpan>(); c.Name = null; c.GroupId = null; c.Locked = false; c.Hidden = false; c.Image = null;
                f.Template = AnnotationData.From(c);
                f.Scale = Scale;
                if (sel.Tool == Tool.Text) f.Sample = sel.Text;
                f.Source = sel.Id;
            }
            Favorites.Add(f);
            Settings.Save();
            HUD.Toast("Agregado a Favoritos", "heartFill");
            OptionsChanged?.Invoke();
        }

        /// <summary>Doble clic en un punto verde: si está curvado vuelve a la recta; si ya estaba recto, se quita.</summary>
        public void StraightenLinePoint(Guid id, int i)
        {
            var a = Annotations.FirstOrDefault(x => x.Id == id);
            if (a == null || a.Tool != Tool.Line || i < 0 || i >= a.Points.Count) return;
            var q = a.Points[i]; var spot = LineCurve.StraightSpot(a, q);
            PushUndo();
            if ((q - spot).Length < 1.5 * Scale) { a.Points.RemoveAt(i); Notify(); return; }
            var target = a.Points.ToList();
            target[i] = spot;
            AnimateLine(a, a.Points.ToList(), target, null);
        }

        /// <summary>«Enderezar línea»: todos sus puntos vuelven a la recta y se quitan.</summary>
        public void StraightenLine(Guid id)
        {
            var a = Annotations.FirstOrDefault(x => x.Id == id);
            if (a == null || a.Tool != Tool.Line || a.Points.Count == 0) return;
            PushUndo();
            AnimateLine(a, a.Points.ToList(), a.Points.Select(q => LineCurve.StraightSpot(a, q)).ToList(), () => { a.Points.Clear(); Notify(); });
        }

        /// <summary>Los puntos verdes se deslizan a su sitio en un instante (no saltan).</summary>
        void AnimateLine(Annotation a, List<Point> from, List<Point> to, Action done)
        {
            int step = 0; const int steps = 10;
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            timer.Tick += (s, e) =>
            {
                step++;
                if (a.Points.Count != from.Count) { timer.Stop(); return; }
                double t = (double)step / steps, k = 1 - Math.Pow(1 - t, 3);
                a.Points = from.Zip(to, (p, q) => new Point(p.X + (q.X - p.X) * k, p.Y + (q.Y - p.Y) * k)).ToList();
                Notify();
                if (step >= steps) { timer.Stop(); done?.Invoke(); }
            };
            timer.Start();
        }

        /// <summary>¿Este elemento ya está en Favoritos?</summary>
        public bool IsFavorite(Guid? id) => id.HasValue && Favorites.Any(f => f.Source == id);

        /// <summary>«Agregar a Favoritos» del clic derecho: lo agrega, o lo quita si ya estaba (nunca se repite).</summary>
        public void ToggleFavorite(Guid? id)
        {
            if (IsFavorite(id))
            {
                Favorites.RemoveAll(f => f.Source == id);
                Settings.Save();
                HUD.Toast("Quitado de Favoritos", "heart");
                OptionsChanged?.Invoke();
            }
            else SaveFavorite();
        }

        /// <summary>Las herramientas de la barra en el orden que eligió el usuario.</summary>
        public List<Tool> ToolOrder
        {
            get
            {
                var list = new List<Tool>();
                foreach (var s in Settings.Current.ToolOrder ?? new List<string>())
                    if (Enum.TryParse(s, out Tool t) && (ToolInfo.Toolbar.Contains(t) || t == Tool.Image) && !list.Contains(t)) list.Add(t);
                // Una herramienta nueva aparece junto a la que la precede en el orden de fábrica.
                var full = ToolInfo.Toolbar.Concat(new[] { Tool.Image }).ToList();
                for (int k = 0; k < full.Count; k++)
                {
                    if (list.Contains(full[k])) continue;
                    int j = k > 0 ? list.IndexOf(full[k - 1]) : -1;
                    if (j >= 0) list.Insert(j + 1, full[k]); else list.Add(full[k]);
                }
                return list;
            }
        }

        public void MoveTool(int from, int to)
        {
            var list = ToolOrder;
            if (from == to || from < 0 || to < 0 || from >= list.Count || to >= list.Count) return;
            var t = list[from]; list.RemoveAt(from); list.Insert(to, t);
            Settings.Current.ToolOrder = list.Select(x => x.ToString()).ToList();
            Settings.Save();
            OptionsChanged?.Invoke();
        }

        public void ResetToolOrder()
        {
            Settings.Current.ToolOrder = null;
            Settings.Save();
            OptionsChanged?.Invoke();
        }

        /// <summary>Punto del medio de lo que se ve del lienzo (lo pone el lienzo).</summary>
        public Func<Point> VisibleCenter;

        /// <summary>Un clic en un favorito: aparece en el lienzo tal cual se guardó (color, forma, ángulo y tamaño).</summary>
        public bool InsertFavorite(FavoriteData f)
        {
            var a = f.Template?.ToAnnotation();
            if (a == null || a.Tool == Tool.Select) return false;
            ApplySettings(f.Settings);
            double k = f.Scale > 0 ? Scale / f.Scale : 1;
            if (Math.Abs(k - 1) > 0.01)
            {
                a.ScaleBy(k, a.Pivot);
                a.Width *= k; a.FontSize *= k;
            }
            if (a.Tool == Tool.Text) a.Text = string.IsNullOrEmpty(f.Sample) ? "Texto" : f.Sample;
            if (a.Tool == Tool.Counter) a.Number = NextCounterNumber();
            var ir = FullRect;
            var c = VisibleCenter?.Invoke() ?? new Point(ir.X + ir.Width / 2, ir.Y + ir.Height / 2);
            c = new Point(Math.Min(Math.Max(c.X, ir.Left), ir.Right), Math.Min(Math.Max(c.Y, ir.Top), ir.Bottom));
            var p = a.Pivot;
            a.Move(c.X - p.X, c.Y - p.Y);
            a.Id = Guid.NewGuid();
            Add(a);
            Tool = Tool.Select;
            SelectOnly(a.Id);
            HUD.Toast(f.Name, "heartFill");
            NotifyOptions();
            return true;
        }

        /// <summary>Usa un favorito: con elementos elegidos, se los pone; si no, la herramienta queda lista con ese estilo.</summary>
        public void ApplyFavorite(FavoriteData f)
        {
            var ids = SelectionIds;
            if (ids.Count > 0) PushUndo();
            ApplySettings(f.Settings);
            var tpl = f.Template?.ToAnnotation();
            Enum.TryParse(f.Tool, out Tool ft);
            if (ids.Count == 0)
            {
                Tool = ft == Tool.FilledRect ? Tool.Rect : ft;
                FavoriteTemplate = tpl;
            }
            else
            {
                ApplyStyle(tpl ?? NewAnnotation(ft, new Point()), ids, tpl != null);
                ResyncSelection();
            }
            HUD.Toast(f.Name, "heartFill");
            NotifyOptions();
        }

        public void DeleteFavorite(FavoriteData f) { Favorites.Remove(f); Settings.Save(); OptionsChanged?.Invoke(); }

        public void RenameFavorite(FavoriteData f, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            f.Name = name.Trim();
            Settings.Save();
            OptionsChanged?.Invoke();
        }

        /// <summary>Lo recién dibujado toma todo lo del favorito elegido (ángulo, forma, relleno…).</summary>
        public void ApplyTemplate(Annotation d)
        {
            var s = FavoriteTemplate;
            if (s == null) return;
            bool sameKind = d.Tool == s.Tool || ((d.Tool is Tool.Rect or Tool.FilledRect) && (s.Tool is Tool.Rect or Tool.FilledRect));
            if (!sameKind) return;
            if (d.Tool is Tool.Rect or Tool.FilledRect) d.Tool = s.Tool;
            if (d.CanRotate) d.Rotation = s.Rotation;
            d.Filled = s.Filled; d.Sides = s.Sides; d.StarRatio = s.StarRatio;
            d.BoxRound = s.BoxRound; d.BoxColor = s.BoxColor; d.OutlineSize = s.OutlineSize; d.Zoom = s.Zoom; d.Shadow = s.Shadow;
            if (d.IsPolygonal) d.Points = FitShape(s, d.Rect);
            if (d.Tool == Tool.Magnifier && s.Control != null && d.Control == null) { var r = d.Rect; d.Control = new Point(r.X - r.Width * 0.8, r.Bottom + r.Height * 0.5); }
        }

        Dictionary<string, JsonElement> StyleSettings()
        {
            var o = new Dictionary<string, object>
            {
                ["color"] = Theme.ToHex(Color), ["width"] = WidthPt, ["font"] = FontSizePt, ["arrow"] = ArrowStyle.ToString(),
                ["textStyle"] = TextStyle.ToString(), ["blur"] = BlurMode.ToString(), ["blurIntensity"] = BlurIntensity,
                ["spotShape"] = SpotShape.ToString(), ["spotRadius"] = SpotRadius, ["spotIntensity"] = SpotIntensity,
                ["counterStyle"] = CounterStyle.ToString(), ["rectRadius"] = RectRadius, ["polySides"] = PolygonSides,
                ["starPoints"] = StarPoints, ["starRatio"] = StarRatio, ["boxRound"] = TextBoxRound,
                ["boxColor"] = TextBoxColor.HasValue ? Theme.ToHex(TextBoxColor.Value) : "", ["outline"] = TextOutline,
                ["magZoom"] = MagnifierZoom, ["magShape"] = MagnifierShape.ToString(), ["magDetached"] = MagnifierDetached,
                ["counterArrows"] = CounterArrows, ["stamp"] = StampGlyph, ["stampSize"] = StampSizePt,
                ["font"] = TextFontName ?? "",
                ["linkOpacity"] = CounterLinkOpacity, ["linkColor"] = CounterLinkColor.HasValue ? Theme.ToHex(CounterLinkColor.Value) : "",
            };
            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(o));
        }

        /// <summary>Lee los ajustes de las herramientas (de «últimos ajustes» o de un favorito).</summary>
        void ApplySettings(Dictionary<string, JsonElement> d)
        {
            if (d == null) return;
            string S(string k) => d.TryGetValue(k, out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
            double? N(string k) => d.TryGetValue(k, out var e) && e.ValueKind == JsonValueKind.Number ? e.GetDouble() : (double?)null;
            bool? B(string k) => d.TryGetValue(k, out var e) && (e.ValueKind == JsonValueKind.True || e.ValueKind == JsonValueKind.False) ? e.GetBoolean() : (bool?)null;
            if (!string.IsNullOrEmpty(S("color"))) Color = Theme.FromHexString(S("color"));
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
            RectRadius = N("rectRadius") ?? RectRadius;
            PolygonSides = N("polySides") ?? PolygonSides;
            StarPoints = N("starPoints") ?? StarPoints;
            StarRatio = N("starRatio") ?? StarRatio;
            TextBoxRound = N("boxRound") ?? TextBoxRound;
            if (S("boxColor") != null) TextBoxColor = S("boxColor") == "" ? (Color?)null : Theme.FromHexString(S("boxColor"));
            TextOutline = N("outline") ?? TextOutline;
            MagnifierZoom = N("magZoom") ?? MagnifierZoom;
            if (Enum.TryParse(S("magShape"), out SpotShape ms)) MagnifierShape = ms;
            MagnifierDetached = B("magDetached") ?? MagnifierDetached;
            CounterArrows = B("counterArrows") ?? CounterArrows;
            if (S("stamp") != null && Stamps.All.Contains(S("stamp"))) StampGlyph = S("stamp");
            StampSizePt = N("stampSize") ?? StampSizePt;
            CounterLinkOpacity = N("linkOpacity") ?? CounterLinkOpacity;
            if (S("font") != null) TextFontName = S("font") == "" ? null : S("font");
            if (S("linkColor") != null) CounterLinkColor = S("linkColor") == "" ? (Color?)null : Theme.FromHexString(S("linkColor"));
        }

        // ---------- Imagen que se puede volver a editar ----------

        public Dictionary<string, JsonElement> ProjectSettings()
        {
            SaveLast();
            return new Dictionary<string, JsonElement>(Settings.Current.EditorLast);
        }

        public void Restore(ProjectData p)
        {
            if (p.Settings != null) { ApplySettings(p.Settings); LoadBackground(p.Settings); }
            Annotations = (p.Annotations ?? new List<AnnotationData>()).Select(d => d.ToAnnotation()).Where(a => a != null).ToList();
            SelectedId = null;
            NotifyOptions();
        }

        // ---------- Mis colores ----------

        public List<string> CustomColors => Settings.Current.CustomColors;

        /// <summary>Agrega un color propio al final (máximo 20) y, si se pide, lo usa.</summary>
        public void AddCustomColor(Color c, bool apply)
        {
            var hex = Theme.ToHex(c);
            if (!CustomColors.Contains(hex))
            {
                CustomColors.Add(hex);
                while (CustomColors.Count > 20) CustomColors.RemoveAt(0);
                Settings.Save();
            }
            if (apply) SetColor(c); else OptionsChanged?.Invoke();
        }

        public void MoveCustomColor(string hex, int index)
        {
            int i = CustomColors.IndexOf(hex);
            if (i < 0) return;
            CustomColors.RemoveAt(i);
            CustomColors.Insert(Math.Max(0, Math.Min(CustomColors.Count, index)), hex);
            Settings.Save();
            OptionsChanged?.Invoke();
        }

        public void RemoveCustomColor(string hex) { CustomColors.Remove(hex); Settings.Save(); OptionsChanged?.Invoke(); }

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
                case Tool.Magnifier: SetMagnifierZoom(Math.Max(1.25, Math.Min(8, MagnifierZoom + d * 0.5))); break;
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
                    if (a.Tool is Tool.Rect or Tool.FilledRect or Tool.Ellipse or Tool.Pixelate or Tool.Spotlight or Tool.Image or Tool.Magnifier or Tool.Polygon or Tool.Star)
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
            FavoriteTemplate = null;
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
            // Jalado más allá de la captura: se agrega espacio en blanco (y se recorta lo demás).
            var full = FullRect; full.Inflate(0.5, 0.5);
            if (r.Width > 4 && r.Height > 4 && !full.Contains(r))
            {
                CropMode = false;
                ExtendCanvas(r);
                return;
            }
            r = Rect.Intersect(r, FullRect);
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

        /// <summary>Agranda la imagen con espacio en blanco alrededor (al jalar el recorte hacia afuera).</summary>
        public void ExtendCanvas(Rect r)
        {
            int W = (int)Math.Round(r.Width), H = (int)Math.Round(r.Height);
            if (W <= 4 || H <= 4 || W > 20000 || H > 20000) { Changed?.Invoke(); OptionsChanged?.Invoke(); return; }
            double x = -Math.Round(r.X), y = -Math.Round(r.Y);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, W, H));
                dc.DrawImage(Image, new Rect(x, y, Image.PixelWidth, Image.PixelHeight));
            }
            var outImg = Imaging.ToBgra(Imaging.Render(dv, W, H));
            PushUndo();
            foreach (var a in Annotations) a.Move(x, y);
            Image = outImg;
            ImageVersion++; HideCache.Clear(); edgeColor = null;
            CropDraft = FullRect;
            Changed?.Invoke();
            OptionsChanged?.Invoke();
        }

        /// <summary>Vuelve a la captura tal como se tomó (sin recortes, giros ni cambios de tamaño).</summary>
        public void RevertToOriginal()
        {
            if (ReferenceEquals(Image, Original)) return;
            PushUndo();
            Image = Original;
            ImageVersion++; HideCache.Clear(); edgeColor = null;
            CropDraft = FullRect;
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
            AnnounceImage(a.Id);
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
                foreach (var a in Annotations.Where(a => !a.Hidden && a.Tool != Tool.Spotlight && a.Tool != Tool.Pixelate && a.Tool != Tool.Magnifier))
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
            // Las fórmulas se preparan antes de dibujar (la primera vez tarda un poco).
            foreach (var f in Annotations.Where(x => x.Tool == Tool.Formula && !string.IsNullOrWhiteSpace(x.Text)).ToList()) CapturaDeL.Formula.GetNow(f.Text);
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
                if (Enum.TryParse(S("tool"), out Tool t) && t != Tool.Select && t != Tool.Image) { tool = t == Tool.FilledRect ? Tool.Rect : t; LastDrawTool = tool; }
                ApplySettings(d);
                LoadBackground(d);
            }
            catch { }
        }

        void LoadBackground(Dictionary<string, JsonElement> d)
        {
            try
            {
                string S(string k) => d.TryGetValue(k, out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
                double? N(string k) => d.TryGetValue(k, out var e) && e.ValueKind == JsonValueKind.Number ? e.GetDouble() : (double?)null;
                bool? B(string k) => d.TryGetValue(k, out var e) && (e.ValueKind == JsonValueKind.True || e.ValueKind == JsonValueKind.False) ? e.GetBoolean() : (bool?)null;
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
                WallpaperBlur = N("wallBlur") ?? WallpaperBlur;
                WallpaperZoom = N("wallZoom") ?? WallpaperZoom;
                WallpaperOffsetX = N("wallX") ?? WallpaperOffsetX;
                WallpaperOffsetY = N("wallY") ?? WallpaperOffsetY;
                if (BgKind == BGKind.Wallpaper && (BgWallpaper == null || !System.IO.File.Exists(BgWallpaper))) BgKind = BGKind.None;
            }
            catch { }
        }

        Color RememberColor(Tool t)
        {
            if (ToolInfo.UsesColor(t)) lastUsedColor = Color;
            return Color;
        }

        public void SaveLast()
        {
            var o = new Dictionary<string, object>
            {
                ["tool"] = LastDrawTool.ToString(), ["bgKind"] = BgKind.ToString(),
                ["bgGradient"] = BgGradient, ["bgWallpaper"] = BgWallpaper ?? "", ["bgBlur"] = BgBlur, ["bgColor"] = Theme.ToHex(BgColor),
                ["padding"] = Padding, ["inset"] = Inset, ["autoBalance"] = AutoBalance, ["shadow"] = Shadow, ["corners"] = Corners,
                ["alignment"] = Alignment, ["bgRatio"] = BgRatio.ToString(),
                ["wallBlur"] = WallpaperBlur, ["wallZoom"] = WallpaperZoom, ["wallX"] = WallpaperOffsetX, ["wallY"] = WallpaperOffsetY,
            };
            var json = JsonSerializer.Serialize(o);
            var d = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
            foreach (var kv in StyleSettings()) d[kv.Key] = kv.Value;
            if (lastUsedColor.HasValue) d["color"] = JsonSerializer.SerializeToElement(Theme.ToHex(lastUsedColor.Value));
            Settings.Current.EditorLast = d;
            Settings.Save();
        }
    }
}
