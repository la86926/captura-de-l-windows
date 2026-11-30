using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace CapturaDeL
{
    /// <summary>Degradados "malla" del fondo: base lineal y manchas suaves.</summary>
    public static class Backgrounds
    {
        public record Preset(uint A, uint B, (uint c, double x, double y, double r)[] Blobs);

        public static readonly Preset[] Gradients =
        {
            new Preset(0xE9D5FF, 0xA5B4FC, new[] { (0xF9A8D4u, 0.2, 0.25, 0.65), (0x93C5FDu, 0.85, 0.8, 0.6) }),
            new Preset(0x1E1B4B, 0x4C1D95, new[] { (0x22D3EEu, 0.15, 0.85, 0.6), (0xF472B6u, 0.85, 0.2, 0.55) }),
            new Preset(0xFFE4D6, 0xFBCFE8, new[] { (0xFFB38Au, 0.2, 0.25, 0.6), (0xF9A8D4u, 0.85, 0.75, 0.6) }),
            new Preset(0x0EA5E9, 0x6366F1, new[] { (0x67E8F9u, 0.1, 0.1, 0.6), (0xA78BFAu, 0.9, 0.9, 0.6) }),
            new Preset(0xCCFBF1, 0xBAE6FD, new[] { (0xA7F3D0u, 0.2, 0.8, 0.6), (0xC4B5FDu, 0.85, 0.2, 0.55) }),
            new Preset(0xF472B6, 0x8B5CF6, new[] { (0xFFB38Au, 0.15, 0.15, 0.55), (0x60A5FAu, 0.9, 0.9, 0.55) }),
            new Preset(0x0F172A, 0x312E81, new[] { (0x6366F1u, 0.75, 0.3, 0.55), (0xEC4899u, 0.2, 0.9, 0.45) }),
            new Preset(0xFDF2F8, 0xEFF6FF, new[] { (0xFBCFE8u, 0.2, 0.3, 0.6), (0xBFDBFEu, 0.8, 0.75, 0.6) }),
            new Preset(0x581C87, 0xDB2777, new[] { (0xA855F7u, 0.2, 0.2, 0.6), (0xF0ABFCu, 0.85, 0.85, 0.5) }),
            new Preset(0x99F6E4, 0x60A5FA, new[] { (0x5EEAD4u, 0.15, 0.85, 0.55), (0x818CF8u, 0.85, 0.15, 0.55) }),
            new Preset(0xFECDD3, 0xFDE68A, new[] { (0xFDA4AFu, 0.2, 0.8, 0.55), (0xFCD34Du, 0.85, 0.2, 0.45) }),
            new Preset(0x6A6FE6, 0xD983E0, new[] { (0x66E8F8u, 0.15, 0.85, 0.55), (0xF0ABFCu, 0.85, 0.15, 0.55) }),
            new Preset(0xBE123C, 0x7C3AED, new[] { (0xFB7185u, 0.2, 0.2, 0.55), (0xC084FCu, 0.85, 0.85, 0.55) }),
            new Preset(0xE5E7EB, 0xCBD5E1, new[] { (0xF8FAFCu, 0.2, 0.2, 0.6), (0xDDD6FEu, 0.85, 0.85, 0.55) }),
            new Preset(0x082F49, 0x1E3A8A, new[] { (0x0EA5E9u, 0.2, 0.8, 0.55), (0x22D3EEu, 0.85, 0.2, 0.45) }),
            new Preset(0xFEF9C3, 0xFBCFE8, new[] { (0xFDE68Au, 0.2, 0.2, 0.55), (0xF9A8D4u, 0.85, 0.85, 0.55) }),
            new Preset(0xC4B5FD, 0x93C5FD, new[] { (0xF5D0FEu, 0.2, 0.8, 0.55), (0xA5F3FCu, 0.85, 0.2, 0.55) }),
            new Preset(0x9D174D, 0x4338CA, new[] { (0xF43F5Eu, 0.15, 0.2, 0.55), (0x6366F1u, 0.85, 0.85, 0.55) }),
            new Preset(0xFDE7D9, 0xE9D5FF, new[] { (0xFFD1B8u, 0.2, 0.25, 0.55), (0xD8B4FEu, 0.85, 0.8, 0.55) }),
            new Preset(0x1E1B4B, 0x701A75, new[] { (0xA21CAFu, 0.8, 0.25, 0.55), (0x3B82F6u, 0.2, 0.85, 0.5) }),
        };

        public static void DrawGradient(DrawingContext dc, int i, Rect r)
        {
            var p = Gradients[((i % Gradients.Length) + Gradients.Length) % Gradients.Length];
            dc.PushClip(new RectangleGeometry(r));
            dc.DrawRectangle(new LinearGradientBrush(Theme.Hex(p.A), Theme.Hex(p.B), new Point(0, 0), new Point(1, 1)), null, r);
            double m = Math.Max(r.Width, r.Height);
            foreach (var (c, x, y, rad) in p.Blobs)
            {
                var col = Theme.Hex(c);
                var b = new RadialGradientBrush
                {
                    MappingMode = BrushMappingMode.Absolute,
                    Center = new Point(r.X + x * r.Width, r.Y + y * r.Height),
                    GradientOrigin = new Point(r.X + x * r.Width, r.Y + y * r.Height),
                    RadiusX = rad * m,
                    RadiusY = rad * m,
                };
                b.GradientStops.Add(new GradientStop(Color.FromArgb(230, col.R, col.G, col.B), 0));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(0, col.R, col.G, col.B), 1));
                dc.DrawRectangle(b, null, r);
            }
            dc.Pop();
        }

        static readonly Dictionary<string, BitmapSource> wallCache = new Dictionary<string, BitmapSource>();
        public static BitmapSource Wallpaper(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (wallCache.TryGetValue(path, out var b)) return b;
            b = Imaging.Load(path);
            if (b != null) wallCache[path] = b;
            return b;
        }

        public static void DrawAspectFill(DrawingContext dc, BitmapSource img, Rect r)
        {
            double s = Math.Max(r.Width / img.PixelWidth, r.Height / img.PixelHeight);
            double w = img.PixelWidth * s, h = img.PixelHeight * s;
            dc.PushClip(new RectangleGeometry(r));
            dc.DrawImage(img, new Rect(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h));
            dc.Pop();
        }

        public static IEnumerable<string> Wallpapers()
        {
            string dir = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Fondos");
            if (System.IO.Directory.Exists(dir))
                foreach (var f in System.IO.Directory.GetFiles(dir).OrderBy(f => f)) yield return f;
            foreach (var f in Settings.Current.UserWallpapers.Where(System.IO.File.Exists)) yield return f;
        }

        public static ImageSource Swatch(int i)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen()) DrawGradient(dc, i, new Rect(0, 0, 72, 72));
            return Imaging.Render(dv, 72, 72);
        }
    }

    /// <summary>Dibuja la captura con su fondo y sus anotaciones.</summary>
    public static class EditorRender
    {
        static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-ES");

        /// <summary>Escena completa (para la pantalla y para exportar).</summary>
        public static ContainerVisual Scene(EditorModel m, Annotation draft, Guid? hiddenId, bool export)
        {
            var root = new ContainerVisual();
            var L = m.Layout();
            var full = new Rect(L.Size);
            double radius = m.HasBackground ? m.Corners * m.Scale : 0;

            if (m.HasBackground && !m.CropMode)
            {
                var bg = new DrawingVisual();
                using (var dc = bg.RenderOpen())
                {
                    switch (m.BgKind)
                    {
                        case BGKind.Gradient: Backgrounds.DrawGradient(dc, m.BgGradient, full); break;
                        case BGKind.Wallpaper:
                            var wp = Backgrounds.Wallpaper(m.BgWallpaper);
                            if (wp != null) Backgrounds.DrawAspectFill(dc, wp, full);
                            break;
                        case BGKind.Blurred:
                            Backgrounds.DrawAspectFill(dc, m.BlurredImage, full);
                            if (m.BgBlur == 1) dc.DrawRectangle(Theme.Brush(0xFFFFFF, 90), null, full);
                            if (m.BgBlur == 2) dc.DrawRectangle(Theme.Brush(0x000000, 102), null, full);
                            break;
                        case BGKind.Color: dc.DrawRectangle(new SolidColorBrush(m.BgColor), null, full); break;
                    }
                }
                root.Children.Add(bg);
                if (m.Shadow > 0.01)
                {
                    var sh = new DrawingVisual
                    {
                        Effect = new DropShadowEffect
                        {
                            BlurRadius = (8 + m.Shadow * 40) * m.Scale,
                            ShadowDepth = m.Shadow * 10 * m.Scale,
                            Direction = 270,
                            Opacity = 0.15 + m.Shadow * 0.4,
                            Color = Colors.Black,
                        },
                    };
                    using (var dc = sh.RenderOpen()) dc.DrawRoundedRectangle(Brushes.White, null, L.Content, radius, radius);
                    root.Children.Add(sh);
                }
            }

            var content = new DrawingVisual();
            using (var dc = content.RenderOpen())
            {
                bool bgOn = m.HasBackground && !m.CropMode;
                if (bgOn) dc.PushClip(new RectangleGeometry(L.Content, radius, radius));
                if (bgOn && m.Inset > 0) dc.DrawRectangle(new SolidColorBrush(m.EdgeColor), null, L.Content);
                if (bgOn && m.Inset > 0)
                {
                    double inner = Math.Max(0, radius - m.Inset * m.Scale);
                    dc.PushClip(new RectangleGeometry(L.Image, inner, inner));
                    dc.DrawImage(m.Image, L.Image);
                    dc.Pop();
                }
                else dc.DrawImage(m.Image, L.Image);
                if (bgOn) dc.Pop();
            }
            RenderOptions.SetBitmapScalingMode(content, BitmapScalingMode.HighQuality);
            root.Children.Add(content);

            var ann = new ContainerVisual { Transform = new TranslateTransform(L.Origin.X, L.Origin.Y) };
            if (!m.HasBackground || m.CropMode) ann.Clip = new RectangleGeometry(m.CropMode ? new Rect(0, 0, m.Image.PixelWidth, m.Image.PixelHeight) : m.CanvasExtent);
            bool shadows = Settings.Current.ObjectShadow;
            foreach (var a in m.Annotations)
            {
                if (a.Hidden || (hiddenId.HasValue && a.Id == hiddenId.Value)) continue;
                ann.Children.Add(AnnotationVisual(a, m, shadows));
            }
            if (draft != null) ann.Children.Add(AnnotationVisual(draft, m, shadows));
            if (m.CropMode)
            {
                var cv = new DrawingVisual();
                using (var dc = cv.RenderOpen()) CropOverlay(dc, m);
                ann.Children.Add(cv);
            }
            root.Children.Add(ann);
            return root;
        }

        static bool HasShadow(Tool t) => t is Tool.Rect or Tool.FilledRect or Tool.Ellipse or Tool.Line or Tool.Arrow or Tool.Counter or Tool.Pencil or Tool.Image;

        public static DrawingVisual AnnotationVisual(Annotation a, EditorModel m, bool shadows)
        {
            var v = new DrawingVisual();
            if (shadows && HasShadow(a.Tool))
                v.Effect = new DropShadowEffect { BlurRadius = Math.Max(3, a.Width * 1.4), ShadowDepth = Math.Max(1, a.Width * 0.18), Direction = 270, Opacity = 0.28, Color = Colors.Black };
            else if (shadows && a.Tool == Tool.Text && ToolInfo.HasBox(a.TextStyle))
                v.Effect = new DropShadowEffect { BlurRadius = Math.Max(4, a.FontSize * 0.2), ShadowDepth = Math.Max(1, a.FontSize * 0.04), Direction = 270, Opacity = 0.22 };
            else if (a.Tool == Tool.Text && (a.TextStyle == TextStyle.Standard || a.TextStyle == TextStyle.Rounded || a.TextStyle == TextStyle.Mono))
                v.Effect = new DropShadowEffect { BlurRadius = Math.Max(3, a.FontSize * 0.12), ShadowDepth = 0, Opacity = 0.3 };
            using (var dc = v.RenderOpen()) Draw(dc, a, m);
            return v;
        }

        public static void Draw(DrawingContext dc, Annotation a, EditorModel m)
        {
            bool rot = a.IsRotated;
            if (rot) { var p = a.Pivot; dc.PushTransform(new RotateTransform(a.Rotation, p.X, p.Y)); }
            var brush = new SolidColorBrush(a.Color);
            var pen = new Pen(brush, Math.Max(0.5, a.Width)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            switch (a.Tool)
            {
                case Tool.Rect:
                    { double r = a.Width * 0.8; dc.DrawRoundedRectangle(null, pen, a.Rect, r, r); break; }
                case Tool.FilledRect:
                    { double r = Math.Max(3, m.Scale * 3); dc.DrawRoundedRectangle(brush, null, a.Rect, r, r); break; }
                case Tool.Ellipse:
                    { var r = a.Rect; dc.DrawEllipse(null, pen, new Point(r.X + r.Width / 2, r.Y + r.Height / 2), r.Width / 2, r.Height / 2); break; }
                case Tool.Line:
                    dc.DrawLine(pen, a.Start, a.End); break;
                case Tool.Arrow:
                    DrawArrow(dc, a); break;
                case Tool.Text:
                    DrawText(dc, a); break;
                case Tool.Pixelate:
                    DrawHide(dc, a, m); break;
                case Tool.Spotlight:
                    {
                        var outer = new Rect(-4, -4, m.Image.PixelWidth + 8, m.Image.PixelHeight + 8);
                        Geometry shape = a.SpotShape switch
                        {
                            SpotShape.Ellipse => new EllipseGeometry(a.Rect),
                            SpotShape.Rect => new RectangleGeometry(a.Rect, 4 * m.Scale, 4 * m.Scale),
                            _ => new RectangleGeometry(a.Rect, Math.Min(a.Radius, Math.Min(a.Rect.Width, a.Rect.Height) / 2), Math.Min(a.Radius, Math.Min(a.Rect.Width, a.Rect.Height) / 2)),
                        };
                        var g = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(outer), shape);
                        dc.DrawGeometry(new SolidColorBrush(Color.FromArgb((byte)(255 * (0.2 + a.Intensity * 0.65)), 0, 0, 0)), null, g);
                        break;
                    }
                case Tool.Counter:
                    DrawCounter(dc, a); break;
                case Tool.Pencil:
                    dc.DrawGeometry(null, pen, StrokeGeometry(a.Points)); break;
                case Tool.Highlighter:
                    {
                        var hp = new Pen(new SolidColorBrush(Color.FromArgb(107, a.Color.R, a.Color.G, a.Color.B)), a.Width * 4) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat, LineJoin = PenLineJoin.Round };
                        dc.DrawGeometry(null, hp, StrokeGeometry(a.Points));
                        break;
                    }
                case Tool.Image:
                    if (a.Image != null) { dc.DrawRectangle(Brushes.White, null, a.Rect); dc.DrawImage(a.Image, a.Rect); }
                    break;
            }
            if (rot) dc.Pop();
        }

        static Geometry StrokeGeometry(List<Point> pts)
        {
            var g = new StreamGeometry();
            if (pts.Count == 0) return g;
            using (var c = g.Open())
            {
                c.BeginFigure(pts[0], false, false);
                if (pts.Count == 1) c.LineTo(new Point(pts[0].X + 0.01, pts[0].Y), true, true);
                else if (!Settings.Current.SmoothDrawing) c.PolyLineTo(pts.Skip(1).ToList(), true, true);
                else
                {
                    for (int i = 1; i < pts.Count; i++)
                    {
                        var mid = new Point((pts[i - 1].X + pts[i].X) / 2, (pts[i - 1].Y + pts[i].Y) / 2);
                        c.QuadraticBezierTo(pts[i - 1], mid, true, true);
                    }
                    c.LineTo(pts[pts.Count - 1], true, true);
                }
            }
            g.Freeze();
            return g;
        }

        static Vector? Unit(Point from, Point to)
        {
            var v = to - from;
            if (v.Length < 0.5) return null;
            v.Normalize();
            return v;
        }

        static Geometry Head(Point tip, Vector u, double L, double H)
        {
            var n = new Vector(-u.Y, u.X);
            var back = tip - u * L;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(tip, true, true);
                c.LineTo(back + n * H, true, true);
                c.LineTo(back - n * H, true, true);
            }
            g.Freeze();
            return g;
        }

        public static void DrawArrow(DrawingContext dc, Annotation a)
        {
            double w = Math.Max(1, a.Width);
            double len = (a.End - a.Start).Length;
            if (len <= 2) return;
            var brush = new SolidColorBrush(a.Color);
            var pen = new Pen(brush, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            var thin = new Pen(brush, w * 0.4) { LineJoin = PenLineJoin.Round };
            double L = Math.Min(len * 0.45, Math.Max(10, w * 3.8)), H = L * 0.55;
            switch (a.ArrowStyle)
            {
                case ArrowStyle.Standard:
                case ArrowStyle.Double:
                    {
                        var u = Unit(a.Start, a.End);
                        if (u == null) return;
                        var s = a.ArrowStyle == ArrowStyle.Double ? a.Start + u.Value * L * 0.8 : a.Start;
                        var e = a.End - u.Value * L * 0.8;
                        dc.DrawLine(pen, s, e);
                        dc.DrawGeometry(brush, thin, Head(a.End, u.Value, L, H));
                        if (a.ArrowStyle == ArrowStyle.Double) dc.DrawGeometry(brush, thin, Head(a.Start, -u.Value, L, H));
                        break;
                    }
                case ArrowStyle.Fancy:
                    {
                        var u0 = Unit(a.Start, a.End);
                        if (u0 == null) return;
                        var u = u0.Value; var n = new Vector(-u.Y, u.X);
                        Point Pt(double along, double side) => a.End - u * along + n * side;
                        double head = Math.Min(len * 0.39, Math.Max(22, w * 17));
                        double round = Math.Max(1.5, head * 0.055);
                        double half = head * 0.47 - round / 2;
                        double neck = head * 0.17 - round / 2;
                        double tail = Math.Max(0.5, head * 0.02);
                        double back = head - round / 2;
                        var g = new StreamGeometry();
                        using (var c = g.Open())
                        {
                            c.BeginFigure(Pt(len - round / 2, tail), true, true);
                            c.LineTo(Pt(back, Math.Max(tail, neck)), true, true);
                            c.LineTo(Pt(back, half), true, true);
                            c.LineTo(Pt(round * 0.6, 0), true, true);
                            c.LineTo(Pt(back, -half), true, true);
                            c.LineTo(Pt(back, -Math.Max(tail, neck)), true, true);
                            c.LineTo(Pt(len - round / 2, -tail), true, true);
                        }
                        g.Freeze();
                        dc.DrawGeometry(brush, new Pen(brush, round) { LineJoin = PenLineJoin.Round }, g);
                        break;
                    }
                case ArrowStyle.Curved:
                    {
                        var cp = a.Control ?? Annotation.DefaultControl(a.Start, a.End);
                        var u = Unit(cp, a.End);
                        if (u == null) return;
                        var e = a.End - u.Value * L * 0.8;
                        var g = new StreamGeometry();
                        using (var c = g.Open())
                        {
                            c.BeginFigure(a.Start, false, false);
                            c.QuadraticBezierTo(cp, e, true, true);
                        }
                        g.Freeze();
                        dc.DrawGeometry(null, pen, g);
                        dc.DrawGeometry(brush, thin, Head(a.End, u.Value, L, H));
                        break;
                    }
            }
        }

        // ---------- Texto ----------

        public static FontFamily FamilyFor(TextStyle s) => s switch
        {
            TextStyle.Mono or TextStyle.MonoBox => Theme.FontMono,
            TextStyle.Rounded or TextStyle.RoundedBox => Theme.FontRounded,
            _ => new FontFamily("Segoe UI"),
        };

        public static Size TextPadding(Annotation a) => ToolInfo.HasBox(a.TextStyle) ? new Size(a.FontSize * 0.38, a.FontSize * 0.16) : new Size(0, 0);

        public static Color TextColor(Annotation a) => a.TextStyle switch
        {
            TextStyle.Outlined => Colors.White,
            TextStyle.Box or TextStyle.MonoBox or TextStyle.RoundedBox => Theme.Contrast(a.Color),
            _ => a.Color,
        };

        public static FormattedText Formatted(Annotation a)
        {
            string text = string.IsNullOrEmpty(a.Text) ? " " : a.Text;
            var tf = new Typeface(FamilyFor(a.TextStyle), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
            var ft = new FormattedText(text, Culture, FlowDirection.LeftToRight, tf, Math.Max(6, a.FontSize), new SolidColorBrush(TextColor(a)), 1.0);
            foreach (var s in a.Spans)
            {
                int start = Math.Max(0, Math.Min(text.Length, s.Start));
                int len = Math.Max(0, Math.Min(text.Length - start, s.Length));
                if (len == 0) continue;
                if (s.Bold.HasValue) ft.SetFontWeight(s.Bold.Value ? FontWeights.Bold : FontWeights.Normal, start, len);
                if (s.Italic.HasValue) ft.SetFontStyle(s.Italic.Value ? FontStyles.Italic : FontStyles.Normal, start, len);
                var deco = new TextDecorationCollection();
                if (s.Underline) foreach (var d in TextDecorations.Underline) deco.Add(d);
                if (s.Strike) foreach (var d in TextDecorations.Strikethrough) deco.Add(d);
                if (deco.Count > 0) ft.SetTextDecorations(deco, start, len);
                if (!string.IsNullOrEmpty(s.Color) && a.TextStyle != TextStyle.Outlined) ft.SetForegroundBrush(new SolidColorBrush(Theme.FromHexString(s.Color)), start, len);
            }
            return ft;
        }

        public static Size TextSize(Annotation a)
        {
            var ft = Formatted(a);
            var p = TextPadding(a);
            return new Size(Math.Ceiling(ft.WidthIncludingTrailingWhitespace) + 2 + p.Width * 2, Math.Ceiling(ft.Height) + p.Height * 2);
        }

        static void DrawText(DrawingContext dc, Annotation a)
        {
            var size = TextSize(a);
            var r = new Rect(a.Start, size);
            if (ToolInfo.HasBox(a.TextStyle))
            {
                double rad = a.TextStyle == TextStyle.RoundedBox ? size.Height / 2 : a.FontSize * 0.16;
                dc.DrawRoundedRectangle(new SolidColorBrush(a.Color), null, r, rad, rad);
            }
            var p = TextPadding(a);
            var ft = Formatted(a);
            var origin = new Point(r.X + p.Width + 1, r.Y + p.Height);
            if (a.TextStyle == TextStyle.Outlined)
            {
                var geo = ft.BuildGeometry(origin);
                dc.DrawGeometry(null, new Pen(new SolidColorBrush(a.Color), Math.Max(1.5, a.FontSize * 0.14)) { LineJoin = PenLineJoin.Round }, geo);
                dc.DrawGeometry(Brushes.White, null, geo);
            }
            else dc.DrawText(ft, origin);
        }

        // ---------- Números ----------

        public static double CounterDiameter(Annotation a) => Math.Max(20, a.Width * 5 + 30);

        static FormattedText CounterText(Annotation a)
        {
            double d = CounterDiameter(a);
            var tf = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Black, FontStretches.Normal);
            return new FormattedText(ToolInfo.Label(a.CounterStyle, a.Number), Culture, FlowDirection.LeftToRight, tf, d * 0.52, new SolidColorBrush(Theme.Contrast(a.Color)), 1.0);
        }

        public static Size CounterSize(Annotation a)
        {
            double d = CounterDiameter(a);
            double w = CounterText(a).Width;
            return new Size(Math.Max(d, w + d * 0.5), d);
        }

        static void DrawCounter(DrawingContext dc, Annotation a)
        {
            var s = CounterSize(a);
            var r = new Rect(a.Start.X - s.Width / 2, a.Start.Y - s.Height / 2, s.Width, s.Height);
            dc.DrawRoundedRectangle(new SolidColorBrush(a.Color), null, r, s.Height / 2, s.Height / 2);
            var ft = CounterText(a);
            dc.DrawText(ft, new Point(r.X + (r.Width - ft.Width) / 2, r.Y + (r.Height - ft.Height) / 2));
        }

        // ---------- Ocultar ----------

        static void DrawHide(DrawingContext dc, Annotation a, EditorModel m)
        {
            var img = m.Image;
            var r = Rect.Intersect(a.Rect, new Rect(0, 0, img.PixelWidth, img.PixelHeight));
            if (r.IsEmpty || r.Width < 2 || r.Height < 2) return;
            var ir = new Int32Rect((int)Math.Floor(r.X), (int)Math.Floor(r.Y), (int)Math.Ceiling(r.Width), (int)Math.Ceiling(r.Height));
            ir = Imaging.Clamp(ir, img.PixelWidth, img.PixelHeight);
            var dest = new Rect(ir.X, ir.Y, ir.Width, ir.Height);
            if (a.BlurMode == BlurMode.Blackout) { dc.DrawRectangle(Brushes.Black, null, dest); return; }
            string key = $"{a.BlurMode}-{ir.X}-{ir.Y}-{ir.Width}-{ir.Height}-{(int)(a.Intensity * 100)}-{m.ImageVersion}";
            if (!m.HideCache.TryGetValue(key, out var outImg))
            {
                double k = m.Scale / 2;
                switch (a.BlurMode)
                {
                    case BlurMode.Pixelate:
                        outImg = Imaging.Pixelate(img, ir, (int)Math.Max(4, (5 + a.Intensity * 40) * Math.Max(0.5, k)));
                        break;
                    case BlurMode.Secure:
                        {
                            int block = (int)Math.Max(6, (8 + a.Intensity * 40) * Math.Max(0.5, k));
                            outImg = Imaging.Blur(Imaging.Pixelate(img, ir, block), Math.Max(2, (int)(block * 0.6)));
                            break;
                        }
                    default:
                        outImg = Imaging.Blur(Imaging.Crop(img, ir), (int)Math.Max(2, (3 + a.Intensity * 28) * Math.Max(0.5, k)));
                        break;
                }
                if (m.HideCache.Count > 60) m.HideCache.Clear();
                m.HideCache[key] = outImg;
            }
            dc.DrawImage(outImg, dest);
        }

        // ---------- Recorte ----------

        static void CropOverlay(DrawingContext dc, EditorModel m)
        {
            var full = new Rect(0, 0, m.Image.PixelWidth, m.Image.PixelHeight);
            var r = m.CropDraft;
            var g = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(full), new RectangleGeometry(r));
            dc.DrawGeometry(Theme.Brush(0x000000, 128), null, g);
            double lw = Math.Max(1, 1.5 * m.Scale);
            var thin = new Pen(Theme.Brush(0xFFFFFF, 128), lw * 0.6);
            for (int i = 1; i <= 2; i++)
            {
                double x = r.X + r.Width * i / 3, y = r.Y + r.Height * i / 3;
                dc.DrawLine(thin, new Point(x, r.Y), new Point(x, r.Bottom));
                dc.DrawLine(thin, new Point(r.X, y), new Point(r.Right, y));
            }
            dc.DrawRectangle(null, new Pen(Brushes.White, lw), r);
        }
    }
}
