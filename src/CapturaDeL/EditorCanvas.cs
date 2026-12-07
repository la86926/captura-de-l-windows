using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CapturaDeL
{
    /// <summary>Muestra un Visual cualquiera como elemento de la interfaz.</summary>
    public class VisualHost : FrameworkElement
    {
        Visual child;
        public Visual Child
        {
            get => child;
            set
            {
                if (child != null) RemoveVisualChild(child);
                child = value;
                if (child != null) AddVisualChild(child);
            }
        }
        protected override int VisualChildrenCount => child == null ? 0 : 1;
        protected override Visual GetVisualChild(int index) => child;
    }

    /// <summary>Lienzo del editor: dibuja la escena y atiende el ratón y el texto.</summary>
    public class EditorCanvas : Canvas
    {
        readonly EditorModel m;
        readonly VisualHost sceneHost = new VisualHost { IsHitTestVisible = false };
        readonly VisualHost overlayHost = new VisualHost { IsHitTestVisible = false };
        readonly DrawingVisual overlay = new DrawingVisual();
        public double Zoom { get; private set; } = 1;     // DIP por píxel de la imagen
        public bool Fit = true;
        Vector offset;                                     // posición de la escena en la pantalla
        public event Action ViewChanged;
        public event Action SelectionChanged;

        // Arrastres
        Annotation draft;
        string drag;            // "draw","move","resize:xx","start","end","control","v:i","src","font","counter","rotate","crop:xx","pan"
        Point downScreen, downImg, lastImg;
        Vector srcGrab;
        /// <summary>¿Se está dibujando algo nuevo con el ratón? (Espacio lo mueve entonces).</summary>
        public bool IsDrawing => drag == "draw" && draft != null;                 // desde dónde se tomó el lugar ampliado de la lupa
        Point? eyedropScreen;           // dónde está el puntero con el cuentagotas
        BitmapSource eyedropImg;        // la captura tal como se ve, para la lupa del cuentagotas

        /// <summary>Lupa cuyo lugar ampliado (todo su círculo) está bajo el puntero.</summary>
        Annotation MagnifierSourceAt(Point p)
        {
            for (int i = m.Annotations.Count - 1; i >= 0; i--)
            {
                var a = m.Annotations[i];
                if (a.Tool != Tool.Magnifier || a.Hidden || a.Locked || !a.Control.HasValue) continue;
                double z = Math.Max(1.05, a.Zoom), pad = 4 / Zoom;
                var c = a.Control.Value;
                var r = new Rect(c.X - a.Rect.Width / z / 2 - pad, c.Y - a.Rect.Height / z / 2 - pad, a.Rect.Width / z + pad * 2, a.Rect.Height / z + pad * 2);
                if (EditorRender.MagnifierShape(a, r).FillContains(p)) return a;
            }
            return null;
        }
        Annotation orig;
        List<Annotation> moveOriginals;
        Rect origCrop;
        Vector origOffset;
        double rotateStartAngle;
        bool moved;
        bool cropWasFit;
        /// <summary>Guías inteligentes que se ven mientras se mueve algo (en coordenadas de la imagen).</summary>
        readonly List<(Point a, Point b)> guides = new List<(Point, Point)>();

        // Texto
        RichTextBox textBox;
        Border formatBar;
        Annotation editing;
        Guid? hiddenId;

        public bool IsEditingText => editing != null;

        public EditorCanvas(EditorModel model)
        {
            m = model;
            m.VisibleCenter = () => ToImage(new Point(ActualWidth / 2, ActualHeight / 2));
            Background = Brushes.Transparent;
            ClipToBounds = true;
            Focusable = true;
            FocusVisualStyle = null;
            overlayHost.Child = overlay;
            Children.Add(sceneHost);
            Children.Add(overlayHost);
            m.Changed += Redraw;
            // Imagen recién agregada (o unida): se abre su paleta con «Recortar imagen» resaltado.
            m.ImageAdded += id =>
            {
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(280) };
                t.Tick += (s, e) =>
                {
                    t.Stop();
                    var a = m.Annotations.FirstOrDefault(x => x.Id == id);
                    if (a != null && IsLoaded) { Redraw(); ShowPalette(a, true, null); }
                };
                t.Start();
            };
            Action formulaReady = () => Redraw();
            Loaded += (s, e) => { CapturaDeL.Formula.Ready -= formulaReady; CapturaDeL.Formula.Ready += formulaReady; };
            Unloaded += (s, e) => CapturaDeL.Formula.Ready -= formulaReady;
            SizeChanged += (s, e) => { if (Fit) FitToWindow(); else Redraw(); };
            Loaded += (s, e) => { FitToWindow(); Redraw(); };
            // Arrastrar una imagen (archivo o desde otra app) al lienzo la añade como capa.
            AllowDrop = true;
            DragOver += (s, e) => { e.Effects = DroppedImage(e.Data, false) != null ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
            Drop += (s, e) =>
            {
                var img = DroppedImage(e.Data, true);
                if (img == null || m.CropMode) return;
                CommitText();
                m.InsertImage(img);
                SelectionChanged?.Invoke();
                Redraw();
                e.Handled = true;
            };
            autoScroll = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            autoScroll.Tick += (s, e) => AutoScrollTick();
        }

        static readonly string[] ImageExts = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic" };

        /// <summary>Imagen que trae un arrastre; con load=false solo comprueba que haya una.</summary>
        static BitmapSource DroppedImage(IDataObject d, bool load)
        {
            try
            {
                if (d.GetDataPresent(DataFormats.FileDrop) && d.GetData(DataFormats.FileDrop) is string[] files)
                {
                    foreach (var f in files)
                    {
                        if (!ImageExts.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant())) continue;
                        if (!load) return BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[4], 4);
                        var img = Imaging.Load(f);
                        if (img != null) return img;
                    }
                }
                if (d.GetDataPresent(DataFormats.Bitmap))
                {
                    if (!load) return BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[4], 4);
                    if (d.GetData(DataFormats.Bitmap) is BitmapSource b) return b;
                }
            }
            catch { }
            return null;
        }

        /// <summary>Menú de una capa (panel de Capas): el mismo que el de la paleta del clic derecho.</summary>
        public ContextMenu LayerMenu(Annotation a, bool fromCanvas)
        {
            var menu = new ContextMenu();
            void Item(string title, Action act)
            {
                var it = new MenuItem { Header = title };
                it.Click += (s, e) => { act(); SelectionChanged?.Invoke(); Redraw(); };
                menu.Items.Add(it);
            }
            void Sel() { if (!m.IsSelected(a.Id)) m.SelectOnly(a.Id); }
            if (fromCanvas) Item("Duplicar", () => { Sel(); m.Duplicate(); });
            Item("Traer al frente", () => { Sel(); m.BringToFront(a.Id); });
            Item("Enviar al fondo", () => { Sel(); m.SendToBack(a.Id); });
            menu.Items.Add(new Separator());
            // Sombra: sin sombra, suave, normal (la de siempre) o fuerte.
            if (ToolInfo.HasShadow(a.Tool))
            {
                var sh = new MenuItem { Header = "Sombra" };
                foreach (var (t, v) in new[] { ("Sin sombra", 0.0), ("Suave", 0.5), ("Normal", 1.0), ("Fuerte", 1.6) })
                {
                    var it = new MenuItem { Header = t, IsCheckable = true, IsChecked = Math.Abs(a.Shadow - v) < 0.01 };
                    double vv = v;
                    it.Click += (s, e) => { Sel(); m.SetShadow(vv, true); SelectionChanged?.Invoke(); Redraw(); };
                    sh.Items.Add(it);
                }
                menu.Items.Add(sh);
                menu.Items.Add(new Separator());
            }
            Item("Copiar estilo", () => { Sel(); m.CopyStyle(); });
            if (m.CopiedStyle != null) Item("Pegar estilo", () => { Sel(); m.PasteStyle(); });
            menu.Items.Add(new Separator());
            if (m.CanGroup && m.IsSelected(a.Id)) Item("Agrupar", () => m.GroupSelection());
            if (a.GroupId != null) Item("Desagrupar", () => { Sel(); m.UngroupSelection(); });
            Item(a.Locked ? "Desbloquear" : "Bloquear", () => m.ToggleLock(a.Id));
            menu.Items.Add(new Separator());
            if (!fromCanvas) Item(a.Hidden ? "Mostrar" : "Ocultar", () => m.ToggleHidden(a.Id));
            Item("Eliminar", () => { if (m.IsSelected(a.Id)) m.DeleteSelected(); else m.Delete(a.Id); });
            return menu;
        }

        // ---------- Vista ----------

        double DpiScale => Win.Scale(this);

        /// <summary>Al recortar se deja aire alrededor, para poder jalar los tiradores hacia afuera y agregar espacio.</summary>
        double Room => m.CropMode ? 1.45 : 1;

        double FitZoom()
        {
            var L = m.Layout();
            double aw = Math.Max(50, ActualWidth - 48), ah = Math.Max(50, ActualHeight - 48);
            return Math.Min(Math.Min(aw / (L.Size.Width * Room), ah / (L.Size.Height * Room)), 1.0 / DpiScale);
        }

        public void FitToWindow()
        {
            Fit = true;
            Zoom = FitZoom();
            Center();
            Redraw();
            ViewChanged?.Invoke();
        }

        void Center()
        {
            var L = m.Layout();
            offset = new Vector((ActualWidth - L.Size.Width * Zoom) / 2, (ActualHeight - L.Size.Height * Zoom) / 2);
        }

        /// <summary>Zoom real (1 = 100 %: un píxel de la imagen por píxel de la pantalla).</summary>
        public double RealZoom => Zoom * DpiScale;

        public void SetRealZoom(double z, Point? around = null)
        {
            z = Math.Max(0.05, Math.Min(8, z));
            var p = around ?? new Point(ActualWidth / 2, ActualHeight / 2);
            var img = ToScene(p);
            Zoom = z / DpiScale;
            Fit = false;
            offset = new Vector(p.X - img.X * Zoom, p.Y - img.Y * Zoom);
            ClampOffset();
            Redraw();
            ViewChanged?.Invoke();
        }

        void ClampOffset()
        {
            var L = m.Layout();
            double w = L.Size.Width * Zoom, h = L.Size.Height * Zoom;
            if (m.CropMode)
            {
                // Al recortar se puede desplazar hasta donde llegue el espacio agregado (y un poco más).
                var d = m.CropDraft; var f = m.FullRect;
                double ex = Math.Max(0, Math.Max(f.X - d.X, d.Right - f.Right)) * Zoom + ActualWidth * 0.35;
                double ey = Math.Max(0, Math.Max(f.Y - d.Y, d.Bottom - f.Bottom)) * Zoom + ActualHeight * 0.35;
                double cx = (ActualWidth - w) / 2, cy = (ActualHeight - h) / 2;
                double mx = Math.Max(0, (w - ActualWidth) / 2 + 24) + ex, my = Math.Max(0, (h - ActualHeight) / 2 + 24) + ey;
                offset.X = Math.Max(cx - mx, Math.Min(cx + mx, offset.X));
                offset.Y = Math.Max(cy - my, Math.Min(cy + my, offset.Y));
                return;
            }
            if (w <= ActualWidth) offset.X = (ActualWidth - w) / 2;
            else offset.X = Math.Max(ActualWidth - w - 24, Math.Min(24, offset.X));
            if (h <= ActualHeight) offset.Y = (ActualHeight - h) / 2;
            else offset.Y = Math.Max(ActualHeight - h - 24, Math.Min(24, offset.Y));
        }

        /// <summary>¿El puntero está sobre la imagen (con su fondo)? Fuera de ella va el cursor normal.</summary>
        bool InEditArea(Point p)
        {
            var L = m.Layout();
            var r = new Rect(offset.X, offset.Y, L.Size.Width * Zoom, L.Size.Height * Zoom);
            r.Inflate(4, 4);
            return r.Contains(p);
        }

        Point ToScene(Point screen) => new Point((screen.X - offset.X) / Zoom, (screen.Y - offset.Y) / Zoom);
        public Point ToImage(Point screen) { var L = m.Layout(); var s = ToScene(screen); return new Point(s.X - L.Origin.X, s.Y - L.Origin.Y); }
        public Point ToScreen(Point img) { var L = m.Layout(); return new Point((img.X + L.Origin.X) * Zoom + offset.X, (img.Y + L.Origin.Y) * Zoom + offset.Y); }
        Rect ScreenRect(Rect r) => new Rect(ToScreen(r.TopLeft), ToScreen(r.BottomRight));

        // ---------- Dibujo ----------

        public void Redraw()
        {
            if (ActualWidth <= 0) return;
            if (Fit && drag == null && !m.CropMode)
            {
                Zoom = FitZoom();
                Center();
            }
            else if (Fit && drag == null && m.CropMode && !cropWasFit)
            {
                Zoom = FitZoom();
                Center();
            }
            else if (drag == null) ClampOffset();
            cropWasFit = m.CropMode && Fit;
            var scene = EditorRender.Scene(m, draft, hiddenId, false);
            var tg = new TransformGroup();
            tg.Children.Add(new ScaleTransform(Zoom, Zoom));
            tg.Children.Add(new TranslateTransform(offset.X, offset.Y));
            scene.Transform = tg;
            var lay = m.Layout();
            var holder = new ContainerVisual();
            // Sombra suave del lienzo para separarlo del fondo gris.
            var frame = new DrawingVisual();
            using (var dc = frame.RenderOpen())
            {
                var r = new Rect(offset.X, offset.Y, lay.Size.Width * Zoom, lay.Size.Height * Zoom);
                dc.DrawRectangle(Brushes.White, new Pen(Theme.Brush(0x000000, 22), 1), r);
            }
            frame.Effect = UI.Shadow(18, 0.12, 2);
            holder.Children.Add(frame);
            holder.Children.Add(scene);
            RenderOptions.SetBitmapScalingMode(holder, BitmapScalingMode.HighQuality);
            sceneHost.Child = holder;
            DrawOverlay();
            if (editing != null) PositionTextBox();
        }

        static readonly Pen SelPen = new Pen(Theme.Accent, 1.2) { DashStyle = new DashStyle(new double[] { 4, 3 }, 0) };
        static readonly Pen HandlePen = new Pen(Theme.Accent, 1.5);
        static readonly Brush GuideBrush = new SolidColorBrush(Color.FromRgb(255, 84, 153));

        bool SingleSelection => m.SelectionIds.Count == 1;

        /// <summary>Lupa del cuentagotas: los píxeles alrededor del puntero, el del centro marcado, y su código.</summary>
        void DrawEyedropLoupe(DrawingContext dc)
        {
            if (!(m.Eyedropping || m.Tool == Tool.Eyedropper) || eyedropScreen == null || !InEditArea(eyedropScreen.Value)) return;
            eyedropImg ??= m.Export();
            var img = eyedropImg;
            var vp = eyedropScreen.Value;
            var pi = ToImage(vp);
            var L = m.Layout();
            int px = (int)Math.Floor(pi.X + L.Origin.X), py = (int)Math.Floor(pi.Y + L.Origin.Y);
            const int n = 11; const double cell = 11, side = n * cell;
            var c = new Point(vp.X + side / 2 + 26, vp.Y - side / 2 - 26);
            if (c.X + side / 2 > ActualWidth - 8) c.X = vp.X - side / 2 - 26;
            if (c.Y - side / 2 < 8) c.Y = vp.Y + side / 2 + 26;
            var box = new Rect(c.X - side / 2, c.Y - side / 2, side, side);
            var circle = new EllipseGeometry(box);
            dc.DrawEllipse(Brushes.White, new Pen(Theme.Brush(0x000000, 40), 1), c, side / 2 + 3, side / 2 + 3);
            dc.PushClip(circle);
            dc.DrawRectangle(Theme.Brush(0xD9D9D9), null, box);
            int half = n / 2;
            var src = new Int32Rect(px - half, py - half, n, n);
            int x0 = Math.Max(0, src.X), y0 = Math.Max(0, src.Y);
            int x1 = Math.Min(img.PixelWidth, src.X + n), y1 = Math.Min(img.PixelHeight, src.Y + n);
            if (x1 > x0 && y1 > y0)
            {
                var piece = new CroppedBitmap(img, new Int32Rect(x0, y0, x1 - x0, y1 - y0));
                var dst = new Rect(box.X + (x0 - src.X) * cell, box.Y + (y0 - src.Y) * cell, (x1 - x0) * cell, (y1 - y0) * cell);
                var dg = new DrawingGroup();
                RenderOptions.SetBitmapScalingMode(dg, BitmapScalingMode.NearestNeighbor);
                using (var g = dg.Open()) g.DrawImage(piece, dst);
                dc.DrawDrawing(dg);
            }
            var grid = new Pen(Theme.Brush(0x000000, 20), 0.5);
            for (int k = 1; k < n; k++)
            {
                dc.DrawLine(grid, new Point(box.X + k * cell, box.Y), new Point(box.X + k * cell, box.Bottom));
                dc.DrawLine(grid, new Point(box.X, box.Y + k * cell), new Point(box.Right, box.Y + k * cell));
            }
            var mid = new Rect(box.X + half * cell - 1, box.Y + half * cell - 1, cell + 2, cell + 2);
            dc.DrawRectangle(null, new Pen(Theme.Brush(0x000000, 200), 2.5), mid);
            dc.DrawRectangle(null, new Pen(Brushes.White, 1.2), mid);
            dc.Pop();
            dc.DrawEllipse(null, new Pen(Brushes.White, 3), c, side / 2, side / 2);
            // El código del color, debajo.
            if (px >= 0 && py >= 0 && px < img.PixelWidth && py < img.PixelHeight)
            {
                var bytes = new byte[4];
                new FormatConvertedBitmap(new CroppedBitmap(img, new Int32Rect(px, py, 1, 1)), PixelFormats.Bgra32, null, 0).CopyPixels(bytes, 4, 0);
                string hex = $"#{bytes[2]:X2}{bytes[1]:X2}{bytes[0]:X2}";
                var ft = new FormattedText(hex, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Theme.FontMono, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 12, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                var pill = new Rect(c.X - ft.Width / 2 - 9, box.Bottom + 7, ft.Width + 18, ft.Height + 7);
                dc.DrawRoundedRectangle(Theme.Brush(0x000000, 200), null, pill, pill.Height / 2, pill.Height / 2);
                dc.DrawText(ft, new Point(pill.X + 9, pill.Y + 3.5));
            }
        }

        void DrawOverlay()
        {
            using var dc = overlay.RenderOpen();
            DrawEyedropLoupe(dc);
            if (m.CropMode)
            {
                var r = m.CropDraft;
                var sr = ScreenRect(r);
                var img = ScreenRect(m.FullRect); img.Inflate(0.5, 0.5);
                if (!img.Contains(sr))
                {
                    // Espacio que se agregará: en blanco, con un borde discontinuo.
                    var extra = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(sr), new RectangleGeometry(Rect.Intersect(sr, img)));
                    dc.DrawGeometry(Brushes.White, null, extra);
                    dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(13, Theme.AccentColor.R, Theme.AccentColor.G, Theme.AccentColor.B)), null, extra);
                    var inner = sr; inner.Inflate(-0.75, -0.75);
                    dc.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(204, Theme.AccentColor.R, Theme.AccentColor.G, Theme.AccentColor.B)), 1.5) { DashStyle = new DashStyle(new double[] { 4, 2.7 }, 0) }, inner);
                }
                foreach (var p in BoxHandles(r).Values) DrawHandle(dc, ToScreen(p), true);
                Label(dc, $"{(int)r.Width} × {(int)r.Height}", new Point(sr.X, Math.Max(4, sr.Y - 26)));
                return;
            }
            DrawGuides(dc);
            var ids = m.SelectionIds;
            if (ids.Count > 1)
            {
                // Varios elegidos: un marco por cada uno y otro alrededor de todos.
                Rect? all = null;
                foreach (var id in ids)
                {
                    var a = m.Annotations.FirstOrDefault(x => x.Id == id);
                    if (a == null || a.Hidden) continue;
                    var r = ScreenRect(SnapBox(a)); r.Inflate(3, 3);
                    all = all.HasValue ? Rect.Union(all.Value, r) : r;
                    dc.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(178, Theme.AccentColor.R, Theme.AccentColor.G, Theme.AccentColor.B)), 1) { DashStyle = new DashStyle(new double[] { 4, 3 }, 0) }, r);
                    if (a.Locked) LockBadge(dc, r.TopRight);
                }
                if (all.HasValue) { var u = all.Value; u.Inflate(5, 5); dc.DrawRoundedRectangle(null, new Pen(Theme.Accent, 1.5), u, 6, 6); }
                return;
            }
            var s = m.Selected;
            if (s == null || editing != null || s.Hidden) return;
            if (s.Locked)
            {
                var r = ScreenRect(SnapBox(s)); r.Inflate(3, 3);
                dc.DrawRectangle(null, new Pen(Theme.Brush(0x8E8E93), 1) { DashStyle = new DashStyle(new double[] { 4, 3 }, 0) }, r);
                LockBadge(dc, r.TopRight);
                return;
            }
            var box = s.FrameBox;
            if (!(s.Tool is Tool.Arrow or Tool.Line))
            {
                var pts = new[] { box.TopLeft, box.TopRight, box.BottomRight, box.BottomLeft }.Select(p => ToScreen(s.ToWorld(p))).ToArray();
                var g = new StreamGeometry();
                using (var c = g.Open()) { c.BeginFigure(pts[0], false, true); c.PolyLineTo(pts.Skip(1).ToList(), true, false); }
                dc.DrawGeometry(null, SelPen, g);
            }
            if (m.ImageCropId == s.Id)
            {
                // Recortando: marcas negras de recorte (como en Word) en las esquinas y en el medio de cada lado.
                DrawCropMarks(dc, s);
                return;
            }
            foreach (var h in Handles(s))
            {
                if (h.Key.StartsWith("lg:")) { DrawGhostDot(dc, ToScreen(h.Value)); continue; }
                if (h.Key == "lmid" || h.Key.StartsWith("lp:") || h.Key == "tip") { DrawGreenDot(dc, ToScreen(h.Value)); continue; }
                bool round = h.Key is "start" or "end" || h.Key.StartsWith("v:");
                Color? fill = h.Key == "control" ? Theme.Hex(0xFF9F6E) : h.Key == "src" ? Theme.AccentColor : (Color?)null;
                DrawHandle(dc, ToScreen(h.Value), !round && h.Key != "src", fill);
            }
            var k = Knob(s);
            if (k.HasValue)
            {
                var kb = ToScreen(k.Value.b); var kk = ToScreen(k.Value.k);
                dc.DrawLine(new Pen(Theme.Accent, 1), kb, kk);
                dc.DrawEllipse(Brushes.White, HandlePen, kk, 7, 7);
                dc.DrawEllipse(Theme.Accent, null, kk, 2.5, 2.5);
                if (drag == "rotate") Label(dc, $"{Math.Round(NormalizeAngle(s.Rotation), 1)}°", new Point(kk.X + 14, kk.Y - 12));
            }
        }

        void DrawGuides(DrawingContext dc)
        {
            if (guides.Count == 0) return;
            var pen = new Pen(GuideBrush, 1);
            foreach (var (a, b) in guides)
            {
                var p = ToScreen(a); var q = ToScreen(b);
                p = new Point(Math.Round(p.X) + 0.5, Math.Round(p.Y) + 0.5); q = new Point(Math.Round(q.X) + 0.5, Math.Round(q.Y) + 0.5);
                dc.DrawLine(pen, p, q);
                dc.DrawEllipse(GuideBrush, null, p, 2, 2);
                dc.DrawEllipse(GuideBrush, null, q, 2, 2);
            }
        }

        /// <summary>Candado pequeño en la esquina de un elemento bloqueado.</summary>
        void LockBadge(DrawingContext dc, Point c)
        {
            dc.DrawEllipse(Brushes.White, new Pen(Theme.Brush(0x000000, 40), 1), c, 9, 9);
            var ic = Icons.Geo("lockFill");
            if (ic != null)
            {
                dc.PushTransform(new MatrixTransform(0.5, 0, 0, 0.5, c.X - 6, c.Y - 6));
                dc.DrawGeometry(Theme.Brush(0x8E8E93), null, ic);
                dc.Pop();
            }
        }

        void Label(DrawingContext dc, string t, Point p)
        {
            var ft = new FormattedText(t, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11.5, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawRoundedRectangle(Theme.Brush(0x000000, 180), null, new Rect(p.X, p.Y, ft.Width + 12, ft.Height + 6), 6, 6);
            dc.DrawText(ft, new Point(p.X + 6, p.Y + 3));
        }

        static readonly Brush LineGreen = Theme.Brush(0x34C759);

        /// <summary>Punto verde de la línea (se jala para curvarla; doble clic la endereza ahí).</summary>
        static void DrawGreenDot(DrawingContext dc, Point p)
        {
            dc.DrawEllipse(Theme.Brush(0x000000, 50), null, new Point(p.X, p.Y + 0.8), 7.2, 7.2);
            dc.DrawEllipse(LineGreen, new Pen(Brushes.White, 2), p, 6, 6);
        }

        /// <summary>Puntito «+» entre dos puntos de la línea: jalándolo nace otro punto verde.</summary>
        static void DrawGhostDot(DrawingContext dc, Point p)
        {
            var pen = new Pen(Theme.Brush(0x34C759, 190), 1.2);
            dc.DrawEllipse(Theme.Brush(0xFFFFFF, 230), pen, p, 5, 5);
            var plus = new Pen(Theme.Brush(0x34C759, 220), 1.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawLine(plus, new Point(p.X - 2.5, p.Y), new Point(p.X + 2.5, p.Y));
            dc.DrawLine(plus, new Point(p.X, p.Y - 2.5), new Point(p.X, p.Y + 2.5));
        }

        static void DrawHandle(DrawingContext dc, Point p, bool square, Color? fill = null)
        {
            var b = fill.HasValue ? new SolidColorBrush(fill.Value) : Brushes.White;
            if (square) dc.DrawRoundedRectangle(b, HandlePen, new Rect(p.X - 4.5, p.Y - 4.5, 9, 9), 2, 2);
            else dc.DrawEllipse(b, HandlePen, p, 5.5, 5.5);
        }

        static Dictionary<string, Point> BoxHandles(Rect r) => new Dictionary<string, Point>
        {
            ["lt"] = r.TopLeft, ["rt"] = r.TopRight, ["lb"] = r.BottomLeft, ["rb"] = r.BottomRight,
            ["t"] = new Point(r.X + r.Width / 2, r.Y), ["b"] = new Point(r.X + r.Width / 2, r.Bottom),
            ["l"] = new Point(r.X, r.Y + r.Height / 2), ["r"] = new Point(r.Right, r.Y + r.Height / 2),
        };

        /// <summary>Tiradores del elemento (ya girados, en coordenadas de la imagen).</summary>
        List<KeyValuePair<string, Point>> Handles(Annotation a)
        {
            var o = new List<KeyValuePair<string, Point>>();
            void Add(string k, Point p) => o.Add(new KeyValuePair<string, Point>(k, a.ToWorld(p)));
            switch (a.Tool)
            {
                case Tool.Line:
                    // Extremos; puntos verdes (lp:i); si no hay ninguno, uno en el medio (lmid);
                    // y los puntitos «+» entre puntos para agregar otro (lg:k).
                    Add("start", a.Start); Add("end", a.End);
                    if (a.Points.Count == 0) Add("lmid", new Point((a.Start.X + a.End.X) / 2, (a.Start.Y + a.End.Y) / 2));
                    else
                    {
                        for (int i = 0; i < a.Points.Count; i++) Add("lp:" + i, a.Points[i]);
                        var gh = LineCurve.Ghosts(a);
                        for (int i = 0; i < gh.Count; i++) Add("lg:" + i, gh[i]);
                    }
                    break;
                case Tool.Arrow:
                    Add("start", a.Start); Add("end", a.End);
                    if (a.IsCurved) Add("control", a.CurveMid);
                    break;
                case Tool.Text:
                case Tool.Formula:
                    {
                        var b = a.Bounds(); Add("font", b.BottomRight);
                        // Globo: la punta de su colita es un punto verde que se mueve.
                        if (a.Tool == Tool.Text && a.TextStyle == TextStyle.Bubble && a.Control.HasValue) Add("tip", a.Control.Value);
                        break;
                    }
                case Tool.Stamp:
                    { var b = a.Bounds(); Add("stampSize", b.BottomRight); break; }
                case Tool.Counter:
                    { double r = EditorRender.CounterDiameter(a) / 2 * 0.7071; Add("counter", new Point(a.Start.X + r, a.Start.Y + r)); break; }
                case Tool.Pencil:
                case Tool.Highlighter:
                    foreach (var kv in BoxHandles(a.PointsBounds)) Add("resize:" + kv.Key, kv.Value);
                    break;
                case Tool.Polygon:
                case Tool.Star:
                    { var v = a.PolygonVertices; for (int i = 0; i < v.Count; i++) Add("v:" + i, v[i]); break; }
                case Tool.Magnifier:
                    foreach (var kv in BoxHandles(a.Rect).Where(kv => kv.Key.Length == 2)) Add("resize:" + kv.Key, kv.Value);
                    if (a.Control.HasValue) o.Add(new KeyValuePair<string, Point>("src", a.Control.Value));
                    break;
                default:
                    foreach (var kv in BoxHandles(a.Rect)) Add("resize:" + kv.Key, kv.Value);
                    break;
            }
            return o;
        }

        /// <summary>Marcas de recorte: en las esquinas una «L» y en los lados una rayita, negras y gruesas con borde blanco.</summary>
        void DrawCropMarks(DrawingContext dc, Annotation a)
        {
            var b = a.FrameBox;
            double L = 16 / Zoom, half = 10 / Zoom;
            var segs = new List<(Point, Point)>();
            foreach (var kv in BoxHandles(b))
            {
                var p = kv.Value; string k = kv.Key;
                double sx = k.Contains('l') ? 1 : -1, sy = k.Contains('t') ? 1 : -1;
                if (k.Length == 2)
                {
                    segs.Add((p, new Point(p.X + sx * L, p.Y)));
                    segs.Add((p, new Point(p.X, p.Y + sy * L)));
                }
                else if (k == "l" || k == "r") segs.Add((new Point(p.X, p.Y - half), new Point(p.X, p.Y + half)));
                else segs.Add((new Point(p.X - half, p.Y), new Point(p.X + half, p.Y)));
            }
            foreach (var (w, br) in new[] { (7.0, (Brush)Brushes.White), (4.0, (Brush)Brushes.Black) })
            {
                var pen = new Pen(br, w) { StartLineCap = PenLineCap.Square, EndLineCap = PenLineCap.Square };
                foreach (var (p, q) in segs) dc.DrawLine(pen, ToScreen(a.ToWorld(p)), ToScreen(a.ToWorld(q)));
            }
        }

        /// <summary>Perilla de giro: arriba del elemento, a 30 puntos.</summary>
        (Point b, Point k)? Knob(Annotation a)
        {
            if (!a.CanRotate || a.Tool == Tool.Counter || m.ImageCropId == a.Id) return null;
            var box = a.FrameBox;
            var b = new Point(box.X + box.Width / 2, box.Y);
            var k = new Point(box.X + box.Width / 2, box.Y - 30 / Zoom);
            return (a.ToWorld(b), a.ToWorld(k));
        }

        static double NormalizeAngle(double a)
        {
            a %= 360;
            if (a > 180) a -= 360;
            if (a <= -180) a += 360;
            return a;
        }

        // ---------- Guías inteligentes ----------

        /// <summary>Caja visible de un elemento (sin el margen extra para tocarlo), ya girada.</summary>
        Rect SnapBox(Annotation a)
        {
            Rect b = a.Tool switch
            {
                Tool.Arrow or Tool.Line => (a.IsCurved || a.IsBentLine()) ? a.Bounds() : a.Rect,
                Tool.Pencil or Tool.Highlighter => a.PointsBounds,
                Tool.Polygon or Tool.Star => a.PolygonBounds,
                Tool.Text or Tool.Counter => a.Bounds(),
                _ => a.Rect,
            };
            if (!a.IsRotated) return b;
            var c0 = a.ToWorld(b.TopLeft); var r = new Rect(c0, c0);
            r.Union(a.ToWorld(b.TopRight)); r.Union(a.ToWorld(b.BottomLeft)); r.Union(a.ToWorld(b.BottomRight));
            return r;
        }

        /// <summary>Ajusta el desplazamiento para que bordes o centros coincidan con otros elementos o con la captura
        /// (Ctrl al arrastrar: sin guías).</summary>
        Vector Snapped(List<Annotation> originals, double dx, double dy)
        {
            guides.Clear();
            if (originals.Count == 0 || (Keyboard.Modifiers & ModifierKeys.Control) != 0 || !Settings.Current.SmartGuides) return new Vector(dx, dy);
            var moving = new HashSet<Guid>(originals.Select(a => a.Id));
            var baseBox = SnapBox(originals[0]);
            foreach (var o in originals.Skip(1)) baseBox.Union(SnapBox(o));
            double thr = 7 / Zoom;
            var targets = new List<Rect> { m.FullRect };
            foreach (var a in m.Annotations) if (!moving.Contains(a.Id) && !a.Hidden) targets.Add(SnapBox(a));
            (double d, double v, Rect r)? Best(double[] own, IEnumerable<(double, Rect)> cand)
            {
                (double d, double v, Rect r)? o = null;
                foreach (var x in own)
                    foreach (var (v, r) in cand)
                        if (Math.Abs(v - x) <= thr && Math.Abs(v - x) < Math.Abs(o?.d ?? double.MaxValue)) o = (v - x, v, r);
                return o;
            }
            var B = baseBox; B.Offset(dx, dy);
            var xs = targets.SelectMany(r => new[] { (r.Left, r), (r.X + r.Width / 2, r), (r.Right, r) }).ToList();
            var ys = targets.SelectMany(r => new[] { (r.Top, r), (r.Y + r.Height / 2, r), (r.Bottom, r) }).ToList();
            var bx = Best(new[] { B.Left, B.X + B.Width / 2, B.Right }, xs);
            var by = Best(new[] { B.Top, B.Y + B.Height / 2, B.Bottom }, ys);
            double fx = dx + (bx?.d ?? 0), fy = dy + (by?.d ?? 0);
            B = baseBox; B.Offset(fx, fy);
            if (bx.HasValue) { var r = bx.Value.r; guides.Add((new Point(bx.Value.v, Math.Min(B.Top, r.Top)), new Point(bx.Value.v, Math.Max(B.Bottom, r.Bottom)))); }
            if (by.HasValue) { var r = by.Value.r; guides.Add((new Point(Math.Min(B.Left, r.Left), by.Value.v), new Point(Math.Max(B.Right, r.Right), by.Value.v))); }
            return new Vector(fx, fy);
        }

        // ---------- Ratón ----------

        string HandleAtScreen(Point p)
        {
            const double tol = 8;
            if (m.CropMode)
            {
                foreach (var kv in BoxHandles(m.CropDraft)) if ((ToScreen(kv.Value) - p).Length <= tol) return "crop:" + kv.Key;
                if (ScreenRect(m.CropDraft).Contains(p)) return "crop:move";
                return "crop:new";
            }
            var s = m.Selected;
            if (s == null || s.Locked || s.Hidden || !SingleSelection) return null;
            var k = Knob(s);
            if (k.HasValue && (ToScreen(k.Value.k) - p).Length <= tol + 2) return "rotate";
            // El más cercano (los puntitos «+» de la línea quedan junto a los puntos verdes).
            string best = null; double bestD = double.MaxValue;
            foreach (var h in Handles(s))
            {
                bool ghost = h.Key.StartsWith("lg:");
                double d = (ToScreen(h.Value) - p).Length;
                if (d > (ghost ? tol - 1 : tol)) continue;
                if (ghost) d += 3;
                if (d < bestD) { bestD = d; best = h.Key; }
            }
            return best;
        }

        /// <summary>
        /// Con una herramienta de dibujo, las imágenes (la captura, las unidas o agregadas) son el fondo:
        /// un clic sobre ellas dibuja, no las mueve. Se mueven con Mover (V).
        /// </summary>
        bool ImagesAreBackground => m.Tool != Tool.Select && m.Tool != Tool.Image;

        Annotation HitTest(Point img, bool includeLocked = false, bool forTool = false)
        {
            double tol = 6 / Zoom;
            bool skipImages = forTool && ImagesAreBackground;
            for (int i = m.Annotations.Count - 1; i >= 0; i--)
            {
                var a = m.Annotations[i];
                if (a.Hidden || (a.Locked && !includeLocked)) continue;
                if (skipImages && a.Tool == Tool.Image) continue;
                if (a.Hits(img, tol, true)) return a;
            }
            return null;
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            var p = e.GetPosition(this);
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                SetRealZoom(RealZoom * (e.Delta > 0 ? 1.12 : 1 / 1.12), p);
            }
            else if (m.CropMode)
            {
                // Al recortar: la rueda desplaza el lienzo y, si se está jalando un tirador, este sigue al puntero.
                bool sh = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
                PanCrop(sh ? e.Delta * 0.5 : 0, sh ? 0 : e.Delta * 0.5);
            }
            else if (!Fit)
            {
                if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) offset.X += e.Delta * 0.5; else offset.Y += e.Delta * 0.5;
                ClampOffset();
                Redraw();
            }
            e.Handled = true;
        }

        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            Focus();
            var p = e.GetPosition(this);
            downScreen = p;
            downImg = ToImage(p);
            lastImg = downImg;
            moved = false;
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            if (e.ChangedButton == MouseButton.Middle || (e.ChangedButton == MouseButton.Left && Keyboard.IsKeyDown(Key.Space)))
            {
                drag = "pan"; origOffset = offset; CaptureMouse(); return;
            }
            if (e.ChangedButton == MouseButton.Right)
            {
                // Clic derecho sobre un elemento: paleta con colores, opciones y acciones.
                if (m.CropMode) return;
                if (editing != null) { CommitText(); }
                var hitR = HitTest(downImg, true);
                if (hitR == null) return;
                if (!m.IsSelected(hitR.Id)) m.SelectOnly(hitR.Id); else m.SetSelection(hitR.Id, m.SelectionIds);
                SelectionChanged?.Invoke();
                Redraw();
                ShowPalette(hitR, true, PointToScreen(p));
                e.Handled = true;
                return;
            }
            if (e.ChangedButton != MouseButton.Left) return;
            m.CropHintId = null;
            if (editing != null) { CommitText(); return; }
            // Cuentagotas (herramienta): este clic toma el color y lo muestra con su código.
            if (m.Tool == Tool.Eyedropper && !m.Eyedropping)
            {
                m.Eyedrop(downImg);
                Redraw();
                return;
            }
            // Cuentagotas: este clic toma el color.
            if (m.Eyedropping)
            {
                m.SampleColor(downImg);
                Cursor = Cursors.Arrow;
                SelectionChanged?.Invoke();
                Redraw();
                return;
            }
            m.RemoveEmptyFormulas();

            if (m.CropMode)
            {
                var h = HandleAtScreen(p);
                drag = h; origCrop = m.CropDraft; m.FrozenExtent = m.CanvasExtent; CaptureMouse();
                return;
            }

            // Doble clic en un texto: editarlo.
            if (e.ClickCount == 2)
            {
                var hitText = HitTest(downImg, false, true);
                if (hitText != null && hitText.Tool == Tool.Text)
                {
                    // Editar un texto deja activa Mover (V): al terminar no se crean textos nuevos.
                    if (m.Tool != Tool.Select) { m.Tool = Tool.Select; SelectionChanged?.Invoke(); }
                    BeginTextEdit(hitText, false, p);
                    return;
                }
                if (hitText != null && hitText.Tool == Tool.Formula) { EditFormula(hitText, false); return; }
                // Doble clic en una imagen: recortarla (sus tiradores recortan).
                if (hitText != null && hitText.Tool == Tool.Image) { m.BeginImageCrop(hitText.Id); SelectionChanged?.Invoke(); Redraw(); return; }
            }

            var handle = ctrl ? null : HandleAtScreen(p);
            if (handle == "src" && m.Selected?.Control != null) srcGrab = m.Selected.Control.Value - downImg;
            // El lugar que amplía la lupa se toma desde cualquier parte de su círculo.
            if (handle == null && !ctrl && MagnifierSourceAt(downImg) is Annotation srcMag)
            {
                m.SelectOnly(srcMag.Id);
                srcGrab = srcMag.Control.Value - downImg;
                m.PushUndo();
                orig = srcMag.Clone();
                drag = "src";
                m.FrozenExtent = m.CanvasExtent;
                Cursor = Cursors.Hand;
                CaptureMouse();
                SelectionChanged?.Invoke();
                Redraw();
                return;
            }
            // Doble clic en un punto verde de la línea: vuelve a la recta (o se quita si ya estaba recto).
            if (handle != null && handle.StartsWith("lp:") && e.ClickCount == 2 && m.Selected != null)
            {
                m.StraightenLinePoint(m.Selected.Id, int.Parse(handle.Substring(3)));
                Redraw();
                return;
            }
            if (handle != null)
            {
                var s = m.Selected;
                m.PushUndo();
                orig = s.Clone();
                drag = handle;
                if (handle == "rotate")
                {
                    var c = ToScreen(s.Pivot);
                    rotateStartAngle = Math.Atan2(p.Y - c.Y, p.X - c.X) * 180 / Math.PI;
                }
                m.FrozenExtent = m.CanvasExtent;
                CaptureMouse();
                return;
            }

            // Recortando una imagen: un clic fuera de ella termina el recorte.
            if (m.ImageCropId != null && HitTest(downImg)?.Id != m.ImageCropId) { m.ImageCropId = null; m.Notify(); }
            // Un clic dentro de un elemento lo elige con cualquier herramienta (las imágenes, solo con Mover).
            var hit = HitTest(downImg, false, true);
            if (hit != null)
            {
                if (ctrl) { m.ToggleInSelection(hit.Id); SelectionChanged?.Invoke(); Redraw(); return; }
                if (m.IsSelected(hit.Id)) m.SetSelection(hit.Id, m.SelectionIds);   // sigue la selección de varios
                else m.SelectOnly(hit.Id);                                           // con su grupo
                m.PushUndo();
                if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0) { m.DiscardUndo(); m.DuplicateSelected(0); }
                var ids = new HashSet<Guid>(m.SelectionIds);
                moveOriginals = m.Annotations.Where(a => ids.Contains(a.Id) && !a.Locked).Select(a => a.Clone()).ToList();
                drag = "move";
                m.FrozenExtent = m.CanvasExtent;
                CaptureMouse();
                SelectionChanged?.Invoke();
                Redraw();
                return;
            }
            if (ctrl) return;      // Ctrl + clic en un lugar vacío no cambia la selección

            if (m.Tool == Tool.Select)
            {
                if (m.SelectedId != null) { m.SelectedId = null; SelectionChanged?.Invoke(); Redraw(); }
                return;
            }

            m.SelectedId = null;
            SelectionChanged?.Invoke();
            if (m.Tool == Tool.Text)
            {
                var a = m.NewAnnotation(Tool.Text, downImg);
                a.Start = new Point(downImg.X, downImg.Y - a.FontSize * 0.6);
                m.ApplyTemplate(a);
                m.Add(a);
                BeginTextEdit(a, true);
                return;
            }
            if (m.Tool == Tool.Stamp)
            {
                m.PlaceStamp(downImg);
                m.Select(m.SelectedId);
                SelectionChanged?.Invoke();
                Redraw();
                return;
            }
            if (m.Tool == Tool.Formula)
            {
                var fid = m.NewFormula(downImg);
                var fa = m.Annotations.FirstOrDefault(q => q.Id == fid);
                if (fa != null) EditFormula(fa, true);
                return;
            }
            if (m.Tool == Tool.Counter)
            {
                var a = m.NewAnnotation(Tool.Counter, downImg);
                m.Add(a);
                m.Select(a.Id);
                SelectionChanged?.Invoke();
                Redraw();
                return;
            }
            draft = m.NewAnnotation(m.Tool, downImg);
            // Lupa: primero el punto que se amplía (donde se hizo clic); al jalar, sale la lupa grande.
            if (m.Tool == Tool.Magnifier && m.MagnifierDetached) draft.Control = downImg;
            drag = "draw";
            m.FrozenExtent = m.CanvasExtent;
            CaptureMouse();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p = e.GetPosition(this);
            if (m.Eyedropping || m.Tool == Tool.Eyedropper) { eyedropScreen = p; DrawOverlay(); }
            else if (eyedropScreen != null) { eyedropScreen = null; eyedropImg = null; DrawOverlay(); }
            // Escribiendo: sobre el texto, el cursor de texto (la barra vertical).
            if (drag == null && textBox != null)
            {
                var tp = e.GetPosition(textBox);
                if (tp.X >= -2 && tp.Y >= -2 && tp.X <= textBox.ActualWidth + 2 && tp.Y <= textBox.ActualHeight + 2) { Cursor = Cursors.IBeam; return; }
            }
            if (drag == null)
            {
                string h = editing == null ? HandleAtScreen(p) : null;
                // Recortando una imagen: el cursor es la misma marca de recorte (la «L» o la rayita).
                if (h != null && h.StartsWith("resize:") && m.ImageCropId != null && m.Selected?.Id == m.ImageCropId)
                {
                    Cursor = MarkCursors.Crop(h.Substring(7));
                    return;
                }
                Cursor = h switch
                {
                    "rotate" => Cursors.Hand,
                    // Puntos que se mueven (el lugar de la lupa, la colita del globo, los puntos verdes): la mano.
                    "src" or "tip" or "lmid" => Cursors.Hand,
                    var lk when lk.StartsWith("lp:") || lk.StartsWith("lg:") => Cursors.Hand,
                    "start" or "end" or "control" or "font" or "counter" or "stampSize" => Cursors.SizeAll,
                    "resize:l" or "resize:r" or "crop:l" or "crop:r" => Cursors.SizeWE,
                    "resize:t" or "resize:b" or "crop:t" or "crop:b" => Cursors.SizeNS,
                    "resize:lt" or "resize:rb" or "crop:lt" or "crop:rb" => Cursors.SizeNWSE,
                    "resize:rt" or "resize:lb" or "crop:rt" or "crop:lb" => Cursors.SizeNESW,
                    "crop:move" => Cursors.SizeAll,
                    "crop:new" => Cursors.Cross,
                    _ when h != null && h.StartsWith("v:") => Cursors.Cross,
                    _ when (m.Eyedropping || m.Tool == Tool.Eyedropper) && InEditArea(p) => Cursors.Cross,
                    _ when InEditArea(p) && MagnifierSourceAt(ToImage(p)) != null => Cursors.Hand,
                    _ => !InEditArea(p) ? Cursors.Arrow : (HitTest(ToImage(p), false, true) != null ? Cursors.SizeAll : m.Tool == Tool.Select ? Cursors.Arrow : (m.Tool == Tool.Text ? Cursors.IBeam : Cursors.Cross)),
                };
                return;
            }
            var img = ToImage(p);
            if ((p - downScreen).Length > 2) moved = true;
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            switch (drag)
            {
                case "pan":
                    offset = origOffset + (p - downScreen);
                    Fit = false;
                    ClampOffset();
                    Redraw();
                    return;
                case "draw":
                    // Con Espacio apretado, el área entera se mueve (como al capturar) y luego se sigue estirando.
                    if (Keyboard.IsKeyDown(Key.Space) && draft != null && !(draft.Tool is Tool.Pencil or Tool.Highlighter))
                        draft.Move(img.X - lastImg.X, img.Y - lastImg.Y);
                    else UpdateDraft(img, shift);
                    break;
                case "move":
                    {
                        if (moveOriginals == null || moveOriginals.Count == 0) break;
                        var d = Snapped(moveOriginals, img.X - downImg.X, img.Y - downImg.Y);
                        foreach (var o in moveOriginals)
                        {
                            int i = m.Annotations.FindIndex(x => x.Id == o.Id);
                            if (i < 0) continue;
                            var c = o.Clone();
                            if (moveOriginals.Count == 1) c.MoveBody(d.X, d.Y); else c.Move(d.X, d.Y);
                            m.Annotations[i] = c;
                        }
                        break;
                    }
                case "start":
                case "end":
                    {
                        var s = m.Selected; if (s == null) break;
                        var local = orig.ToLocal(img);
                        var other = drag == "start" ? orig.End : orig.Start;
                        var q = shift ? Snap45(other, local) : local;
                        if (drag == "start") s.Start = q; else s.End = q;
                        if (orig.Tool == Tool.Line && orig.Points.Count > 0) s.Points = LineCurve.Remap(orig, s.Start, s.End);
                        if (orig.IsCurved && orig.Control.HasValue)
                        {
                            // Mantiene la curva al mover un extremo.
                            var oldMid = new Point((orig.Start.X + orig.End.X) / 2, (orig.Start.Y + orig.End.Y) / 2);
                            var newMid = new Point((s.Start.X + s.End.X) / 2, (s.Start.Y + s.End.Y) / 2);
                            s.Control = orig.Control.Value + (newMid - oldMid);
                        }
                        KeepAnchor(s, drag == "start" ? orig.End : orig.Start);
                        break;
                    }
                case "control":
                    {
                        var s = m.Selected; if (s == null) break;
                        var local = orig.ToLocal(img);
                        // El tirador está en el punto medio de la curva: control = 2·medio − (inicio+fin)/2
                        s.Control = new Point(2 * local.X - (s.Start.X + s.End.X) / 2, 2 * local.Y - (s.Start.Y + s.End.Y) / 2);
                        break;
                    }
                case "src":
                    { var s = m.Selected; if (s != null) s.Control = img + srcGrab; break; }   // sin saltar al centro
                case "lmid":
                    { var s = m.Selected; if (s != null) s.Points = new List<Point> { orig.ToLocal(img) }; break; }   // la recta se vuelve parábola
                case var lp when lp.StartsWith("lp:"):
                    {
                        var s = m.Selected; if (s == null) break;
                        int i = int.Parse(lp.Substring(3));
                        var pts = orig.Points.ToList();
                        if (i < pts.Count) { pts[i] = orig.ToLocal(img); s.Points = pts; }
                        break;
                    }
                case var lg when lg.StartsWith("lg:"):
                    {
                        // Un puntito «+»: nace otro punto verde ahí.
                        var s = m.Selected; if (s == null) break;
                        int k = Math.Min(int.Parse(lg.Substring(3)), orig.Points.Count);
                        var pts = orig.Points.ToList();
                        pts.Insert(k, orig.ToLocal(img));
                        s.Points = pts;
                        break;
                    }
                case "tip":
                    { var s = m.Selected; if (s != null) s.Control = orig.ToLocal(img); break; }   // la punta de la colita del globo
                case "stampSize":
                    {
                        var s = m.Selected; if (s == null) break;
                        double half = Math.Max(Math.Abs(img.X - orig.Start.X), Math.Abs(img.Y - orig.Start.Y));
                        s.FontSize = Math.Min(800 * m.Scale, Math.Max(8, half * 2 / 1.15));
                        break;
                    }
                case "font":
                    {
                        var s = m.Selected; if (s == null) break;
                        var local = orig.ToLocal(img);
                        double h0 = Math.Max(1, orig.Bounds().Height);
                        double nh = Math.Max(6, local.Y - orig.Start.Y);
                        s.FontSize = Math.Min(300 * m.Scale, Math.Max(6, orig.FontSize * nh / h0));
                        KeepAnchor(s, orig.Start);
                        break;
                    }
                case "counter":
                    {
                        var s = m.Selected; if (s == null) break;
                        double r = (img - orig.Start).Length;
                        s.Width = Math.Min(60 * m.Scale, Math.Max(1, (2 * r - 30) / 5));
                        break;
                    }
                case "rotate":
                    {
                        var s = m.Selected; if (s == null) break;
                        var c = ToScreen(s.Pivot);
                        double ang = Math.Atan2(p.Y - c.Y, p.X - c.X) * 180 / Math.PI;
                        double r = orig.Rotation + (ang - rotateStartAngle);
                        if (shift) r = Math.Round(r / 15) * 15;
                        s.Rotation = NormalizeAngle(r);
                        break;
                    }
                default:
                    if (drag.StartsWith("v:")) MoveVertex(int.Parse(drag.Substring(2)), img);
                    else if (drag.StartsWith("resize:")) ResizeSelected(drag.Substring(7), img, shift);
                    else if (drag.StartsWith("crop:"))
                    {
                        lastCropScreen = p;
                        ResizeCrop(drag.Substring(5), img, shift);
                        if (!autoScroll.IsEnabled) autoScroll.Start();
                    }
                    break;
            }
            lastImg = img;
            m.Notify();
        }

        /// <summary>Con el elemento girado, el punto que no se toca queda en su lugar.</summary>
        void KeepAnchor(Annotation s, Point localAnchor)
        {
            if (!orig.IsRotated) return;
            var before = orig.ToWorld(localAnchor);
            var after = s.ToWorld(localAnchor);
            s.Move(before.X - after.X, before.Y - after.Y);
        }

        void MoveVertex(int i, Point img)
        {
            var s = m.Selected;
            if (s == null || orig == null) return;
            var v = orig.PolygonVertices;
            if (i < 0 || i >= v.Count) return;
            var local = orig.ToLocal(img);
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                // Ctrl + jalar un vértice: toda la figura se agranda o achica (sin deformarse).
                var b = orig.PolygonBounds; var c = new Point(b.X + b.Width / 2, b.Y + b.Height / 2);
                double f = Math.Max(0.02, (local - c).Length / Math.Max(1, (v[i] - c).Length));
                var n = orig.Clone();
                if (n.Points.Count < 3) n.Points = new List<Point>(v);
                n.ScaleBy(f, c);
                s.Start = n.Start; s.End = n.End; s.Points = n.Points;
            }
            else
            {
                var nv = new List<Point>(v) { [i] = local };
                s.Points = nv;
            }
            KeepAnchorPolygon(s);
        }

        void KeepAnchorPolygon(Annotation s)
        {
            if (!orig.IsRotated) return;
            // El centro de giro cambia con los vértices: se compensa para que la figura no salte.
            var ob = orig.PolygonBounds; var oc = new Point(ob.X + ob.Width / 2, ob.Y + ob.Height / 2);
            var before = orig.ToWorld(oc);
            var after = s.ToWorld(oc);
            s.Move(before.X - after.X, before.Y - after.Y);
        }

        protected override void OnMouseUp(MouseButtonEventArgs e)
        {
            if (drag == null) return;
            ReleaseMouseCapture();
            string d = drag;
            drag = null;
            autoScroll.Stop();
            lastCropScreen = null;
            guides.Clear();
            m.FrozenExtent = null;
            if (d == "draw" && draft != null && draft.Tool == Tool.TextGrab)
            {
                // Copiar texto: no queda nada dibujado, solo se copia lo que se lee en el área.
                var r = draft.Rect;
                draft = null;
                m.CopyText(r);
                Redraw();
                return;
            }
            if (d == "draw" && draft != null)
            {
                var a = draft;
                draft = null;
                bool isStroke = a.Tool == Tool.Pencil || a.Tool == Tool.Highlighter;
                if (a.IsPolygonal) a.Points = a.PolygonVertices;      // desde ahora, sus vértices se pueden jalar
                if (a.Tool == Tool.Magnifier)
                {
                    bool small = (a.End - a.Start).Length < 12 / Zoom;
                    if (small)
                    {
                        // Un clic con la Lupa: se amplía justo donde se hizo clic y la lupa queda al lado, lista para moverla.
                        double side = 160 * m.Scale;
                        var c = a.Start;
                        if (m.MagnifierDetached)
                        {
                            var full = m.FullRect;
                            var lc = new Point(c.X + side * 0.95, c.Y - side * 0.95);
                            if (lc.X + side / 2 > full.Right) lc.X = c.X - side * 0.95;
                            if (lc.Y - side / 2 < full.Top) lc.Y = c.Y + side * 0.95;
                            a.Start = new Point(lc.X - side / 2, lc.Y - side / 2);
                            a.Control = c;
                        }
                        else a.Start = new Point(c.X - side / 2, c.Y - side / 2);
                        a.End = new Point(a.Start.X + side, a.Start.Y + side);
                    }
                    else if (m.MagnifierDetached && a.Control == null)
                    {
                        var r = a.Rect;
                        a.Control = new Point(r.X - r.Width * 0.8, r.Bottom + r.Height * 0.5);
                    }
                }
                bool tiny = isStroke ? (a.Points.Count < 2 && !moved) : (a.Rect.Width <= 3 && a.Rect.Height <= 3);
                if (!tiny)
                {
                    bool invert = Settings.Current.InvertArrow ^ ((Keyboard.Modifiers & ModifierKeys.Alt) != 0);
                    if (a.Tool == Tool.Arrow && invert) { var t = a.Start; a.Start = a.End; a.End = t; }
                    if (a.Tool == Tool.Arrow && a.ArrowStyle == ArrowStyle.Curved) a.Control = Annotation.DefaultControl(a.Start, a.End);
                    if (a.Tool is Tool.Rect or Tool.FilledRect or Tool.Ellipse or Tool.Pixelate or Tool.Spotlight or Tool.Magnifier)
                    {
                        var r = a.Rect; a.Start = r.TopLeft; a.End = r.BottomRight;
                    }
                    m.ApplyTemplate(a);                    // favorito elegido: sale con su ángulo y su forma
                    m.Add(a);
                    m.Select(a.Id);
                    SelectionChanged?.Invoke();
                    // Solo al crearlo: paleta a la derecha para cambiarle el color al instante.
                    if (a.Tool is Tool.Rect or Tool.FilledRect or Tool.Ellipse or Tool.Polygon or Tool.Star or Tool.Line or Tool.Arrow or Tool.Magnifier
                        or Tool.Pixelate or Tool.Spotlight or Tool.Pencil or Tool.Highlighter)
                    {
                        var id = a.Id;
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            var x = m.Annotations.FirstOrDefault(q => q.Id == id);
                            if (x != null) ShowPalette(x, false, null);
                        }), System.Windows.Threading.DispatcherPriority.Background);
                    }
                }
            }
            else if ((d == "move" || d.StartsWith("resize") || d.StartsWith("v:") || d.StartsWith("lp:") || d.StartsWith("lg:") || d is "rotate" or "start" or "end" or "control" or "src" or "font" or "counter" or "lmid" or "tip" or "stampSize") && !moved)
            {
                // Solo un clic: se descarta el punto de deshacer vacío.
                m.DiscardUndo();
            }
            if (d.StartsWith("resize"))
            {
                var s = m.Selected;
                if (s != null && !(s.Tool is Tool.Pencil or Tool.Highlighter)) { var r = s.Rect; s.Start = r.TopLeft; s.End = r.BottomRight; }
            }
            if (d.StartsWith("resize") || d.StartsWith("v:") || d is "font" or "counter" or "stampSize") m.ResyncSelection();   // el «Tamaño» sigue a la figura
            m.Notify();
            ViewChanged?.Invoke();
        }

        static Point Snap45(Point from, Point to)
        {
            var v = to - from;
            double ang = Math.Atan2(v.Y, v.X);
            double snap = Math.Round(ang / (Math.PI / 4)) * (Math.PI / 4);
            double len = v.Length;
            return new Point(from.X + Math.Cos(snap) * len, from.Y + Math.Sin(snap) * len);
        }

        void UpdateDraft(Point img, bool shift)
        {
            var a = draft;
            switch (a.Tool)
            {
                case Tool.Pencil:
                case Tool.Highlighter:
                    if (shift) { var s0 = a.Points[0]; a.Points = new List<Point> { s0, img }; }
                    else if (a.Points.Count == 0 || (a.Points[a.Points.Count - 1] - img).Length > 0.8 / Zoom) a.Points.Add(img);
                    a.End = img;
                    break;
                case Tool.Line:
                case Tool.Arrow:
                    a.End = shift ? Snap45(a.Start, img) : img;
                    break;
                case Tool.Magnifier when a.Control.HasValue:
                    {
                        // La lupa grande es un círculo perfecto centrado en el puntero; crece mientras más lejos se jala.
                        double dist = (img - a.Control.Value).Length;
                        // Todavía solo el punto (un temblor del ratón no dibuja una lupa encima).
                        if (dist < 10 * m.Scale) { a.Start = a.End = a.Control.Value; break; }
                        double side = Math.Max(64 * m.Scale, Math.Min(dist, 480 * m.Scale));
                        a.Start = new Point(img.X - side / 2, img.Y - side / 2);
                        a.End = new Point(img.X + side / 2, img.Y + side / 2);
                        break;
                    }
                case Tool.Magnifier:
                    {
                        // Sin «Mostrar otro lugar»: también un círculo perfecto.
                        double dx = img.X - a.Start.X, dy = img.Y - a.Start.Y, s = Math.Max(Math.Abs(dx), Math.Abs(dy));
                        a.End = new Point(a.Start.X + Math.Sign(dx == 0 ? 1 : dx) * s, a.Start.Y + Math.Sign(dy == 0 ? 1 : dy) * s);
                        break;
                    }
                default:
                    if (shift)
                    {
                        double dx = img.X - a.Start.X, dy = img.Y - a.Start.Y, s = Math.Max(Math.Abs(dx), Math.Abs(dy));
                        a.End = new Point(a.Start.X + Math.Sign(dx == 0 ? 1 : dx) * s, a.Start.Y + Math.Sign(dy == 0 ? 1 : dy) * s);
                    }
                    else a.End = img;
                    break;
            }
        }

        void ResizeSelected(string h, Point img, bool shift)
        {
            var s = m.Selected;
            if (s == null || orig == null) return;
            var local = orig.ToLocal(img);
            bool isStroke = orig.Tool is Tool.Pencil or Tool.Highlighter;
            var r = isStroke ? orig.PointsBounds : orig.Rect;
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && h.Length == 2 && !isStroke)
            {
                // Ctrl + jalar una esquina: crece o se achica desde el centro, sin cambiar sus proporciones.
                var c = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
                var k = BoxHandles(r)[h];
                double f = Math.Max(0.02, (local - c).Length / Math.Max(1, (k - c).Length));
                var n = orig.Clone();
                n.ScaleBy(f, c);
                s.Start = n.Start; s.End = n.End; s.Points = n.Points; s.Control = n.Control; s.Zoom = n.Zoom;
                if (s.Tool == Tool.Magnifier) m.MagnifierZoom = s.Zoom;
                return;
            }
            if (orig.Tool == Tool.Image && m.ImageCropId == orig.Id)
            {
                // Recortar: cada borde se corre sin cambiar el tamaño de la imagen (hasta su borde original).
                var full = orig.FullImageRect;
                double cl = r.Left, ct = r.Top, cr = r.Right, cb = r.Bottom;
                if (h.Contains('l')) cl = local.X;
                if (h.Contains('r')) cr = local.X;
                if (h.Contains('t')) ct = local.Y;
                if (h.Contains('b')) cb = local.Y;
                var nb = Rect.Intersect(new Rect(new Point(cl, ct), new Point(cr, cb)), full);
                double minSide = 8 * m.Scale;
                if (nb.IsEmpty || nb.Width < minSide || nb.Height < minSide) nb = r;
                s.Start = nb.TopLeft; s.End = nb.BottomRight;
                var cc = new Rect((nb.X - full.X) / full.Width, (nb.Y - full.Y) / full.Height, nb.Width / full.Width, nb.Height / full.Height);
                s.ImageCrop = cc.Width > 0.999 && cc.Height > 0.999 ? (Rect?)null : cc;
                if (orig.IsRotated)
                {
                    var ak = new string(h.Select(ch => ch switch { 'l' => 'r', 'r' => 'l', 't' => 'b', 'b' => 't', _ => ch }).ToArray());
                    var a0 = BoxHandles(r).TryGetValue(ak, out var ap0) ? ap0 : new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
                    var a1 = BoxHandles(s.Rect).TryGetValue(ak, out var ap1) ? ap1 : new Point(s.Rect.X + s.Rect.Width / 2, s.Rect.Y + s.Rect.Height / 2);
                    var w0 = orig.ToWorld(a0); var w1 = s.ToWorld(a1);
                    s.Move(w0.X - w1.X, w0.Y - w1.Y);
                }
                return;
            }
            double l = r.Left, t = r.Top, rr = r.Right, b = r.Bottom;
            if (h.Contains('l')) l = local.X;
            if (h.Contains('r')) rr = local.X;
            if (h.Contains('t')) t = local.Y;
            if (h.Contains('b')) b = local.Y;
            bool keep = (shift || orig.Tool == Tool.Image && !shift) && h.Length == 2 && r.Height > 0;
            if (orig.Tool == Tool.Image) keep = !shift && h.Length == 2 && r.Height > 0;
            if (keep)
            {
                double ratio = r.Width / r.Height;
                double w = Math.Abs(rr - l), hh = Math.Abs(b - t);
                if (w / Math.Max(1, hh) > ratio) w = hh * ratio; else hh = w / ratio;
                if (h.Contains('l')) l = rr - w * Math.Sign(rr - l == 0 ? 1 : rr - l); else rr = l + w * Math.Sign(rr - l == 0 ? 1 : rr - l);
                if (h.Contains('t')) t = b - hh * Math.Sign(b - t == 0 ? 1 : b - t); else b = t + hh * Math.Sign(b - t == 0 ? 1 : b - t);
            }
            if (isStroke)
            {
                var nb = new Rect(new Point(l, t), new Point(rr, b));
                double sx = r.Width > 1 ? nb.Width / r.Width : 1, sy = r.Height > 1 ? nb.Height / r.Height : 1;
                s.Points = orig.Points.Select(q => new Point(nb.X + (q.X - r.X) * sx, nb.Y + (q.Y - r.Y) * sy)).ToList();
                s.Start = s.Points.FirstOrDefault(); s.End = s.Points.LastOrDefault();
            }
            else
            {
                s.Start = new Point(l, t);
                s.End = new Point(rr, b);
                if (orig.Tool == Tool.Magnifier && orig.Control.HasValue)
                {
                    // La lupa crece por su esquina; el lugar que amplía se queda del mismo tamaño (el aumento se ajusta solo).
                    double before = Math.Max(r.Width, r.Height), after = Math.Max(Math.Abs(rr - l), Math.Abs(b - t));
                    if (before > 0.5) { s.Zoom = Math.Min(30, Math.Max(1.05, orig.Zoom * after / before)); m.MagnifierZoom = s.Zoom; }
                }
            }
            if (orig.IsRotated)
            {
                // El lado opuesto queda en su lugar aunque el elemento esté girado.
                var anchorKey = new string(h.Select(ch => ch switch { 'l' => 'r', 'r' => 'l', 't' => 'b', 'b' => 't', _ => ch }).ToArray());
                var anchor = BoxHandles(r).TryGetValue(anchorKey, out var ap) ? ap : new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
                var nr = isStroke ? s.PointsBounds : s.Rect;
                var na = BoxHandles(nr).TryGetValue(anchorKey, out var np) ? np : new Point(nr.X + nr.Width / 2, nr.Y + nr.Height / 2);
                var before = orig.ToWorld(anchor); var after = s.ToWorld(na);
                s.Move(before.X - after.X, before.Y - after.Y);
            }
        }

        // ---------- Recorte (con espacio extra y desplazamiento automático) ----------

        readonly System.Windows.Threading.DispatcherTimer autoScroll;
        Point? lastCropScreen;

        /// <summary>Hasta dónde se puede jalar el recorte: más allá de la captura se agrega espacio en blanco.</summary>
        Rect CropLimit
        {
            get
            {
                var f = m.FullRect;
                f.Inflate(Math.Max(f.Width * 3, 1500 * m.Scale), Math.Max(f.Height * 3, 1500 * m.Scale));
                return f;
            }
        }

        /// <summary>Mientras se jala un tirador cerca del borde de la ventana, el lienzo se desplaza solo.</summary>
        void AutoScrollTick()
        {
            if (!m.CropMode || lastCropScreen == null || drag == null || !drag.StartsWith("crop:")) { autoScroll.Stop(); return; }
            var v = lastCropScreen.Value;
            const double edge = 36;
            double Speed(double d) => d >= edge ? 0 : Math.Min(24, (edge - d) * 0.5 + 2);
            double dx = Speed(v.X) - Speed(ActualWidth - v.X);
            double dy = Speed(v.Y) - Speed(ActualHeight - v.Y);
            if (dx == 0 && dy == 0) return;
            PanCrop(dx, dy);
        }

        /// <summary>Desplaza el lienzo al recortar; si se está jalando, el tirador sigue al puntero.</summary>
        void PanCrop(double dx, double dy)
        {
            var before = offset;
            Fit = false;
            offset += new Vector(dx, dy);
            ClampOffset();
            if (offset == before) return;
            if (lastCropScreen.HasValue && drag != null && drag.StartsWith("crop:"))
                ResizeCrop(drag.Substring(5), ToImage(lastCropScreen.Value), (Keyboard.Modifiers & ModifierKeys.Shift) != 0);
            Redraw();
        }

        void ResizeCrop(string h, Point img, bool shift)
        {
            var lim = CropLimit;
            var r = origCrop;
            double x = Math.Max(lim.Left, Math.Min(lim.Right, img.X)), y = Math.Max(lim.Top, Math.Min(lim.Bottom, img.Y));
            var ratio = ToolInfo.Value(m.CropRatio, new Size(m.Original.PixelWidth, m.Original.PixelHeight));
            if (h == "move")
            {
                var d = img - downImg;
                r.X = Math.Max(lim.Left, Math.Min(lim.Right - r.Width, origCrop.X + d.X));
                r.Y = Math.Max(lim.Top, Math.Min(lim.Bottom - r.Height, origCrop.Y + d.Y));
                m.CropDraft = r;
                return;
            }
            if (h == "new")
            {
                double w0 = Math.Abs(x - downImg.X), h0 = Math.Abs(y - downImg.Y);
                if (ratio.HasValue) { if (w0 / Math.Max(h0, 1) > ratio.Value) w0 = h0 * ratio.Value; else h0 = w0 / ratio.Value; }
                double nx = x >= downImg.X ? downImg.X : downImg.X - w0, ny = y >= downImg.Y ? downImg.Y : downImg.Y - h0;
                if (w0 > 2 && h0 > 2) m.CropDraft = Rect.Intersect(new Rect(nx, ny, w0, h0), lim);
                return;
            }
            double l = r.Left, t = r.Top, rr = r.Right, b = r.Bottom;
            if (h.Contains('l')) l = Math.Min(x, rr - 4);
            if (h.Contains('r')) rr = Math.Max(x, l + 4);
            if (h.Contains('t')) t = Math.Min(y, b - 4);
            if (h.Contains('b')) b = Math.Max(y, t + 4);
            if (ratio.HasValue || (shift && h.Length == 2))
            {
                double q = ratio ?? (origCrop.Width / Math.Max(1, origCrop.Height));
                double w = rr - l, hh = b - t;
                if (h == "t" || h == "b") w = hh * q; else hh = w / q;
                if (h.Contains('l')) l = rr - w; else rr = l + w;
                if (h.Contains('t')) t = b - hh; else b = t + hh;
            }
            m.CropDraft = Rect.Intersect(new Rect(new Point(l, t), new Point(rr, b)), lim);
        }

        public void SyncOptionsFrom(Annotation a) => m.ResyncSelection();

        public void Nudge(double dx, double dy) => m.MoveSelected(dx, dy);

        // ---------- Paleta del clic derecho ----------

        /// <summary>Paleta flotante y movible: a la derecha del elemento (o donde se hizo clic).</summary>
        public void ShowPalette(Annotation a, bool actions, Point? screenPoint)
        {
            var b = ScreenRect(SnapBox(a));
            var tl = PointToScreen(b.TopLeft); var br = PointToScreen(b.BottomRight);
            var anchor = new Rect(tl, br);
            if (screenPoint.HasValue && actions) anchor = new Rect(screenPoint.Value, new Size(1, 1));
            QuickPalette.Show(Window.GetWindow(this), m, this, a.Id, actions, anchor);
        }

        public void RaiseSelectionChanged() { SelectionChanged?.Invoke(); Redraw(); }

        /// <summary>Abre el cuadrito para escribir la fórmula (se ve en la captura mientras se escribe).</summary>
        public void EditFormula(Annotation a, bool isNew)
        {
            if (!isNew) m.PushUndo();
            m.SelectOnly(a.Id);
            SelectionChanged?.Invoke();
            Redraw();
            var b = ScreenRect(SnapBox(a));
            var anchor = new Rect(PointToScreen(b.TopLeft), PointToScreen(b.BottomRight));
            FormulaEditor.Show(Window.GetWindow(this), m, this, a.Id, anchor);
        }

        /// <summary>Cuentagotas: la punta del gotero es el punto que toma el color.</summary>
        static Cursor eyedropperCursor;
        static Cursor EyedropperCursor => eyedropperCursor ??= MakeEyedropperCursor();

        static Cursor MakeEyedropperCursor()
        {
            try
            {
                const int S = 32;
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.PushTransform(new MatrixTransform(1.1, 0, 0, 1.1, 1, 4));
                    var parts = Icons.Parts("eyedropper");
                    foreach (var (geo, _) in parts) dc.DrawGeometry(null, new Pen(Brushes.White, 4.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, geo);
                    foreach (var (geo, _) in parts) dc.DrawGeometry(null, new Pen(Brushes.Black, 1.9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, geo);
                    dc.Pop();
                }
                var bmp = new RenderTargetBitmap(S, S, 96, 96, PixelFormats.Pbgra32);
                bmp.Render(dv);
                // Archivo .cur en memoria (32 bits con transparencia) con el punto caliente en la punta del gotero.
                var bgra = new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0);
                var px = new byte[S * S * 4];
                bgra.CopyPixels(px, S * 4, 0);
                var ms = new System.IO.MemoryStream();
                var w = new System.IO.BinaryWriter(ms);
                w.Write((short)0); w.Write((short)2); w.Write((short)1);                 // ICONDIR: cursor, 1 imagen
                w.Write((byte)S); w.Write((byte)S); w.Write((byte)0); w.Write((byte)0);
                w.Write((short)7); w.Write((short)25);                                    // punto caliente
                int dataLen = 40 + S * S * 4 + S * 4;
                w.Write(dataLen); w.Write(22);
                w.Write(40); w.Write(S); w.Write(S * 2); w.Write((short)1); w.Write((short)32);   // BITMAPINFOHEADER
                w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
                for (int row = S - 1; row >= 0; row--) w.Write(px, row * S * 4, S * 4);        // de abajo hacia arriba
                w.Write(new byte[S * 4]);                                                   // máscara AND (vacía)
                w.Flush();
                ms.Position = 0;
                return new Cursor(ms);
            }
            catch { return Cursors.Cross; }
        }

        // ---------- Texto ----------

        public void BeginTextEdit(Annotation a, bool isNew, Point? caretAt = null)
        {
            editing = a;
            hiddenId = a.Id;
            m.SelectedId = a.Id;
            var tb = new RichTextBox
            {
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                AcceptsReturn = true,
                AcceptsTab = false,
                Padding = new Thickness(0),
                FontFamily = EditorRender.FamilyOf(a),
                FontWeight = EditorRender.StrongWeight(a.TextStyle),
                Foreground = new SolidColorBrush(EditorRender.TextColor(a)),
                CaretBrush = new SolidColorBrush(a.Color),
                MinWidth = 40,
            };
            tb.Document.PagePadding = new Thickness(0);
            tb.Document.LineHeight = double.NaN;
            LoadDocument(tb.Document, a);
            if (ToolInfo.HasBox(a.TextStyle))
                tb.Background = new SolidColorBrush(EditorRender.BoxFill(a));
            if (a.TextStyle == TextStyle.Outlined)
                tb.Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 0, BlurRadius = Math.Max(3, a.FontSize * Zoom * 0.12), Color = a.BoxColor ?? Colors.White, Opacity = 1 };
            tb.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0) { e.Handled = true; CommitText(); }
                else if (e.Key == Key.Escape) { e.Handled = true; CommitText(); }
                else if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
                {
                    // Ctrl+A y Ctrl+E (como en Word en español): seleccionar todo el texto.
                    if (e.Key == Key.A || e.Key == Key.E) { e.Handled = true; textBox?.SelectAll(); }
                    else if (e.Key == Key.B) { e.Handled = true; Toggle(TextElement.FontWeightProperty, FontWeights.Bold, FontWeights.Normal); }
                    else if (e.Key == Key.I) { e.Handled = true; Toggle(TextElement.FontStyleProperty, FontStyles.Italic, FontStyles.Normal); }
                    else if (e.Key == Key.U) { e.Handled = true; ToggleDeco(TextDecorationLocation.Underline); }
                }
            };
            tb.TextChanged += (s, e) => PositionTextBox();
            textBox = tb;
            Children.Add(tb);
            BuildFormatBar();
            Children.Add(formatBar);
            PositionTextBox();
            Redraw();
            Dispatcher.BeginInvoke(new Action(() =>
            {
                tb.Focus();
                // Nada queda seleccionado (no se borra por accidente): el cursor va donde se hizo doble clic.
                tb.CaretPosition = tb.Document.ContentEnd;
                if (!isNew && caretAt.HasValue)
                {
                    tb.UpdateLayout();
                    var tp = tb.GetPositionFromPoint(TranslatePoint(caretAt.Value, tb), true);
                    if (tp != null) tb.CaretPosition = tp;
                }
            }), System.Windows.Threading.DispatcherPriority.Input);
        }

        void PositionTextBox()
        {
            if (editing == null || textBox == null) return;
            var a = editing;
            var pad = EditorRender.TextPadding(a);
            var p = ToScreen(a.Start);
            textBox.FontSize = Math.Max(4, a.FontSize * Zoom);
            textBox.Padding = new Thickness(pad.Width * Zoom, pad.Height * Zoom, pad.Width * Zoom, pad.Height * Zoom);
            SetLeft(textBox, p.X - 2);
            SetTop(textBox, p.Y - 1);
            if (formatBar != null)
            {
                formatBar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                SetLeft(formatBar, Math.Max(4, p.X - 4));
                SetTop(formatBar, Math.Max(4, p.Y - formatBar.DesiredSize.Height - 10));
            }
        }

        void BuildFormatBar()
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            Button B(string label, FontWeight w, FontStyle st, TextDecorationCollection deco, Action a, string tip)
            {
                var b = new Button { Style = Theme.Style("IconBtn"), Width = 28, Height = 28 };
                b.Content = new TextBlock { Text = label, FontWeight = w, FontStyle = st, TextDecorations = deco, FontSize = 14 };
                UI.Tip(b, tip);
                b.Click += (s, e) => { a(); textBox?.Focus(); };
                return b;
            }
            sp.Children.Add(B("N", FontWeights.Bold, FontStyles.Normal, null, () => Toggle(TextElement.FontWeightProperty, FontWeights.Bold, FontWeights.Normal), "Negrita (Ctrl+B)"));
            sp.Children.Add(B("K", FontWeights.Normal, FontStyles.Italic, null, () => Toggle(TextElement.FontStyleProperty, FontStyles.Italic, FontStyles.Normal), "Cursiva (Ctrl+I)"));
            sp.Children.Add(B("S", FontWeights.Normal, FontStyles.Normal, TextDecorations.Underline, () => ToggleDeco(TextDecorationLocation.Underline), "Subrayado (Ctrl+U)"));
            sp.Children.Add(B("abc", FontWeights.Normal, FontStyles.Normal, TextDecorations.Strikethrough, () => ToggleDeco(TextDecorationLocation.Strikethrough), "Tachado"));
            // Tipo de letra: de lo seleccionado o, sin selección, de todo el texto.
            var fontBtn = new Button { Style = Theme.Style("IconBtn"), Height = 28, Padding = new Thickness(6, 0, 6, 0), Content = UI.Text("Aa ▾", 13, FontWeights.SemiBold) };
            fontBtn.Click += (s, e) => EditorWindow.ShowFontMenu(fontBtn, editing?.FontName, ApplyEditingFont);
            sp.Children.Add(fontBtn);
            sp.Children.Add(new Border { Width = 1, Background = Theme.Line, Margin = new Thickness(4, 4, 4, 4) });
            foreach (var hex in new uint[] { 0xFF2D2D, 0xFF8A00, 0xFFD60A, 0x34C759, 0x0A84FF, 0x8E5CF6, 0x000000, 0xFFFFFF })
            {
                var c = Theme.Hex(hex);
                var dot = new Button { Style = Theme.Style("IconBtn"), Width = 24, Height = 28 };
                dot.Content = new System.Windows.Shapes.Ellipse { Width = 14, Height = 14, Fill = new SolidColorBrush(c), Stroke = Theme.Brush(0x000000, 50), StrokeThickness = 1 };
                UI.Tip(dot, Theme.ColorName(c));
                dot.Click += (s, e) =>
                {
                    if (textBox == null) return;
                    textBox.Selection.ApplyPropertyValue(TextElement.ForegroundProperty, new SolidColorBrush(c));
                    textBox.Focus();
                };
                sp.Children.Add(dot);
            }
            formatBar = new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(4, 2, 4, 2),
                Effect = UI.Shadow(10, 0.2, 2),
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1),
                Child = sp,
            };
        }

        /// <summary>Tamaño mientras se escribe (píxeles de la imagen): a lo seleccionado, o a todo el texto si no hay selección.</summary>
        public void ApplyEditingSize(double imgPx)
        {
            if (textBox == null || editing == null) return;
            if (!textBox.Selection.IsEmpty)
            {
                textBox.Selection.ApplyPropertyValue(TextElement.FontSizeProperty, Math.Max(1, imgPx * Zoom));
            }
            else
            {
                editing.FontSize = imgPx;
                m.FontSizePt = Math.Round(imgPx / m.Scale);
                foreach (var block in textBox.Document.Blocks)
                    if (block is Paragraph para) foreach (var r in Runs(para.Inlines)) r.ClearValue(TextElement.FontSizeProperty);
            }
            PositionTextBox();
            textBox.Focus();
        }

        /// <summary>Tipo de letra mientras se escribe: a lo seleccionado, o a todo el texto si no hay selección.</summary>
        public void ApplyEditingFont(string family)
        {
            if (textBox == null || editing == null) return;
            var ff = family == null ? EditorRender.FamilyFor(editing.TextStyle) : new FontFamily(family);
            if (!textBox.Selection.IsEmpty)
            {
                textBox.Selection.ApplyPropertyValue(TextElement.FontFamilyProperty, ff);
            }
            else
            {
                editing.FontName = family;
                m.TextFontName = family;
                textBox.FontFamily = ff;
                foreach (var block in textBox.Document.Blocks)
                    if (block is Paragraph para) foreach (var r in Runs(para.Inlines)) r.ClearValue(TextElement.FontFamilyProperty);
            }
            PositionTextBox();
            textBox.Focus();
        }

        void Toggle(DependencyProperty prop, object on, object off)
        {
            if (textBox == null) return;
            var cur = textBox.Selection.GetPropertyValue(prop);
            textBox.Selection.ApplyPropertyValue(prop, Equals(cur, on) ? off : on);
        }

        void ToggleDeco(TextDecorationLocation loc)
        {
            if (textBox == null) return;
            var cur = textBox.Selection.GetPropertyValue(Inline.TextDecorationsProperty) as TextDecorationCollection;
            bool has = cur != null && cur.Any(d => d.Location == loc);
            var n = new TextDecorationCollection();
            if (cur != null) foreach (var d in cur) if (d.Location != loc) n.Add(d);
            if (!has) n.Add(loc == TextDecorationLocation.Underline ? TextDecorations.Underline[0] : TextDecorations.Strikethrough[0]);
            textBox.Selection.ApplyPropertyValue(Inline.TextDecorationsProperty, n);
        }

        void LoadDocument(FlowDocument doc, Annotation a)
        {
            doc.Blocks.Clear();
            var text = a.Text ?? "";
            var lines = text.Split('\n');
            int pos = 0;
            foreach (var line in lines)
            {
                var para = new Paragraph { Margin = new Thickness(0) };
                int i = 0;
                while (i < line.Length)
                {
                    int abs = pos + i;
                    var span = a.Spans.FirstOrDefault(s => abs >= s.Start && abs < s.Start + s.Length);
                    int end = line.Length;
                    foreach (var s in a.Spans)
                    {
                        if (s.Start > abs && s.Start - pos < end) end = s.Start - pos;
                        if (s.Start <= abs && s.Start + s.Length > abs && s.Start + s.Length - pos < end) end = s.Start + s.Length - pos;
                    }
                    end = Math.Max(i + 1, Math.Min(line.Length, end));
                    var run = new Run(line.Substring(i, end - i));
                    if (span != null)
                    {
                        if (span.Bold.HasValue) run.FontWeight = span.Bold.Value ? FontWeights.Bold : FontWeights.Normal;
                        if (span.Italic.HasValue) run.FontStyle = span.Italic.Value ? FontStyles.Italic : FontStyles.Normal;
                        var deco = new TextDecorationCollection();
                        if (span.Underline) deco.Add(TextDecorations.Underline[0]);
                        if (span.Strike) deco.Add(TextDecorations.Strikethrough[0]);
                        if (deco.Count > 0) run.TextDecorations = deco;
                        if (!string.IsNullOrEmpty(span.Color)) run.Foreground = new SolidColorBrush(Theme.FromHexString(span.Color));
                        if (!string.IsNullOrEmpty(span.Font)) run.FontFamily = new FontFamily(span.Font);
                        if (span.Size.HasValue && span.Size.Value > 1) run.FontSize = Math.Max(1, span.Size.Value * Zoom);
                    }
                    para.Inlines.Add(run);
                    i = end;
                }
                doc.Blocks.Add(para);
                pos += line.Length + 1;
            }
        }

        static IEnumerable<Run> Runs(InlineCollection inlines)
        {
            foreach (var il in inlines)
            {
                if (il is Run r) yield return r;
                else if (il is Span sp) foreach (var x in Runs(sp.Inlines)) yield return x;
                else if (il is LineBreak) yield return new Run("\n");
            }
        }

        public void CommitText()
        {
            if (editing == null || textBox == null) return;
            var a = editing;
            var baseColor = EditorRender.TextColor(a);
            string baseFamily = textBox.FontFamily?.Source;
            double baseSize = textBox.FontSize;
            var sb = new System.Text.StringBuilder();
            var spans = new List<TextSpan>();
            bool firstPara = true;
            foreach (var block in textBox.Document.Blocks)
            {
                if (!(block is Paragraph para)) continue;
                if (!firstPara) sb.Append('\n');
                firstPara = false;
                foreach (var run in Runs(para.Inlines))
                {
                    string t = run.Text ?? "";
                    if (t.Length == 0) continue;
                    int start = sb.Length;
                    sb.Append(t);
                    if (t == "\n") continue;
                    var span = new TextSpan { Start = start, Length = t.Length };
                    bool any = false;
                    if (run.FontWeight.ToOpenTypeWeight() < 550) { span.Bold = false; any = true; }
                    if (run.FontStyle == FontStyles.Italic) { span.Italic = true; any = true; }
                    var deco = run.TextDecorations;
                    if (deco != null && deco.Any(d => d.Location == TextDecorationLocation.Underline)) { span.Underline = true; any = true; }
                    if (deco != null && deco.Any(d => d.Location == TextDecorationLocation.Strikethrough)) { span.Strike = true; any = true; }
                    if (run.Foreground is SolidColorBrush fb && fb.Color != baseColor) { span.Color = Theme.ToHex(fb.Color); any = true; }
                    if (run.FontFamily != null && run.FontFamily.Source != baseFamily) { span.Font = run.FontFamily.Source; any = true; }
                    if (Math.Abs(run.FontSize - baseSize) > 0.05) { span.Size = run.FontSize / Zoom; any = true; }
                    if (any) spans.Add(span);
                }
            }
            string text = sb.ToString().TrimEnd('\n', '\r');
            Children.Remove(textBox);
            if (formatBar != null) Children.Remove(formatBar);
            textBox = null; formatBar = null;
            editing = null;
            hiddenId = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                m.Annotations.Remove(a);
                if (m.SelectedId == a.Id) m.SelectedId = null;
            }
            else
            {
                a.Text = text;
                a.Spans = spans.Where(s => s.Start < text.Length).ToList();
                // Globo: nace con su colita (el punto verde la mueve).
                if (a.TextStyle == TextStyle.Bubble && a.Control == null) a.Control = EditorModel.DefaultBubbleTip(a);
                m.Select(a.Id);
            }
            m.Notify();
            SelectionChanged?.Invoke();
            Focus();
        }
    }
}
