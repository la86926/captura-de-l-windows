using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace CapturaDeL
{
    /// <summary>Paleta flotante del clic derecho (y la que aparece al crear una figura): colores, opciones y acciones.
    /// Se mueve tomándola de la rayita de arriba; se cierra con la ✕, con Esc o con un clic fuera.</summary>
    public class QuickPalette : Window
    {
        public static QuickPalette Current { get; private set; }

        readonly EditorModel m;
        readonly EditorCanvas canvas;
        readonly Guid id;
        readonly bool actions;
        readonly StackPanel body = new StackPanel();
        readonly Window owner;
        bool targetBox;
        bool interacting;
        bool closing;

        const double Swatch = 24, Gap = 8;
        static double InnerWidth => 5 * Swatch + 4 * Gap;

        Annotation A => m.Annotations.FirstOrDefault(a => a.Id == id);

        public static void Show(Window owner, EditorModel m, EditorCanvas canvas, Guid id, bool actions, Rect anchorPx)
        {
            Current?.ClosePalette();
            var p = new QuickPalette(owner, m, canvas, id, actions);
            Current = p;
            p.Place(anchorPx);
            p.Show();
        }

        public static void CloseCurrent() => Current?.ClosePalette();

        QuickPalette(Window owner, EditorModel m, EditorCanvas canvas, Guid id, bool actions)
        {
            this.owner = owner; this.m = m; this.canvas = canvas; this.id = id; this.actions = actions;
            Owner = owner;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            FontFamily = Theme.Font;
            UseLayoutRounding = true;
            Opacity = 0;

            // Rayita para moverla (arriba, al centro) y ✕ para cerrar (arriba, a la derecha).
            var chrome = new Grid { Height = 22 };
            var handle = new Border { Width = 70, Height = 22, Background = Brushes.Transparent, Cursor = Cursors.SizeAll, HorizontalAlignment = HorizontalAlignment.Center };
            handle.Child = new Border { Width = 36, Height = 4, CornerRadius = new CornerRadius(2), Background = Theme.Brush(0x000000, 50), VerticalAlignment = VerticalAlignment.Center };
            handle.MouseLeftButtonDown += (s, e) => { try { DragMove(); } catch { } e.Handled = true; };
            chrome.Children.Add(handle);
            var close = new Button { Style = Theme.Style("IconBtn"), Width = 22, Height = 22, HorizontalAlignment = HorizontalAlignment.Right, Content = Icons.Make("close", 11, Theme.TextSoft, 2.2) };
            close.Click += (s, e) => ClosePalette();
            chrome.Children.Add(close);

            var root = new StackPanel();
            root.Children.Add(chrome);
            root.Children.Add(body);
            body.Width = InnerWidth;
            body.Margin = new Thickness(12, 2, 12, 12);
            Content = new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(14),
                BorderBrush = Theme.Brush(0x000000, 22),
                BorderThickness = new Thickness(1),
                Effect = UI.Shadow(18, 0.2, 3),
                Margin = new Thickness(14),
                Padding = new Thickness(4, 4, 4, 0),
                Child = root,
                Cursor = Cursors.Arrow,
            };

            Rebuild();
            m.OptionsChanged += OnModel;
            owner.PreviewMouseDown += OnOwnerClick;
            owner.Deactivated += OnOwnerDeactivated;
            owner.LocationChanged += (s, e) => { };
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { ClosePalette(); e.Handled = true; }
                else if (e.Key == Key.W && Keyboard.Modifiers == ModifierKeys.Control && owner is EditorWindow ew)
                {
                    ClosePalette(); e.Handled = true;
                    if (m.CropMode) m.CancelCrop();
                    ew.Park(true);
                }
            };
            Closed += (s, e) => Detach();
            Loaded += (s, e) =>
            {
                BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(150)));
            };
        }

        void Place(Rect anchorPx)
        {
            // A la derecha del elemento; si no cabe, a la izquierda; siempre dentro de la pantalla.
            double dpi = Win.Scale(owner);
            var content = (FrameworkElement)Content;
            content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var size = content.DesiredSize;
            var scr = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)anchorPx.X, (int)anchorPx.Y)).WorkingArea;
            double sl = scr.Left / dpi, st = scr.Top / dpi, sr = scr.Right / dpi, sb = scr.Bottom / dpi;
            var a = new Rect(anchorPx.X / dpi, anchorPx.Y / dpi, anchorPx.Width / dpi, anchorPx.Height / dpi);
            double x = a.Right + 10 - 14;
            if (x + size.Width > sr - 8) x = a.Left - size.Width - 10 + 14;
            x = Math.Max(sl + 8 - 14, Math.Min(sr - size.Width + 14 - 8, x));
            double y = a.Top + a.Height / 2 - size.Height / 2;
            y = Math.Max(st + 8 - 14, Math.Min(sb - size.Height + 14 - 8, y));
            Left = x; Top = y;
        }

        void OnOwnerClick(object sender, MouseButtonEventArgs e)
        {
            // Clic fuera de la paleta (en el editor): se cierra; el clic sigue su camino.
            if (!closing) Dispatcher.BeginInvoke(new Action(ClosePalette));
        }

        void OnOwnerDeactivated(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (closing || interacting) return;
                if (IsActive) return;
                var act = Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
                if (act == null || (act != this && act != owner)) ClosePalette();
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        void OnModel()
        {
            if (closing) return;
            if (A == null) { ClosePalette(); return; }
            if (interacting) return;
            Rebuild();
        }

        void Detach()
        {
            m.OptionsChanged -= OnModel;
            owner.PreviewMouseDown -= OnOwnerClick;
            owner.Deactivated -= OnOwnerDeactivated;
            if (Current == this) Current = null;
        }

        public void ClosePalette()
        {
            if (closing) return;
            closing = true;
            Detach();
            try { Close(); } catch { }
        }

        void EnsureSelected() { if (!m.IsSelected(id)) m.SelectOnly(id); }

        // ---------- Contenido ----------

        void Rebuild()
        {
            var a = A;
            body.Children.Clear();
            if (a == null) return;
            bool hasBox = a.Tool == Tool.Text && ToolInfo.HasBackdrop(a.TextStyle);
            if (!hasBox) targetBox = false;
            bool usesColor = ToolInfo.UsesColor(a.Tool);

            if (hasBox)
            {
                body.Children.Add(TargetSwitch(a.TextStyle == TextStyle.Outlined ? "Contorno" : "Fondo"));
                var auto = new Button { Style = Theme.Style("Pill"), Content = "Automático", FontSize = 11.5, Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
                if (a.BoxColor == null) auto.Background = Theme.AccentSoft;
                auto.Click += (s, e) => { EnsureSelected(); m.SetTextBoxColor(null); };
                auto.Opacity = targetBox ? 1 : 0;
                auto.IsHitTestVisible = targetBox;
                body.Children.Add(auto);
            }
            if (usesColor)
            {
                Color? cur = targetBox ? a.BoxColor : a.Color;
                body.Children.Add(Space(hasBox ? 8 : 0));
                body.Children.Add(ColorGrid(Theme.NamedColors.Select(n => Theme.ToHex(Theme.Hex(n.hex))).ToList(), cur, false));
                if (m.CustomColors.Count > 0)
                {
                    body.Children.Add(Caption("Mis colores"));
                    body.Children.Add(ColorGrid(m.CustomColors.ToList(), cur, true));
                }
            }
            if (ToolInfo.CanFill(a.Tool))
            {
                // Relleno: rectángulo ↔ rectángulo relleno; elipse, polígono y estrella con o sin relleno.
                bool on = m.IsFilled(id);
                string icon = a.Tool switch { Tool.Ellipse => "ellipse", Tool.Polygon => "polygon", Tool.Star => on ? "star7Fill" : "star7", _ => on ? "filledRect" : "rect" };
                body.Children.Add(Space(10));
                body.Children.Add(ToggleRow(on, icon, "Relleno", () => { EnsureSelected(); m.ToggleFill(id); }));
            }
            if (usesColor)
            {
                body.Children.Add(Space(10));
                body.Children.Add(AddColorButton());
                body.Children.Add(EyedropperButton());
                // El código del color, para copiarlo.
                body.Children.Add(EditorWindow.HexRow(targetBox ? a.BoxColor : a.Color, c => m.CopyHex(c)));
            }
            if (ToolInfo.UsesWidth(a.Tool) && a.Tool != Tool.Magnifier && a.Tool != Tool.Counter)
            {
                // Grosor del trazo, el mismo de la barra de arriba, a la mano.
                body.Children.Add(PaletteSlider("width", "Grosor", 1, 20, m.WidthPt, v => { EnsureSelected(); m.SetWidth(Math.Round(v)); }, true));
            }
            Sliders(a);
            if (ToolInfo.HasShadow(a.Tool))
            {
                // Sombra: quitarla o ponerla, y cuánta (100 % = la de siempre).
                bool sh = a.Shadow > 0.01;
                body.Children.Add(ToggleRow(sh, "shadow", "Sombra", () => { EnsureSelected(); m.SetShadow(sh ? 0 : 1); Rebuild(); }));
                if (sh) body.Children.Add(PaletteSlider("shadow", "Cantidad", 0, 2, a.Shadow, v => { EnsureSelected(); m.SetShadow(v); }, percent: true));
            }
            if (a.CanScale && a.Tool != Tool.Magnifier)
            {
                var r = m.ShapeSizeRange;
                body.Children.Add(PaletteSlider("size", "Tamaño", r.min, r.max, m.ShapeSize, v => { EnsureSelected(); m.SetShapeSize(v); }));
            }
            if (a.Tool == Tool.Line && a.Points.Count > 0)
            {
                body.Children.Add(Space(10));
                body.Children.Add(ToggleRow(false, "line", "Enderezar línea", () => { m.StraightenLine(a.Id); }));
            }
            if (a.Tool == Tool.Text)
            {
                // Tipo de letra de todo el texto.
                body.Children.Add(Space(10));
                FrameworkElement fontRow = null;
                fontRow = ToggleRow(false, "text", "Tipo de letra: " + (a.FontName ?? "Predeterminada"), () =>
                    EditorWindow.ShowFontMenu(fontRow, a.FontName, f => { EnsureSelected(); m.SetTextFont(f); Rebuild(); }));
                body.Children.Add(fontRow);
            }
            if (a.Tool == Tool.Image)
            {
                // Imagen: recortarla y fijarla como fondo (así no se mueve al dibujar encima).
                body.Children.Add(Space(10));
                var cropRow = ToggleRow(false, "crop", "Recortar imagen", () => { CloseCurrent(); m.BeginImageCrop(a.Id); });
                if (m.CropHintId == a.Id)
                {
                    // Recién agregada: «Recortar imagen» late suave para que se note.
                    var glow = new Border { CornerRadius = new CornerRadius(9), Background = Theme.Accent, Opacity = 0.08, IsHitTestVisible = false };
                    var holder = new Grid();
                    holder.Children.Add(cropRow);
                    holder.Children.Add(glow);
                    glow.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0.06, 0.26, TimeSpan.FromMilliseconds(850))
                    { AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever, EasingFunction = new System.Windows.Media.Animation.SineEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut } });
                    body.Children.Add(holder);
                }
                else body.Children.Add(cropRow);
                body.Children.Add(ToggleRow(a.Locked, "lock", "Fijar como fondo", () => { m.ToggleLock(a.Id); Rebuild(); }));
            }
            // Todo elemento se puede guardar en Favoritos, tal cual está (color, forma, ángulo…).
            if (a.Tool != Tool.Image)
            {
                body.Children.Add(Space(10));
                bool fav = m.IsFavorite(a.Id);
                body.Children.Add(ToggleRow(fav, fav ? "heartFill" : "heart", "Agregar a Favoritos", () => { EnsureSelected(); m.ToggleFavorite(a.Id); Rebuild(); }));
            }
            if (actions)
            {
                body.Children.Add(new Border { Height = 1, Background = Theme.Line, Margin = new Thickness(0, 10, 0, 10) });
                var row1 = new DockPanel { LastChildFill = false };
                row1.Children.Add(Small("paintbrush", "Copiar estilo (Ctrl+Alt+C)", () => m.CopyStyle()));
                var paste = Small("paintPaste", "Pegar estilo (Ctrl+Alt+V)", () => m.PasteStyle());
                if (m.CopiedStyle == null) { paste.IsEnabled = false; paste.Opacity = 0.35; }
                row1.Children.Add(paste);
                var lockB = Small(a.Locked ? "lockFill" : "unlock", a.Locked ? "Desbloquear (Ctrl+L)" : "Bloquear (Ctrl+L)", () => m.ToggleLock(id));
                if (a.Locked) lockB.Foreground = Theme.Accent;
                DockPanel.SetDock(lockB, Dock.Right);
                row1.Children.Add(lockB);
                if (m.CanGroup) { var g = Small("group", "Agrupar (Ctrl+G)", () => m.GroupSelection()); DockPanel.SetDock(g, Dock.Right); row1.Children.Add(g); }
                else if (a.GroupId != null) { var g = Small("ungroup", "Desagrupar (Ctrl+Mayús+G)", () => m.UngroupSelection()); DockPanel.SetDock(g, Dock.Right); row1.Children.Add(g); }
                body.Children.Add(row1);
                var row2 = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 6, 0, 0) };
                row2.Children.Add(Small("duplicate", "Duplicar", () => { m.Duplicate(); canvas.RaiseSelectionChanged(); }, 34));
                row2.Children.Add(Small("toFront", "Traer al frente", () => m.BringToFront(id), 34));
                row2.Children.Add(Small("toBack", "Enviar al fondo", () => m.SendToBack(id), 34));
                var del = Small("trash", "Eliminar", () => { m.DeleteSelected(); canvas.RaiseSelectionChanged(); ClosePalette(); }, 34);
                DockPanel.SetDock(del, Dock.Right);
                row2.Children.Add(del);
                body.Children.Add(row2);
            }
        }

        void Sliders(Annotation a)
        {
            switch (a.Tool)
            {
                case Tool.Rect:
                case Tool.FilledRect:
                    body.Children.Add(PaletteSlider("corner", "Esquinas", 0, 80, m.RectRadius, v => { EnsureSelected(); m.SetRectRadius(v); }));
                    break;
                case Tool.Stamp:
                    {
                        body.Children.Add(Space(10));
                        var wrap = new WrapPanel { Width = InnerWidth };
                        foreach (var g in Stamps.All)
                        {
                            var gg = g;
                            bool on = a.Text == g;
                            var img = new Image { Source = Stamps.Preview(g, Stamps.IsSymbol(g) ? a.Color : Colors.Black, 18), Width = 17, Height = 17 };
                            var bt = new Button { Content = img, Width = 28, Height = 28, Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand, Style = Theme.Style("IconBtn"), Background = on ? Theme.AccentSoft : Theme.Brush(0x000000, 12) };
                            bt.Click += (s, e) => { EnsureSelected(); m.SetStampGlyph(gg); Rebuild(); };
                            Soft(bt);
                            wrap.Children.Add(bt);
                        }
                        body.Children.Add(wrap);
                        body.Children.Add(PaletteSlider("size", "Tamaño", 16, 240, m.StampSizePt, v => { EnsureSelected(); m.SetStampSize(v); }));
                        break;
                    }
                case Tool.Counter:
                    body.Children.Add(Space(10));
                    body.Children.Add(ToggleRow(m.CounterArrows, "steps", "Paso a paso", () => { m.SetCounterArrows(!m.CounterArrows); Rebuild(); }));
                    if (m.CounterArrows) body.Children.Add(EditorWindow.CounterLinkOptionsFor(m, Rebuild, InnerWidth));
                    break;
                case Tool.Polygon:
                    body.Children.Add(PaletteSlider("polygon", "Lados", 3, 12, m.PolygonSides, v => { EnsureSelected(); m.SetPolygonSides(Math.Round(v)); }, true));
                    break;
                case Tool.Star:
                    body.Children.Add(PaletteSlider("star7", "Puntas", 3, 12, m.StarPoints, v => { EnsureSelected(); m.SetStarPoints(Math.Round(v)); }, true));
                    body.Children.Add(PaletteSlider("starDepth", "Profundidad", 0.2, 0.9, m.StarRatio, v => { EnsureSelected(); m.SetStarRatio(v); }));
                    break;
                case Tool.Spotlight:
                    if (a.SpotShape == SpotShape.Rounded) body.Children.Add(PaletteSlider("corner", "Esquinas", 0, 80, m.SpotRadius, v => { EnsureSelected(); m.SetSpotRadius(v); }));
                    body.Children.Add(PaletteSlider("contrast", "Oscuridad", 0, 1, m.SpotIntensity, v => { EnsureSelected(); m.SetSpotIntensity(v); }));
                    break;
                case Tool.Pixelate:
                    if (a.BlurMode != BlurMode.Blackout) body.Children.Add(PaletteSlider("contrast", "Intensidad", 0, 1, m.BlurIntensity, v => { EnsureSelected(); m.SetBlurIntensity(v); }));
                    break;
                case Tool.Magnifier:
                    {
                        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
                        foreach (SpotShape sh in Enum.GetValues(typeof(SpotShape)))
                        {
                            var s2 = sh;
                            bool on = a.SpotShape == sh;
                            var b = new Button { Style = Theme.Style("IconBtn"), Width = 30, Height = 24, Margin = new Thickness(0, 0, 6, 0), Content = Icons.Make(ToolInfo.Icon(sh), 14, on ? Theme.Accent : Theme.TextMain) };
                            b.Background = on ? Theme.AccentSoft : Theme.Brush(0x000000, 15);
                            b.Click += (s, e) => { EnsureSelected(); m.SetMagnifierShape(s2); };
                            Soft(b);
                            row.Children.Add(b);
                        }
                        body.Children.Add(row);
                        body.Children.Add(PaletteSlider("magnifier", "Aumento", 1.25, 8, m.MagnifierZoom, v => { EnsureSelected(); m.SetMagnifierZoom(v); }));
                        // Justo debajo del Aumento: el Tamaño de la lupa.
                        var sr = m.ShapeSizeRange;
                        body.Children.Add(PaletteSlider("size", "Tamaño", sr.min, sr.max, m.ShapeSize, v => { EnsureSelected(); m.SetShapeSize(v); }));
                        body.Children.Add(PaletteSlider("fillOff", "Borde", 0, 16, m.WidthPt, v => { EnsureSelected(); m.SetWidth(v); }));
                        body.Children.Add(Space(10));
                        body.Children.Add(ToggleRow(a.Control != null, "detach", "Mostrar otro lugar", () => { EnsureSelected(); m.SetMagnifierDetached(a.Control == null); }));
                        break;
                    }
                case Tool.Text:
                    if (ToolInfo.HasBox(a.TextStyle)) body.Children.Add(PaletteSlider("corner", "Esquinas", 0, 1, m.TextBoxRound, v => { EnsureSelected(); m.SetTextBoxRound(v); }));
                    else if (a.TextStyle == TextStyle.Outlined) body.Children.Add(PaletteSlider("textbox", "Contorno", 0.02, 0.2, m.TextOutline, v => { EnsureSelected(); m.SetTextOutline(v); }));
                    break;
            }
        }

        // ---------- Piezas ----------

        static FrameworkElement Space(double h) => new Border { Height = h };

        static TextBlock Caption(string t)
        {
            var x = UI.Text(t, 11, FontWeights.SemiBold, Theme.TextSoft);
            x.Margin = new Thickness(0, 10, 0, 6);
            return x;
        }

        FrameworkElement TargetSwitch(string second)
        {
            var g = new Grid { Height = 26 };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var bg = new Border { CornerRadius = new CornerRadius(8), Background = Theme.Brush(0x000000, 15) };
            Grid.SetColumnSpan(bg, 2);
            g.Children.Add(bg);
            Button Seg(string t, bool on, int col, Action act)
            {
                var b = new Button { Content = t, FontSize = 11.5, Margin = new Thickness(2), Cursor = Cursors.Hand, Foreground = on ? Theme.TextMain : Theme.TextSoft, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal };
                var tpl = new ControlTemplate(typeof(Button));
                var bd = new FrameworkElementFactory(typeof(Border));
                bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
                bd.SetValue(Border.BackgroundProperty, on ? Brushes.White : Brushes.Transparent);
                if (on) bd.SetValue(Border.EffectProperty, UI.Shadow(3, 0.12, 1));
                var cp = new FrameworkElementFactory(typeof(ContentPresenter));
                cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
                cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
                bd.AppendChild(cp);
                tpl.VisualTree = bd;
                b.Template = tpl;
                b.Click += (s, e) => act();
                Grid.SetColumn(b, col);
                return b;
            }
            g.Children.Add(Seg("Texto", !targetBox, 0, () => { targetBox = false; Rebuild(); }));
            g.Children.Add(Seg(second, targetBox, 1, () => { targetBox = true; Rebuild(); }));
            return g;
        }

        void Pick(Color c)
        {
            EnsureSelected();
            if (targetBox) m.SetTextBoxColor(c);
            else m.SetColor(c);
            // La paleta queda abierta para seguir probando colores; se cierra con la ✕ o con un clic fuera.
        }

        /// <summary>Cuadrícula de colores (5 por fila). Los propios se ordenan arrastrando y se borran con clic derecho.</summary>
        FrameworkElement ColorGrid(List<string> hexes, Color? current, bool custom)
        {
            var wrap = new WrapPanel { Width = InnerWidth + Gap };
            for (int i = 0; i < hexes.Count; i++)
            {
                var hex = hexes[i];
                var c = Theme.FromHexString(hex);
                bool sel = current.HasValue && current.Value.R == c.R && current.Value.G == c.G && current.Value.B == c.B;
                var cell = SwatchCell(c, sel);
                cell.Margin = new Thickness(0, 0, Gap, Gap);
                if (Settings.Current.ShowColorNames && !custom) UI.Tip(cell, Theme.ColorName(c), true);
                cell.MouseLeftButtonUp += (s, e) => { if (!draggingColor) Pick(c); };
                if (custom)
                {
                    var menu = new ContextMenu();
                    var del = new MenuItem { Header = "Eliminar color" };
                    del.Click += (s, e) => m.RemoveCustomColor(hex);
                    menu.Items.Add(del);
                    cell.ContextMenu = menu;
                    int idx = i;
                    cell.PreviewMouseLeftButtonDown += (s, e) => { dragHex = hex; dragStart = e.GetPosition(wrap); draggingColor = false; cell.CaptureMouse(); };
                    cell.PreviewMouseMove += (s, e) =>
                    {
                        if (dragHex != hex || e.LeftButton != MouseButtonState.Pressed) return;
                        var p = e.GetPosition(wrap);
                        if (!draggingColor && (p - dragStart).Length > 4) { draggingColor = true; interacting = true; }
                        if (draggingColor) { cell.RenderTransform = new TranslateTransform(p.X - dragStart.X, p.Y - dragStart.Y); Panel.SetZIndex(cell, 10); }
                    };
                    cell.PreviewMouseLeftButtonUp += (s, e) =>
                    {
                        cell.ReleaseMouseCapture();
                        if (draggingColor)
                        {
                            var p = e.GetPosition(wrap);
                            int col = (int)Math.Max(0, Math.Min(4, Math.Floor(p.X / (Swatch + Gap))));
                            int row = (int)Math.Max(0, Math.Floor(p.Y / (Swatch + Gap)));
                            int to = Math.Min(hexes.Count - 1, row * 5 + col);
                            interacting = false;
                            draggingColor = false;
                            dragHex = null;
                            m.MoveCustomColor(hex, to);
                            e.Handled = true;
                            return;
                        }
                        dragHex = null;
                    };
                }
                wrap.Children.Add(cell);
            }
            return wrap;
        }

        string dragHex;
        Point dragStart;
        bool draggingColor;

        /// <summary>Círculo de color con un pequeño crecimiento al pasar el puntero y un rebote al tocarlo.</summary>
        static Border SwatchCell(Color c, bool selected)
        {
            var dot = new Ellipse { Width = Swatch, Height = Swatch, Fill = new SolidColorBrush(c), Stroke = Theme.Brush(0x000000, 40), StrokeThickness = 1 };
            var grid = new Grid { Width = Swatch, Height = Swatch };
            grid.Children.Add(dot);
            if (selected)
                grid.Children.Add(new Ellipse { Width = Swatch + 6, Height = Swatch + 6, Margin = new Thickness(-3), Stroke = Theme.Accent, StrokeThickness = 2 });
            var cell = new Border { Child = grid, Background = Brushes.Transparent, Cursor = Cursors.Hand, RenderTransformOrigin = new Point(0.5, 0.5) };
            var st = new ScaleTransform(1, 1);
            grid.RenderTransform = st;
            grid.RenderTransformOrigin = new Point(0.5, 0.5);
            void To(double v, double ms)
            {
                var an = new DoubleAnimation(v, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, an);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, an);
            }
            cell.MouseEnter += (s, e) => To(1.14, 120);
            cell.MouseLeave += (s, e) => To(1, 120);
            cell.PreviewMouseLeftButtonDown += (s, e) => To(0.86, 80);
            cell.PreviewMouseLeftButtonUp += (s, e) => To(1.14, 140);
            return cell;
        }

        FrameworkElement AddColorButton()
        {
            var plus = Icons.Make("plus", 12, Theme.Accent, 2.4);
            var rt = new RotateTransform(0);
            plus.RenderTransform = rt;
            plus.RenderTransformOrigin = new Point(0.5, 0.5);
            var dot = new Grid { Width = 20, Height = 20 };
            dot.Children.Add(new Ellipse { Fill = Theme.AccentSoft });
            dot.Children.Add(plus);
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(dot);
            var t = UI.Text("Agregar color", 12, FontWeights.Medium, Theme.Accent);
            t.Margin = new Thickness(8, 0, 0, 0);
            sp.Children.Add(t);
            var b = new Button { Content = sp, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left, Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
            b.Template = FlatTemplate();
            b.MouseEnter += (s, e) => rt.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(90, TimeSpan.FromMilliseconds(200)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            b.MouseLeave += (s, e) => rt.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(200)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            b.Click += (s, e) =>
            {
                EnsureSelected();
                var a = A;
                var startC = targetBox ? (a?.BoxColor ?? Colors.White) : (a?.Color ?? m.Color);
                interacting = true;
                var dlg = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(startC.R, startC.G, startC.B) };
                bool ok = dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK;
                interacting = false;
                if (!ok) { Rebuild(); return; }
                var c = Color.FromRgb(dlg.Color.R, dlg.Color.G, dlg.Color.B);
                if (targetBox) { m.AddCustomColor(c, false); m.SetTextBoxColor(c); }
                else m.AddCustomColor(c, true);
            };
            return b;
        }

        /// <summary>Cuentagotas: el próximo clic en la captura toma su color y lo agrega a «Mis colores».</summary>
        FrameworkElement EyedropperButton()
        {
            var dot = new Grid { Width = 20, Height = 20 };
            dot.Children.Add(new Ellipse { Fill = Theme.AccentSoft });
            var ic = Icons.Make("eyedropper", 12, Theme.Accent, 2); ic.HorizontalAlignment = HorizontalAlignment.Center; ic.VerticalAlignment = VerticalAlignment.Center;
            dot.Children.Add(ic);
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(dot);
            var t = UI.Text(EditorKeys.Tip("Cuentagotas", EditorKeyAction.Eyedropper), 12, FontWeights.Medium, Theme.Accent);
            t.Margin = new Thickness(8, 0, 0, 0);
            sp.Children.Add(t);
            var b = new Button { Content = sp, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Margin = new Thickness(0, 2, 0, 0) };
            b.Template = FlatTemplate();
            b.Click += (s, e) =>
            {
                EnsureSelected();
                ClosePalette();
                m.Eyedropping = true;
                canvas.Focus();
            };
            return b;
        }

        static ControlTemplate FlatTemplate()
        {
            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            bd.SetValue(Border.PaddingProperty, new Thickness(0, 2, 0, 2));
            bd.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            tpl.VisualTree = bd;
            return tpl;
        }

        /// <summary>Fila tipo «Relleno»: ícono y texto, se pinta del color de acento cuando está activa.</summary>
        FrameworkElement ToggleRow(bool on, string icon, string title, Action click)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(Icons.Make(icon, 14, on ? Brushes.White : Theme.TextMain));
            var t = UI.Text(title, 12, FontWeights.Medium, on ? Brushes.White : Theme.TextMain);
            t.Margin = new Thickness(8, 0, 0, 0);
            sp.Children.Add(t);
            var b = new Button { Content = sp, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Stretch };
            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            bd.SetValue(Border.BackgroundProperty, on ? Theme.Accent : Theme.Brush(0x000000, 15));
            bd.SetValue(Border.PaddingProperty, new Thickness(10, 6, 10, 6));
            bd.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            tpl.VisualTree = bd;
            b.Template = tpl;
            b.Click += (s, e) => click();
            Soft(b, 1.03, 0.97);
            return b;
        }

        /// <summary>Deslizador con su ícono y su nombre (los mismos de la barra de arriba).</summary>
        FrameworkElement PaletteSlider(string icon, string title, double min, double max, double value, Action<double> set, bool count = false, bool percent = false)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            var head = new DockPanel();
            var ic = Icons.Make(icon, 11, Theme.TextSoft);
            head.Children.Add(ic);
            var t = UI.Text(title, 11, FontWeights.SemiBold, Theme.TextSoft);
            t.Margin = new Thickness(6, 0, 0, 0);
            head.Children.Add(t);
            TextBlock val = null;
            string Fmt(double v) => percent ? (int)Math.Round(v * 100) + "%" : ((int)Math.Round(v)).ToString();
            if (count || percent)
            {
                val = UI.Text(Fmt(value), 11, FontWeights.SemiBold, Theme.TextMain);
                val.HorizontalAlignment = HorizontalAlignment.Right;
                DockPanel.SetDock(val, Dock.Right);
                head.Children.Insert(0, val);
            }
            sp.Children.Add(head);
            var s = UI.Slider(min, max, Math.Max(min, Math.Min(max, value)), v => { set(v); if (val != null) val.Text = Fmt(v); }, InnerWidth);
            if (count) { s.IsSnapToTickEnabled = true; s.TickFrequency = 1; }
            s.Margin = new Thickness(0, 4, 0, 0);
            s.PreviewMouseDown += (o, e) => interacting = true;
            s.PreviewMouseUp += (o, e) => { interacting = false; Dispatcher.BeginInvoke(new Action(Rebuild), System.Windows.Threading.DispatcherPriority.Background); };
            s.LostMouseCapture += (o, e) => { if (interacting) { interacting = false; Dispatcher.BeginInvoke(new Action(Rebuild), System.Windows.Threading.DispatcherPriority.Background); } };
            sp.Children.Add(s);
            return sp;
        }

        Button Small(string icon, string tip, Action run, double width = 28)
        {
            var b = new Button { Style = Theme.Style("IconBtn"), Width = width, Height = 26, Margin = new Thickness(0, 0, 6, 0), Content = Icons.Make(icon, 14) };
            b.Background = Theme.Brush(0x000000, 15);
            UI.Tip(b, tip);
            b.Click += (s, e) => { EnsureSelected(); run(); };
            Soft(b);
            return b;
        }

        /// <summary>Animación suave al pasar el puntero (crece) y al pulsar (se encoge).</summary>
        public static void Soft(FrameworkElement b, double grow = 1.07, double press = 0.9)
        {
            var st = new ScaleTransform(1, 1);
            b.RenderTransform = st;
            b.RenderTransformOrigin = new Point(0.5, 0.5);
            void To(double v, double ms)
            {
                var an = new DoubleAnimation(v, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, an);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, an);
            }
            b.MouseEnter += (s, e) => To(grow, 120);
            b.MouseLeave += (s, e) => To(1, 140);
            b.PreviewMouseLeftButtonDown += (s, e) => To(press, 70);
            b.PreviewMouseLeftButtonUp += (s, e) => To(grow, 140);
        }
    }
}
