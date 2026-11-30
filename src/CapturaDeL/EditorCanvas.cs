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
        string drag;            // "draw","move","resize:xx","start","end","control","rotate","crop:xx","pan"
        Point downScreen, downImg, lastImg;
        Annotation orig;
        Rect origCrop;
        Vector origOffset;
        double rotateStartAngle;
        bool moved;

        // Texto
        RichTextBox textBox;
        Border formatBar;
        Annotation editing;
        Guid? hiddenId;

        public bool IsEditingText => editing != null;

        public EditorCanvas(EditorModel model)
        {
            m = model;
            Background = Brushes.Transparent;
            ClipToBounds = true;
            Focusable = true;
            FocusVisualStyle = null;
            overlayHost.Child = overlay;
            Children.Add(sceneHost);
            Children.Add(overlayHost);
            m.Changed += Redraw;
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

        /// <summary>Menú de una capa: el mismo en el lienzo (clic derecho) y en el panel de Capas.</summary>
        public ContextMenu LayerMenu(Annotation a, bool fromCanvas)
        {
            var menu = new ContextMenu();
            void Item(string title, Action act)
            {
                var it = new MenuItem { Header = title };
                it.Click += (s, e) => { act(); SelectionChanged?.Invoke(); Redraw(); };
                menu.Items.Add(it);
            }
            if (fromCanvas) Item("Duplicar", () => { m.SelectedId = a.Id; m.Duplicate(); });
            Item("Traer al frente", () => { m.SelectedId = a.Id; m.BringToFront(a.Id); });
            Item("Enviar al fondo", () => { m.SelectedId = a.Id; m.SendToBack(a.Id); });
            menu.Items.Add(new Separator());
            if (!fromCanvas) Item(a.Hidden ? "Mostrar" : "Ocultar", () => m.ToggleHidden(a.Id));
            Item("Eliminar", () => m.Delete(a.Id));
            return menu;
        }

        // ---------- Vista ----------

        double DpiScale => Win.Scale(this);

        public void FitToWindow()
        {
            Fit = true;
            var L = m.Layout();
            double aw = Math.Max(50, ActualWidth - 48), ah = Math.Max(50, ActualHeight - 48);
            double z = Math.Min(aw / L.Size.Width, ah / L.Size.Height);
            Zoom = Math.Min(z, 1.0 / DpiScale);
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
        Point ToImage(Point screen) { var L = m.Layout(); var s = ToScene(screen); return new Point(s.X - L.Origin.X, s.Y - L.Origin.Y); }
        Point ToScreen(Point img) { var L = m.Layout(); return new Point((img.X + L.Origin.X) * Zoom + offset.X, (img.Y + L.Origin.Y) * Zoom + offset.Y); }

        // ---------- Dibujo ----------

        public void Redraw()
        {
            if (ActualWidth <= 0) return;
            if (Fit && drag == null)
            {
                var L = m.Layout();
                double aw = Math.Max(50, ActualWidth - 48), ah = Math.Max(50, ActualHeight - 48);
                Zoom = Math.Min(Math.Min(aw / L.Size.Width, ah / L.Size.Height), 1.0 / DpiScale);
                Center();
            }
            else if (drag == null) ClampOffset();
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

        void DrawOverlay()
        {
            using var dc = overlay.RenderOpen();
            if (m.CropMode)
            {
                var r = m.CropDraft;
                foreach (var p in BoxHandles(r).Values) DrawHandle(dc, ToScreen(p), true);
                var a = ToScreen(r.TopLeft); var b = ToScreen(r.BottomRight);
                Label(dc, $"{(int)r.Width} × {(int)r.Height}", new Point(a.X, Math.Max(4, a.Y - 26)));
                return;
            }
            var s = m.Selected;
            if (s == null || editing != null) return;
            var box = s.FrameBox;
            if (s.Tool is Tool.Arrow or Tool.Line)
            {
                DrawHandle(dc, ToScreen(s.Start), false);
                DrawHandle(dc, ToScreen(s.End), false);
                if (s.IsCurved) DrawHandle(dc, ToScreen(s.CurveMid), true, Theme.Hex(0xFF9F6E));
            }
            else
            {
                var pts = new[] { box.TopLeft, box.TopRight, box.BottomRight, box.BottomLeft }.Select(p => ToScreen(s.ToWorld(p))).ToArray();
                var g = new StreamGeometry();
                using (var c = g.Open()) { c.BeginFigure(pts[0], false, true); c.PolyLineTo(pts.Skip(1).ToList(), true, false); }
                dc.DrawGeometry(null, SelPen, g);
                if (Resizable(s)) foreach (var p in BoxHandles(box).Values) DrawHandle(dc, ToScreen(s.ToWorld(p)), true);
            }
            if (s.CanRotate && s.Tool != Tool.Line && s.Tool != Tool.Arrow)
            {
                var knob = KnobScreen(s);
                var top = ToScreen(s.ToWorld(new Point(box.X + box.Width / 2, box.Y)));
                dc.DrawLine(new Pen(Theme.Accent, 1), top, knob);
                dc.DrawEllipse(Brushes.White, HandlePen, knob, 7, 7);
                dc.DrawEllipse(Theme.Accent, null, knob, 2.5, 2.5);
            }
            if (drag == "rotate")
            {
                var k = KnobScreen(s);
                Label(dc, $"{Math.Round(NormalizeAngle(s.Rotation), 1)}°", new Point(k.X + 14, k.Y - 12));
            }
        }

        void Label(DrawingContext dc, string t, Point p)
        {
            var ft = new FormattedText(t, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11.5, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawRoundedRectangle(Theme.Brush(0x000000, 180), null, new Rect(p.X, p.Y, ft.Width + 12, ft.Height + 6), 6, 6);
            dc.DrawText(ft, new Point(p.X + 6, p.Y + 3));
        }

        static void DrawHandle(DrawingContext dc, Point p, bool square, Color? fill = null)
        {
            var b = fill.HasValue ? new SolidColorBrush(fill.Value) : Brushes.White;
            if (square) dc.DrawRoundedRectangle(b, HandlePen, new Rect(p.X - 4.5, p.Y - 4.5, 9, 9), 2, 2);
            else dc.DrawEllipse(b, HandlePen, p, 5.5, 5.5);
        }

        static bool Resizable(Annotation a) => a.Tool is Tool.Rect or Tool.FilledRect or Tool.Ellipse or Tool.Pixelate or Tool.Spotlight or Tool.Image;

        static Dictionary<string, Point> BoxHandles(Rect r) => new Dictionary<string, Point>
        {
            ["lt"] = r.TopLeft, ["rt"] = r.TopRight, ["lb"] = r.BottomLeft, ["rb"] = r.BottomRight,
            ["t"] = new Point(r.X + r.Width / 2, r.Y), ["b"] = new Point(r.X + r.Width / 2, r.Bottom),
            ["l"] = new Point(r.X, r.Y + r.Height / 2), ["r"] = new Point(r.Right, r.Y + r.Height / 2),
        };

        Point KnobScreen(Annotation s)
        {
            var box = s.FrameBox;
            var top = s.ToWorld(new Point(box.X + box.Width / 2, box.Y));
            var c = s.ToWorld(new Point(box.X + box.Width / 2, box.Y + box.Height / 2));
            var dir = top - c;
            if (dir.Length < 0.001) dir = new Vector(0, -1);
            dir.Normalize();
            var ts = ToScreen(top);
            return ts + dir * 26;
        }

        static double NormalizeAngle(double a)
        {
            a %= 360;
            if (a > 180) a -= 360;
            if (a <= -180) a += 360;
            return a;
        }

        // ---------- Ratón ----------

        string HandleAtScreen(Point p)
        {
            const double tol = 8;
            if (m.CropMode)
            {
                foreach (var kv in BoxHandles(m.CropDraft)) if ((ToScreen(kv.Value) - p).Length <= tol) return "crop:" + kv.Key;
                var a = ToScreen(m.CropDraft.TopLeft); var b = ToScreen(m.CropDraft.BottomRight);
                if (new Rect(a, b).Contains(p)) return "crop:move";
                return null;
            }
            var s = m.Selected;
            if (s == null) return null;
            if (s.CanRotate && s.Tool != Tool.Line && s.Tool != Tool.Arrow && (KnobScreen(s) - p).Length <= tol + 2) return "rotate";
            if (s.Tool is Tool.Arrow or Tool.Line)
            {
                if ((ToScreen(s.Start) - p).Length <= tol) return "start";
                if ((ToScreen(s.End) - p).Length <= tol) return "end";
                if (s.IsCurved && (ToScreen(s.CurveMid) - p).Length <= tol) return "control";
                return null;
            }
            if (Resizable(s))
                foreach (var kv in BoxHandles(s.FrameBox))
                    if ((ToScreen(s.ToWorld(kv.Value)) - p).Length <= tol) return "resize:" + kv.Key;
            return null;
        }

        Annotation HitTest(Point img, bool generous)
        {
            double tol = 6 / Zoom;
            for (int i = m.Annotations.Count - 1; i >= 0; i--)
            {
                var a = m.Annotations[i];
                if (a.Hidden) continue;
                if (a.Hits(img, tol, generous || a.Tool is Tool.Text or Tool.Counter or Tool.FilledRect or Tool.Image or Tool.Pixelate)) return a;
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
            if (e.ChangedButton == MouseButton.Middle || (e.ChangedButton == MouseButton.Left && Keyboard.IsKeyDown(Key.Space)))
            {
                drag = "pan"; origOffset = offset; CaptureMouse(); return;
            }
            if (e.ChangedButton == MouseButton.Right)
            {
                // Clic derecho sobre un objeto: menú con Duplicar, Traer al frente, Enviar al fondo y Eliminar.
                if (m.CropMode || editing != null) return;
                var hitR = HitTest(downImg, true);
                if (hitR == null) return;
                m.SelectedId = hitR.Id;
                SyncOptionsFrom(hitR);
                SelectionChanged?.Invoke();
                Redraw();
                var menu = LayerMenu(hitR, true);
                menu.PlacementTarget = this;
                menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
                menu.IsOpen = true;
                e.Handled = true;
                return;
            }
            if (e.ChangedButton != MouseButton.Left) return;
            if (editing != null) { CommitText(); return; }

            if (m.CropMode)
            {
                var h = HandleAtScreen(p);
                if (h != null) { drag = h; origCrop = m.CropDraft; m.FrozenExtent = m.CanvasExtent; CaptureMouse(); }
                return;
            }

            // Doble clic en un texto: editarlo.
            if (e.ClickCount == 2)
            {
                var hitText = HitTest(downImg, true);
                if (hitText != null && hitText.Tool == Tool.Text) { BeginTextEdit(hitText, false); return; }
            }

            var handle = HandleAtScreen(p);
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

            var hit = HitTest(downImg, m.Tool == Tool.Select);
            bool takeHit = hit != null && (m.Tool == Tool.Select || hit.Id == m.SelectedId || (hit.Tool == m.Tool && m.Tool != Tool.Pencil && m.Tool != Tool.Highlighter && m.Tool != Tool.Counter));
            if (takeHit)
            {
                m.SelectedId = hit.Id;
                SyncOptionsFrom(hit);
                m.PushUndo();
                orig = hit.Clone();
                drag = "move";
                m.FrozenExtent = m.CanvasExtent;
                CaptureMouse();
                SelectionChanged?.Invoke();
                Redraw();
                return;
            }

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
                m.Add(a);
                BeginTextEdit(a, true);
                return;
            }
            if (m.Tool == Tool.Counter)
            {
                var a = m.NewAnnotation(Tool.Counter, downImg);
                m.Add(a);
                m.SelectedId = a.Id;
                SelectionChanged?.Invoke();
                Redraw();
                return;
            }
            draft = m.NewAnnotation(m.Tool, downImg);
            drag = "draw";
            m.FrozenExtent = m.CanvasExtent;
            CaptureMouse();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p = e.GetPosition(this);
            if (drag == null)
            {
                string h = editing == null ? HandleAtScreen(p) : null;
                Cursor = h switch
                {
                    "rotate" => Cursors.Hand,
                    "start" or "end" or "control" => Cursors.SizeAll,
                    "resize:l" or "resize:r" or "crop:l" or "crop:r" => Cursors.SizeWE,
                    "resize:t" or "resize:b" or "crop:t" or "crop:b" => Cursors.SizeNS,
                    "resize:lt" or "resize:rb" or "crop:lt" or "crop:rb" => Cursors.SizeNWSE,
                    "resize:rt" or "resize:lb" or "crop:rt" or "crop:lb" => Cursors.SizeNESW,
                    "crop:move" => Cursors.SizeAll,
                    _ => !InEditArea(p) ? Cursors.Arrow : m.Tool == Tool.Select ? (HitTest(ToImage(p), true) != null ? Cursors.SizeAll : Cursors.Arrow) : (m.Tool == Tool.Text ? Cursors.IBeam : Cursors.Cross),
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
                    UpdateDraft(img, shift);
                    break;
                case "move":
                    {
                        var s = m.Selected; if (s == null) break;
                        var d = img - lastImg;
                        s.Move(d.X, d.Y);
                        break;
                    }
                case "start":
                case "end":
                    {
                        var s = m.Selected; if (s == null) break;
                        var other = drag == "start" ? s.End : s.Start;
                        var q = shift ? Snap45(other, img) : img;
                        if (drag == "start") s.Start = q; else s.End = q;
                        break;
                    }
                case "control":
                    {
                        var s = m.Selected; if (s == null) break;
                        // El tirador está en el punto medio de la curva: control = 2·medio − (inicio+fin)/2
                        s.Control = new Point(2 * img.X - (s.Start.X + s.End.X) / 2, 2 * img.Y - (s.Start.Y + s.End.Y) / 2);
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
                    if (drag.StartsWith("resize:")) ResizeSelected(drag.Substring(7), img, shift);
                    else if (drag.StartsWith("crop:")) ResizeCrop(drag.Substring(5), img, shift);
                    break;
            }
            lastImg = img;
            m.Notify();
        }

        protected override void OnMouseUp(MouseButtonEventArgs e)
        {
            if (drag == null) return;
            ReleaseMouseCapture();
            string d = drag;
            drag = null;
            m.FrozenExtent = null;
            if (d == "draw" && draft != null)
            {
                var a = draft;
                draft = null;
                bool isStroke = a.Tool == Tool.Pencil || a.Tool == Tool.Highlighter;
                bool tiny = isStroke ? (a.Points.Count < 2 && !moved) : (a.End - a.Start).Length < 3;
                if (!tiny)
                {
                    bool invert = Settings.Current.InvertArrow ^ ((Keyboard.Modifiers & ModifierKeys.Alt) != 0);
                    if (a.Tool == Tool.Arrow && invert) { var t = a.Start; a.Start = a.End; a.End = t; }
                    if (a.Tool == Tool.Arrow && a.ArrowStyle == ArrowStyle.Curved) a.Control = Annotation.DefaultControl(a.Start, a.End);
                    if (a.Tool is Tool.Rect or Tool.FilledRect or Tool.Ellipse or Tool.Pixelate or Tool.Spotlight)
                    {
                        var r = a.Rect; a.Start = r.TopLeft; a.End = r.BottomRight;
                    }
                    m.Add(a);
                    m.SelectedId = a.Id;
                    SelectionChanged?.Invoke();
                }
            }
            else if ((d == "move" || d.StartsWith("resize") || d == "rotate" || d == "start" || d == "end" || d == "control") && !moved)
            {
                // Solo un clic: se descarta el punto de deshacer vacío.
                m.DiscardUndo();
            }
            if (d.StartsWith("resize"))
            {
                var s = m.Selected;
                if (s != null) { var r = s.Rect; s.Start = r.TopLeft; s.End = r.BottomRight; }
            }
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
            var r = orig.Rect;
            double l = r.Left, t = r.Top, rr = r.Right, b = r.Bottom;
            if (h.Contains('l')) l = local.X;
            if (h.Contains('r')) rr = local.X;
            if (h.Contains('t')) t = local.Y;
            if (h.Contains('b')) b = local.Y;
            if (shift && h.Length == 2 && r.Height > 0)
            {
                double ratio = r.Width / r.Height;
                double w = Math.Abs(rr - l), hh = Math.Abs(b - t);
                if (w / Math.Max(1, hh) > ratio) w = hh * ratio; else hh = w / ratio;
                if (h.Contains('l')) l = rr - w * Math.Sign(rr - l == 0 ? 1 : rr - l); else rr = l + w * Math.Sign(rr - l == 0 ? 1 : rr - l);
                if (h.Contains('t')) t = b - hh * Math.Sign(b - t == 0 ? 1 : b - t); else b = t + hh * Math.Sign(b - t == 0 ? 1 : b - t);
            }
            s.Start = new Point(l, t);
            s.End = new Point(rr, b);
        }

        void ResizeCrop(string h, Point img, bool shift)
        {
            var r = origCrop;
            double W = m.Image.PixelWidth, H = m.Image.PixelHeight;
            if (h == "move")
            {
                var d = img - downImg;
                r.X = Math.Max(0, Math.Min(W - r.Width, origCrop.X + d.X));
                r.Y = Math.Max(0, Math.Min(H - r.Height, origCrop.Y + d.Y));
                m.CropDraft = r;
                return;
            }
            double l = r.Left, t = r.Top, rr = r.Right, b = r.Bottom;
            double x = Math.Max(0, Math.Min(W, img.X)), y = Math.Max(0, Math.Min(H, img.Y));
            if (h.Contains('l')) l = Math.Min(x, rr - 4);
            if (h.Contains('r')) rr = Math.Max(x, l + 4);
            if (h.Contains('t')) t = Math.Min(y, b - 4);
            if (h.Contains('b')) b = Math.Max(y, t + 4);
            var ratio = ToolInfo.Value(m.CropRatio, new Size(m.Original.PixelWidth, m.Original.PixelHeight));
            if (ratio.HasValue)
            {
                double w = rr - l, hh = b - t;
                if (h == "t" || h == "b") w = hh * ratio.Value; else hh = w / ratio.Value;
                if (h.Contains('l')) l = rr - w; else rr = l + w;
                if (h.Contains('t')) t = b - hh; else b = t + hh;
            }
            m.CropDraft = Rect.Intersect(new Rect(new Point(l, t), new Point(rr, b)), new Rect(0, 0, W, H));
        }

        public void SyncOptionsFrom(Annotation a)
        {
            if (ToolInfo.UsesColor(a.Tool)) m.Color = a.Color;
            if (ToolInfo.UsesWidth(a.Tool)) m.WidthPt = Math.Round(a.Width / m.Scale, 1);
            if (a.Tool == Tool.Text) { m.FontSizePt = Math.Round(a.FontSize / m.Scale); m.TextStyle = a.TextStyle; }
            if (a.Tool == Tool.Arrow) m.ArrowStyle = a.ArrowStyle;
            if (a.Tool == Tool.Pixelate) { m.BlurMode = a.BlurMode; m.BlurIntensity = a.Intensity; }
            if (a.Tool == Tool.Spotlight) { m.SpotShape = a.SpotShape; m.SpotIntensity = a.Intensity; m.SpotRadius = Math.Round(a.Radius / m.Scale); }
        }

        public void Nudge(double dx, double dy)
        {
            var s = m.Selected;
            if (s == null) return;
            m.PushUndo();
            s.Move(dx, dy);
            m.Notify();
        }

        // ---------- Texto ----------

        public void BeginTextEdit(Annotation a, bool isNew)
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
                FontFamily = EditorRender.FamilyFor(a.TextStyle),
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(EditorRender.TextColor(a)),
                CaretBrush = new SolidColorBrush(a.TextStyle == TextStyle.Outlined ? a.Color : EditorRender.TextColor(a)),
                MinWidth = 40,
            };
            tb.Document.PagePadding = new Thickness(0);
            tb.Document.LineHeight = double.NaN;
            LoadDocument(tb.Document, a);
            if (ToolInfo.HasBox(a.TextStyle))
                tb.Background = new SolidColorBrush(a.Color);
            if (a.TextStyle == TextStyle.Outlined)
                tb.Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 0, BlurRadius = 3, Color = a.Color, Opacity = 1 };
            tb.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0) { e.Handled = true; CommitText(); }
                else if (e.Key == Key.Escape) { e.Handled = true; CommitText(); }
                else if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
                {
                    if (e.Key == Key.B) { e.Handled = true; Toggle(TextElement.FontWeightProperty, FontWeights.Bold, FontWeights.Normal); }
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
                if (isNew) tb.CaretPosition = tb.Document.ContentEnd;
                else tb.SelectAll();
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
                    if (run.FontWeight != FontWeights.Bold) { span.Bold = false; any = true; }
                    if (run.FontStyle == FontStyles.Italic) { span.Italic = true; any = true; }
                    var deco = run.TextDecorations;
                    if (deco != null && deco.Any(d => d.Location == TextDecorationLocation.Underline)) { span.Underline = true; any = true; }
                    if (deco != null && deco.Any(d => d.Location == TextDecorationLocation.Strikethrough)) { span.Strike = true; any = true; }
                    if (run.Foreground is SolidColorBrush fb && fb.Color != baseColor) { span.Color = Theme.ToHex(fb.Color); any = true; }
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
                m.SelectedId = a.Id;
            }
            m.Notify();
            SelectionChanged?.Invoke();
            Focus();
        }
    }
}
