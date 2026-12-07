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

        public static void DrawAspectFill(DrawingContext dc, BitmapSource img, Rect r) => DrawAspectFill(dc, img, r, 1, 0, 0);

        /// <summary>Llena el rectángulo con la imagen; con zoom (≥1) y desplazamiento (−1…1) para elegir qué parte se ve.</summary>
        public static void DrawAspectFill(DrawingContext dc, BitmapSource img, Rect r, double zoom, double offX, double offY)
        {
            if (img == null || img.PixelWidth == 0 || img.PixelHeight == 0) return;
            double s = Math.Max(r.Width / img.PixelWidth, r.Height / img.PixelHeight) * Math.Max(1, zoom);
            double w = img.PixelWidth * s, h = img.PixelHeight * s;
            double ox = Math.Max(-1, Math.Min(1, offX)) * (w - r.Width) / 2;
            double oy = Math.Max(-1, Math.Min(1, offY)) * (h - r.Height) / 2;
            dc.PushClip(new RectangleGeometry(r));
            dc.DrawImage(img, new Rect(r.X + (r.Width - w) / 2 + ox, r.Y + (r.Height - h) / 2 + oy, w, h));
            dc.Pop();
        }

        static readonly Dictionary<string, BitmapSource> blurCache = new Dictionary<string, BitmapSource>();

        /// <summary>Fondo de pantalla desenfocado (como en Apple): bordes extendidos, nada queda transparente.</summary>
        public static BitmapSource BlurredWallpaper(string path, double amount)
        {
            var src = Wallpaper(path);
            if (src == null) return null;
            double a = Math.Round(Math.Max(0, Math.Min(1, amount)) * 50) / 50;
            if (a <= 0) return src;
            string key = path + "|" + a;
            if (blurCache.TryGetValue(key, out var c)) return c;
            double f = Math.Min(1.0, 600.0 / Math.Max(src.PixelWidth, src.PixelHeight));
            var small = f < 1 ? Imaging.Scale(src, f, f) : src;
            int rad = Math.Max(1, (int)Math.Round(Math.Max(small.PixelWidth, small.PixelHeight) * 0.06 * a));
            var outImg = Imaging.Blur(small, rad);
            if (blurCache.Count > 10) blurCache.Clear();
            blurCache[key] = outImg;
            return outImg;
        }

        public static bool IsUserWallpaper(string path) => Settings.Current.UserWallpapers.Contains(path);

        public static void RemoveWallpaper(string path)
        {
            Settings.Current.UserWallpapers.Remove(path);
            Settings.Save();
            wallCache.Remove(path);
            foreach (var k in blurCache.Keys.Where(k => k.StartsWith(path + "|")).ToList()) blurCache.Remove(k);
        }

        public static void PurgeCaches() { wallCache.Clear(); blurCache.Clear(); }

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
                            var wp = m.WallpaperBlur > 0.005 ? Backgrounds.BlurredWallpaper(m.BgWallpaper, m.WallpaperBlur) : Backgrounds.Wallpaper(m.BgWallpaper);
                            if (wp != null) Backgrounds.DrawAspectFill(dc, wp, full, m.WallpaperZoom, m.WallpaperOffsetX, m.WallpaperOffsetY);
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
            if (m.CounterArrows)
            {
                var links = new DrawingVisual();
                using (var dc = links.RenderOpen()) CounterLinks(dc, m);
                ann.Children.Add(links);
            }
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

        static bool HasShadow(Tool t) => t is Tool.Rect or Tool.FilledRect or Tool.Ellipse or Tool.Polygon or Tool.Star or Tool.Line or Tool.Counter or Tool.Pencil or Tool.Image or Tool.Stamp or Tool.Formula;

        /// <summary>Sombra escalada por la del elemento (con 1 queda igual que siempre; con 0 no hay).</summary>
        static DropShadowEffect Soft(double k, double blur, double depth, double opacity)
        {
            if (k <= 0.01) return null;
            return new DropShadowEffect { BlurRadius = blur * (0.5 + 0.5 * k), ShadowDepth = depth * k, Direction = 270, Opacity = Math.Min(0.75, opacity * k), Color = Colors.Black };
        }

        public static DrawingVisual AnnotationVisual(Annotation a, EditorModel m, bool shadows)
        {
            var v = new DrawingVisual();
            // Sombra del elemento (barra de arriba o clic derecho › Sombra) y «Dibujar sombra en los objetos» (Ajustes).
            double k = Math.Max(0, Math.Min(2, a.Shadow));
            double ks = shadows ? k : 0;
            if (HasShadow(a.Tool))
                v.Effect = Soft(ks, Math.Max(3, a.Width * 1.6), Math.Max(1, a.Width * 0.15), 0.22);
            else if (a.Tool == Tool.Arrow)
            {
                // Un solo color y una sola pieza; sombra paralela muy sutil (sin relieve).
                double h = a.ArrowHeadLength;
                v.Effect = Soft(ks, Math.Max(3, h * 0.12), Math.Max(1, h * 0.025), 0.16);
            }
            else if (a.Tool == Tool.Text)
            {
                if (ToolInfo.HasBox(a.TextStyle)) v.Effect = Soft(ks, Math.Max(3, a.FontSize * 0.14), 1, 0.14);
                else if (a.TextStyle == TextStyle.Outlined) v.Effect = Soft(ks, Math.Max(3, a.FontSize * 0.12), Math.Max(1, a.FontSize * 0.02), 0.22);
                else v.Effect = Soft(k, Math.Max(3, a.FontSize * 0.1), 0, 0.25);   // halo del texto sin caja
            }
            else if (a.Tool == Tool.Magnifier)
                v.Effect = Soft(ks, Math.Max(8, a.Rect.Width * 0.08), Math.Max(2, a.Rect.Height * 0.02), 0.28);
            if (a.Tool == Tool.Magnifier)
                RenderOptions.SetBitmapScalingMode(v, a.Zoom >= 3 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
            using (var dc = v.RenderOpen()) Draw(dc, a, m);
            return v;
        }

        /// <summary>Rectángulo con las esquinas suaves de Apple (curvatura continua).</summary>
        public static Geometry AppleRounded(Rect r, double radius)
        {
            double rad = Math.Max(0, Math.Min(radius, Math.Min(r.Width, r.Height) / 2));
            if (rad < 0.3) return new RectangleGeometry(r);
            double e = Math.Min(rad * 1.28, Math.Min(r.Width, r.Height) / 2);   // donde empieza la curva
            double k = e * 0.45;                                                   // tiradores de la curva
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                double x0 = r.Left, y0 = r.Top, x1 = r.Right, y1 = r.Bottom;
                c.BeginFigure(new Point(x0 + e, y0), true, true);
                c.LineTo(new Point(x1 - e, y0), true, true);
                c.BezierTo(new Point(x1 - k, y0), new Point(x1, y0 + k), new Point(x1, y0 + e), true, true);
                c.LineTo(new Point(x1, y1 - e), true, true);
                c.BezierTo(new Point(x1, y1 - k), new Point(x1 - k, y1), new Point(x1 - e, y1), true, true);
                c.LineTo(new Point(x0 + e, y1), true, true);
                c.BezierTo(new Point(x0 + k, y1), new Point(x0, y1 - k), new Point(x0, y1 - e), true, true);
                c.LineTo(new Point(x0, y0 + e), true, true);
                c.BezierTo(new Point(x0, y0 + k), new Point(x0 + k, y0), new Point(x0 + e, y0), true, true);
            }
            g.Freeze();
            return g;
        }

        static Geometry PolygonGeometry(List<Point> v)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(v[0], true, true);
                c.PolyLineTo(v.Skip(1).ToList(), true, true);
            }
            g.Freeze();
            return g;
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
                    dc.DrawGeometry(null, pen, AppleRounded(a.Rect, a.Radius)); break;
                case Tool.FilledRect:
                    dc.DrawGeometry(brush, null, AppleRounded(a.Rect, a.Radius)); break;
                case Tool.Ellipse:
                    {
                        var r = a.Rect;
                        var c = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
                        if (a.Filled) dc.DrawEllipse(brush, null, c, r.Width / 2, r.Height / 2);
                        else dc.DrawEllipse(null, pen, c, r.Width / 2, r.Height / 2);
                        break;
                    }
                case Tool.Polygon:
                case Tool.Star:
                    {
                        var v = a.PolygonVertices;
                        if (v.Count < 3) break;
                        var g = PolygonGeometry(v);
                        if (a.Filled) dc.DrawGeometry(brush, null, g); else dc.DrawGeometry(null, pen, g);
                        break;
                    }
                case Tool.Line:
                    if (a.Points.Count > 0) dc.DrawGeometry(null, pen, LineCurve.Path(a));     // curva suave por sus puntos verdes
                    else dc.DrawLine(pen, a.Start, a.End);
                    break;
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
                            _ => AppleRounded(a.Rect, a.Radius),
                        };
                        var g = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(outer), shape);
                        dc.DrawGeometry(new SolidColorBrush(Color.FromArgb((byte)(255 * (0.2 + a.Intensity * 0.65)), 0, 0, 0)), null, g);
                        break;
                    }
                case Tool.Magnifier:
                    DrawMagnifier(dc, a, m); break;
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
                    if (a.Image != null)
                    {
                        if (m.ImageCropId == a.Id)
                        {
                            // Recortando: la imagen entera se ve tenue alrededor de lo que queda.
                            var fr = a.FullImageRect;
                            dc.PushOpacity(0.28);
                            dc.DrawImage(a.Image, fr);
                            dc.Pop();
                            dc.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(230, 255, 255, 255)), Math.Max(1, 1.2 * m.Scale)) { DashStyle = new DashStyle(new double[] { 4, 3 }, 0) }, fr);
                        }
                        dc.DrawRectangle(Brushes.White, null, a.Rect);
                        dc.DrawImage(a.VisibleImage, a.Rect);
                    }
                    break;
                case Tool.Stamp:
                    Stamps.Draw(dc, a); break;
                case Tool.Formula:
                    Formula.Draw(dc, a); break;
                case Tool.TextGrab:
                    {
                        // Copiar texto: solo el área que se está eligiendo (no queda en la captura).
                        var acc = Theme.AccentColor;
                        var pen2 = new Pen(new SolidColorBrush(acc), Math.Max(1, 1.5 * m.Scale)) { DashStyle = new DashStyle(new double[] { 4, 2.7 }, 0) };
                        dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(26, acc.R, acc.G, acc.B)), pen2, a.Rect);
                        break;
                    }
            }
            if (rot) dc.Pop();
        }

        // ---------- Lupa ----------

        public static Geometry MagnifierShape(Annotation a, Rect r) => a.SpotShape switch
        {
            SpotShape.Ellipse => new EllipseGeometry(r),
            SpotShape.Rect => new RectangleGeometry(r, Math.Min(r.Width, r.Height) * 0.04, Math.Min(r.Width, r.Height) * 0.04),
            _ => AppleRounded(r, Math.Min(r.Width, r.Height) * 0.22),
        };

        /// <summary>Lupa: amplía la captura debajo de ella (o en otro lugar, unida con una línea fina).</summary>
        static void DrawMagnifier(DrawingContext dc, Annotation a, EditorModel m)
        {
            var r = a.Rect;
            if (r.Width <= 2 || r.Height <= 2)
            {
                // Recién empezada: solo se ve el punto que se va a ampliar.
                if (a.Control.HasValue)
                {
                    double d0 = 160 * m.Scale / Math.Max(1.05, a.Zoom);
                    dc.DrawEllipse(null, new Pen(new SolidColorBrush(a.Color), Math.Max(1, a.Width * 0.5)), a.Control.Value, d0 / 2, d0 / 2);
                }
                return;
            }
            double z = Math.Max(1.05, a.Zoom);
            var src = a.Control ?? new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
            double sw = r.Width / z, sh = r.Height / z;
            var srcRect = new Rect(src.X - sw / 2, src.Y - sh / 2, sw, sh);
            var border = new SolidColorBrush(a.Color);
            double bw = Math.Max(0, a.Width);
            if (a.Control != null)
            {
                double dx = r.X + r.Width / 2 - src.X, dy = r.Y + r.Height / 2 - src.Y;
                double d = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
                double ux = dx / d, uy = dy / d;
                var thin = new Pen(border, Math.Max(1, bw * 0.5)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                if (d > Math.Min(r.Width, r.Height) / 2 + Math.Min(sw, sh) / 2)
                {
                    var s0 = new Point(src.X + ux * Math.Min(sw, sh) / 2, src.Y + uy * Math.Min(sw, sh) / 2);
                    var s1 = new Point(r.X + r.Width / 2 - ux * Math.Min(r.Width, r.Height) / 2, r.Y + r.Height / 2 - uy * Math.Min(r.Width, r.Height) / 2);
                    dc.DrawLine(thin, s0, s1);
                }
                dc.DrawGeometry(null, thin, MagnifierShape(a, srcRect));
            }
            var lens = MagnifierShape(a, r);
            dc.DrawGeometry(Brushes.White, null, lens);
            dc.PushClip(lens);
            var baseImg = m.PixelSource().img;              // con las imágenes agregadas o unidas
            var full = new Rect(0, 0, baseImg.PixelWidth, baseImg.PixelHeight);
            var vis = Rect.Intersect(srcRect, full);
            if (!vis.IsEmpty && vis.Width >= 1 && vis.Height >= 1)
            {
                var ir = Imaging.Clamp(new Int32Rect((int)Math.Floor(vis.X), (int)Math.Floor(vis.Y), (int)Math.Ceiling(vis.Width), (int)Math.Ceiling(vis.Height)), baseImg.PixelWidth, baseImg.PixelHeight);
                if (ir.Width > 0 && ir.Height > 0)
                {
                    var piece = new CroppedBitmap(baseImg, ir);
                    var dst = new Rect(r.X + (ir.X - srcRect.X) * z, r.Y + (ir.Y - srcRect.Y) * z, ir.Width * z, ir.Height * z);
                    dc.DrawImage(piece, dst);
                }
            }
            dc.Pop();
            if (bw > 0.2) { var ins = r; ins.Inflate(-bw / 2, -bw / 2); if (ins.Width > 0 && ins.Height > 0) dc.DrawGeometry(null, new Pen(border, bw), MagnifierShape(a, ins)); }
            var gl = r; gl.Inflate(-(bw + 1), -(bw + 1));
            if (gl.Width > 0 && gl.Height > 0) dc.DrawGeometry(null, new Pen(Theme.Brush(0xFFFFFF, 115), 1), MagnifierShape(a, gl));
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

        /// <summary>Polígono cerrado con un redondeo propio en cada vértice (0 = esquina viva).</summary>
        public static Geometry RoundedPolygon(IList<(Point p, double r)> v)
        {
            var g = new StreamGeometry();
            int n = v.Count;
            if (n < 3) return g;
            using (var c = g.Open())
            {
                var a0 = v[n - 1].p; var b0 = v[0].p;
                c.BeginFigure(new Point((a0.X + b0.X) / 2, (a0.Y + b0.Y) / 2), true, true);
                for (int i = 0; i < n; i++)
                {
                    var cur = v[i].p; var next = v[(i + 1) % n].p; var prev = v[(i - 1 + n) % n].p;
                    double r = v[i].r;
                    if (r > 0)
                    {
                        var d1 = prev - cur; var d2 = next - cur;
                        double l1 = d1.Length, l2 = d2.Length;
                        if (l1 < 1e-6 || l2 < 1e-6) { c.LineTo(cur, true, true); continue; }
                        d1 /= l1; d2 /= l2;
                        double ang = Math.Acos(Math.Max(-1, Math.Min(1, d1.X * d2.X + d1.Y * d2.Y)));
                        double maxT = Math.Min(l1, l2) / 2;
                        r = Math.Min(r, maxT * Math.Tan(ang / 2));
                        if (r > 0.05 && ang > 1e-3)
                        {
                            double t = r / Math.Tan(ang / 2);
                            var t1 = cur + d1 * t; var t2 = cur + d2 * t;
                            double cross = d1.X * d2.Y - d1.Y * d2.X;
                            c.LineTo(t1, true, true);
                            c.ArcTo(t2, new Size(r, r), 0, false, cross > 0 ? SweepDirection.Counterclockwise : SweepDirection.Clockwise, true, true);
                        }
                        else c.LineTo(cur, true, true);
                    }
                    else c.LineTo(cur, true, true);
                }
            }
            g.Freeze();
            return g;
        }

        /// <summary>Flechas de relleno sólido de un solo color (como en Mac):
        /// Normal: cuerpo en cuña con cola redondeada y punta triangular de esquinas redondeadas.
        /// Elegante: cola de aguja y punta de dardo con aletas hacia atrás; todo afilado.</summary>
        public static void DrawArrow(DrawingContext dc, Annotation a)
        {
            double len = (a.End - a.Start).Length;
            if (len <= 2) return;
            var brush = new SolidColorBrush(a.Color);
            double h = a.ArrowHeadLength;

            if (a.ArrowStyle == ArrowStyle.Curved)
            {
                var cp = a.Control ?? Annotation.DefaultControl(a.Start, a.End);
                var u0 = Unit(cp, a.End);
                if (u0 == null) return;
                var u = u0.Value; var n = new Vector(-u.Y, u.X);
                double B = h * 0.42;
                var baseP = a.End - u * h;
                var e = a.End - u * h * 0.9;
                var g = new StreamGeometry();
                using (var c = g.Open()) { c.BeginFigure(a.Start, false, false); c.QuadraticBezierTo(cp, e, true, true); }
                g.Freeze();
                dc.DrawGeometry(null, new Pen(brush, Math.Max(a.Width, B * 0.5)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
                double rc0 = h * 0.05;
                dc.DrawGeometry(brush, null, RoundedPolygon(new List<(Point, double)> { (baseP + n * B, rc0), (a.End, rc0), (baseP - n * B, rc0) }));
                return;
            }

            var uu = Unit(a.Start, a.End);
            if (uu == null) return;
            var U = uu.Value; var N = new Vector(-U.Y, U.X);
            Point P(double x, double y) => a.Start + U * x + N * y;
            Geometry path;
            switch (a.ArrowStyle)
            {
                case ArrowStyle.Fancy:
                    {
                        double S = h * 0.46, j = h * 0.88, bh = h * 0.18;
                        path = RoundedPolygon(new List<(Point, double)>
                        {
                            (P(0, 0), 0), (P(len - j, bh), 0), (P(len - h, S), 0), (P(len, 0), 0), (P(len - h, -S), 0), (P(len - j, -bh), 0),
                        });
                        break;
                    }
                case ArrowStyle.Double:
                    {
                        double B = h * 0.42, bh = h * 0.144, rc = h * 0.05;
                        path = RoundedPolygon(new List<(Point, double)>
                        {
                            (P(0, 0), rc), (P(h, B), rc), (P(h, bh), 0), (P(len - h, bh), 0), (P(len - h, B), rc),
                            (P(len, 0), rc), (P(len - h, -B), rc), (P(len - h, -bh), 0), (P(h, -bh), 0), (P(h, -B), rc),
                        });
                        break;
                    }
                default:
                    {
                        double B = h * 0.42, bh = h * 0.144, rc = h * 0.05, t = Math.Max(0.8, h * 0.05);
                        path = RoundedPolygon(new List<(Point, double)>
                        {
                            (P(0, t), t), (P(len - h, bh), 0), (P(len - h, B), rc), (P(len, 0), rc), (P(len - h, -B), rc), (P(len - h, -bh), 0), (P(0, -t), t),
                        });
                        break;
                    }
            }
            dc.DrawGeometry(brush, null, path);
        }

        // ---------- Texto ----------

        /// <summary>Tipo de letra del texto: el elegido o el de su estilo.</summary>
        public static FontFamily FamilyOf(Annotation a) => !string.IsNullOrEmpty(a.FontName) ? new FontFamily(a.FontName) : FamilyFor(a.TextStyle);

        public static FontFamily FamilyFor(TextStyle s) => s switch
        {
            TextStyle.Mono or TextStyle.MonoBox => Theme.FontMono,
            TextStyle.Rounded or TextStyle.RoundedBox => Theme.FontRounded,
            _ => new FontFamily("Segoe UI"),
        };

        /// <summary>Mono y Caja redondeada: seminegrita; el resto, negrita.</summary>
        public static FontWeight StrongWeight(TextStyle s) => s is TextStyle.Mono or TextStyle.MonoBox or TextStyle.RoundedBox ? FontWeights.SemiBold : FontWeights.Bold;

        public static Size TextPadding(Annotation a)
        {
            switch (a.TextStyle)
            {
                case TextStyle.Box: case TextStyle.MonoBox: return new Size(a.FontSize * 0.3, a.FontSize * 0.12);
                case TextStyle.RoundedBox: return new Size(a.FontSize * 0.55, a.FontSize * 0.14);
                case TextStyle.Bubble: return new Size(a.FontSize * 0.5, a.FontSize * 0.26);
                case TextStyle.Outlined:
                    double o = a.OutlineSize ?? 0.085;
                    return new Size(a.FontSize * (o + 0.015), a.FontSize * Math.Max(0.08, o));
                default: return new Size(0, 0);
            }
        }

        /// <summary>El texto va siempre del color elegido (en Contorno, el contorno va aparte).</summary>
        public static Color TextColor(Annotation a) => a.Color;

        static bool IsLight(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255 > 0.82;

        /// <summary>Fondo de las cajas: el elegido o un tinte muy claro del color del texto (Caja mono: blanco; texto claro: caja oscura).</summary>
        public static Color BoxFill(Annotation a)
        {
            if (a.BoxColor.HasValue) return a.BoxColor.Value;
            var c = a.Color;
            if (IsLight(c)) return Color.FromRgb(33, 33, 33);
            if (a.TextStyle == TextStyle.MonoBox) return Colors.White;
            return Color.FromRgb((byte)(255 + (c.R - 255) * 0.07), (byte)(255 + (c.G - 255) * 0.07), (byte)(255 + (c.B - 255) * 0.07));
        }

        public static FormattedText Formatted(Annotation a)
        {
            string text = string.IsNullOrEmpty(a.Text) ? " " : a.Text;
            var tf = new Typeface(FamilyOf(a), FontStyles.Normal, StrongWeight(a.TextStyle), FontStretches.Normal);
            var ft = new FormattedText(text, Culture, FlowDirection.LeftToRight, tf, Math.Max(6, a.FontSize), new SolidColorBrush(TextColor(a)), 1.0);
            foreach (var s in a.Spans)
            {
                int start = Math.Max(0, Math.Min(text.Length, s.Start));
                int len = Math.Max(0, Math.Min(text.Length - start, s.Length));
                if (len == 0) continue;
                if (s.Bold.HasValue) ft.SetFontWeight(s.Bold.Value ? StrongWeight(a.TextStyle) : FontWeights.Normal, start, len);
                if (s.Italic.HasValue) ft.SetFontStyle(s.Italic.Value ? FontStyles.Italic : FontStyles.Normal, start, len);
                var deco = new TextDecorationCollection();
                if (s.Underline) foreach (var d in TextDecorations.Underline) deco.Add(d);
                if (s.Strike) foreach (var d in TextDecorations.Strikethrough) deco.Add(d);
                if (deco.Count > 0) ft.SetTextDecorations(deco, start, len);
                if (!string.IsNullOrEmpty(s.Color)) ft.SetForegroundBrush(new SolidColorBrush(Theme.FromHexString(s.Color)), start, len);
                if (!string.IsNullOrEmpty(s.Font)) ft.SetFontFamily(new FontFamily(s.Font), start, len);
                if (s.Size.HasValue && s.Size.Value > 1) ft.SetFontSize(s.Size.Value, start, len);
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
                // Caja: esquinas suaves; Caja mono: rectas; Caja redondeada: cápsula (o lo que diga el deslizador).
                double round = Math.Max(0, Math.Min(1, a.BoxRound ?? ToolInfo.DefaultBoxRound(a.TextStyle)));
                double rad = round * size.Height / 2;
                Geometry box = rad > 0 ? AppleRounded(r, rad) : new RectangleGeometry(r);
                if (a.TextStyle == TextStyle.Bubble && a.Control.HasValue)
                {
                    // La colita, del mismo color y en una sola pieza con la caja.
                    var tail = BubbleTail(r, rad, a.Control.Value, a.FontSize);
                    if (tail != null) box = new CombinedGeometry(GeometryCombineMode.Union, box, tail);
                }
                dc.DrawGeometry(new SolidColorBrush(BoxFill(a)), null, box);
            }
            var p = TextPadding(a);
            var ft = Formatted(a);
            var origin = new Point(r.X + p.Width + 1, r.Y + p.Height);
            if (a.TextStyle == TextStyle.Outlined)
            {
                // Contorno redondeado por fuera de las letras (blanco o el color elegido).
                var geo = ft.BuildGeometry(origin);
                double rad = Math.Max(1, a.FontSize * (a.OutlineSize ?? 0.085));
                var ob = new SolidColorBrush(a.BoxColor ?? Colors.White);
                dc.DrawGeometry(ob, new Pen(ob, rad * 2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, geo);
            }
            dc.DrawText(ft, origin);
        }

        /// <summary>Colita del globo: un triángulo suave que sale del borde de la caja más cercano a la punta.</summary>
        public static Geometry BubbleTail(Rect r, double radius, Point tip, double fontSize)
        {
            var big = r; big.Inflate(2, 2);
            if (big.Contains(tip)) return null;
            var c = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
            double dx = tip.X - c.X, dy = tip.Y - c.Y;
            double sx = dx == 0 ? double.PositiveInfinity : (r.Width / 2) / Math.Abs(dx);
            double sy = dy == 0 ? double.PositiveInfinity : (r.Height / 2) / Math.Abs(dy);
            double half = Math.Max(4, Math.Min(fontSize * 0.42, Math.Min(r.Width, r.Height) * 0.3));
            double inset = Math.Max(1, radius * 0.3);
            Point b1, b2;
            if (sx < sy)
            {
                double x = dx > 0 ? r.Right - inset : r.Left + inset;
                double y = Math.Min(Math.Max(c.Y + dy * sx, r.Top + radius + half), r.Bottom - radius - half);
                if (r.Height < 2 * (radius + half)) y = c.Y;
                b1 = new Point(x, y - half); b2 = new Point(x, y + half);
            }
            else
            {
                double y = dy > 0 ? r.Bottom - inset : r.Top + inset;
                double x = Math.Min(Math.Max(c.X + dx * sy, r.Left + radius + half), r.Right - radius - half);
                if (r.Width < 2 * (radius + half)) x = c.X;
                b1 = new Point(x - half, y); b2 = new Point(x + half, y);
            }
            // La base entra bien adentro de la caja (por debajo de las esquinas redondeadas): sin huecos entre colita y caja.
            var bmid = new Point((b1.X + b2.X) / 2, (b1.Y + b2.Y) / 2);
            double tcx = c.X - bmid.X, tcy = c.Y - bmid.Y, dcen = Math.Max(0.001, Math.Sqrt(tcx * tcx + tcy * tcy));
            double depth = Math.Min(Math.Max(radius * 1.15, half) + 2, dcen * 0.9);
            b1 = new Point(b1.X + tcx / dcen * depth, b1.Y + tcy / dcen * depth);
            b2 = new Point(b2.X + tcx / dcen * depth, b2.Y + tcy / dcen * depth);
            // Lados apenas curvados: se ve como un globo de diálogo, no como una flecha.
            var bm = new Point((b1.X + b2.X) / 2, (b1.Y + b2.Y) / 2);
            Point Ctrl(Point b) { var mid = new Point((b.X + tip.X) / 2, (b.Y + tip.Y) / 2); return new Point(mid.X + (bm.X - mid.X) * 0.18, mid.Y + (bm.Y - mid.Y) * 0.18); }
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(b1, true, true);
                ctx.QuadraticBezierTo(Ctrl(b1), tip, true, true);
                ctx.QuadraticBezierTo(Ctrl(b2), b2, true, true);
            }
            g.Freeze();
            return g;
        }

        // ---------- Números ----------

        /// <summary>Paso a paso: una flecha suave de cada número al siguiente (por debajo de los números).</summary>
        public static void CounterLinks(DrawingContext dc, EditorModel m)
        {
            var list = m.Annotations.Where(a => a.Tool == Tool.Counter && !a.Hidden).OrderBy(a => a.Number).ToList();
            for (int k = 1; k < list.Count; k++)
            {
                var a = list[k - 1]; var b = list[k];
                double ra = CounterSize(a).Height / 2, rb = CounterSize(b).Height / 2;
                double dx = b.Start.X - a.Start.X, dy = b.Start.Y - a.Start.Y, d = Math.Sqrt(dx * dx + dy * dy);
                if (d <= ra + rb + 6) continue;
                double ux = dx / d, uy = dy / d;
                double gap = Math.Max(3, ra * 0.25), bend = Math.Min(d * 0.18, 60 * m.Scale);
                var mid = new Point((a.Start.X + b.Start.X) / 2 - uy * bend, (a.Start.Y + b.Start.Y) / 2 + ux * bend);
                Point Toward(Point from, Point to, double dist) { double vx = to.X - from.X, vy = to.Y - from.Y, l = Math.Max(0.001, Math.Sqrt(vx * vx + vy * vy)); return new Point(from.X + vx / l * dist, from.Y + vy / l * dist); }
                var p0 = Toward(a.Start, mid, ra + gap);
                var p1 = Toward(b.Start, mid, rb + gap);
                double w = Math.Max(2, CounterDiameter(a) * 0.07), head = w * 3.2;
                double tx = p1.X - mid.X, ty = p1.Y - mid.Y, tl = Math.Max(0.001, Math.Sqrt(tx * tx + ty * ty));
                tx /= tl; ty /= tl;
                var shaftEnd = new Point(p1.X - tx * head * 0.8, p1.Y - ty * head * 0.8);
                var lc = m.CounterLinkColor ?? a.Color;
                var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * Math.Max(0.05, Math.Min(1, m.CounterLinkOpacity))), lc.R, lc.G, lc.B));
                var g = new StreamGeometry();
                using (var c = g.Open()) { c.BeginFigure(p0, false, false); c.QuadraticBezierTo(mid, shaftEnd, true, true); }
                dc.DrawGeometry(null, new Pen(brush, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
                var h = new StreamGeometry();
                using (var c = h.Open())
                {
                    c.BeginFigure(p1, true, true);
                    c.LineTo(new Point(p1.X - tx * head - ty * head * 0.55, p1.Y - ty * head + tx * head * 0.55), true, true);
                    c.LineTo(new Point(p1.X - tx * head + ty * head * 0.55, p1.Y - ty * head - tx * head * 0.55), true, true);
                }
                dc.DrawGeometry(brush, null, h);
            }
        }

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
            var (img, srcKey) = m.PixelSource();            // con las imágenes agregadas o unidas
            var r = Rect.Intersect(a.Rect, new Rect(0, 0, img.PixelWidth, img.PixelHeight));
            if (r.IsEmpty || r.Width < 2 || r.Height < 2) return;
            var ir = new Int32Rect((int)Math.Floor(r.X), (int)Math.Floor(r.Y), (int)Math.Ceiling(r.Width), (int)Math.Ceiling(r.Height));
            ir = Imaging.Clamp(ir, img.PixelWidth, img.PixelHeight);
            var dest = new Rect(ir.X, ir.Y, ir.Width, ir.Height);
            if (a.BlurMode == BlurMode.Blackout) { dc.DrawRectangle(Brushes.Black, null, dest); return; }
            string key = $"{a.BlurMode}-{ir.X}-{ir.Y}-{ir.Width}-{ir.Height}-{(int)(a.Intensity * 100)}-{srcKey.GetHashCode()}";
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
