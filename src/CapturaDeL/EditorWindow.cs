using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace CapturaDeL
{
    /// <summary>Elemento de una lista de opciones (subopciones con animación).</summary>
    public class PickItem
    {
        public string Title, Icon;
        public bool Selected, Divider, Check = true;
        public Action Run;
        public PickItem(string title, string icon, bool selected, Action run) { Title = title; Icon = icon; Selected = selected; Run = run; }
    }

    /// <summary>Ventana de anotaciones (igual que en Mac: barra de arriba con herramientas y opciones, barra de abajo, Fondo a la izquierda y Capas a la derecha).</summary>
    public class EditorWindow : Window
    {
        public static readonly List<EditorWindow> Open_ = new List<EditorWindow>();

        public readonly EditorModel M;
        readonly EditorCanvas canvas;
        readonly bool cardOnClose;
        public bool IsParked { get; private set; }
        bool reallyClose;
        string saveTarget;

        readonly Border topHost = new Border { Height = 56, Background = Brushes.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 0, 1) };
        readonly Border bottomHost = new Border { Height = 48, Background = Brushes.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 1, 0, 0) };
        readonly StackPanel options = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        readonly Border sidebar = new Border { Width = 244, Background = Brushes.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 1, 0) };
        readonly Border layersPanel = new Border { Width = 236, Background = Brushes.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(1, 0, 0, 0) };
        readonly StackPanel layersList = new StackPanel();
        TextBlock layersCount;
        Button undoBtn, redoBtn;
        bool showSidebar, showLayers;
        Popup favoritesPopup;

        public static EditorWindow Open(BitmapSource img, double scale, bool cardOnClose, string saveTarget = null)
        {
            var w = new EditorWindow(img, scale, cardOnClose) { saveTarget = saveTarget };
            Open_.Add(w);
            w.Closed += (s, e) => { Open_.Remove(w); if (Open_.Count == 0) Backgrounds.PurgeCaches(); };
            w.Show();
            w.Activate();
            return w;
        }

        /// <summary>Abre el editor sobre un fotograma del video; «Poner en el video» devuelve lo dibujado.</summary>
        public static EditorWindow OpenOverlay(BitmapSource frame, List<Annotation> anns, Action<EditorModel> done)
        {
            var w = new EditorWindow(frame, 1, false, done);
            foreach (var a in anns) w.M.Annotations.Add(a);
            w.Title = "Anotar sobre el video — Captura de L";
            Open_.Add(w);
            w.Closed += (s, e) => { Open_.Remove(w); if (Open_.Count == 0) Backgrounds.PurgeCaches(); };
            w.Show();
            w.Activate();
            w.M.Notify();
            return w;
        }

        /// <summary>Editor abierto desde el editor de video: «Poner en el video» entrega lo dibujado (no guarda archivo).</summary>
        Action<EditorModel> overlayDone;
        bool OverlayMode => overlayDone != null || overlayFinished;
        bool overlayFinished;

        EditorWindow(BitmapSource img, double scale, bool cardOnClose, Action<EditorModel> overlay = null)
        {
            overlayDone = overlay;
            this.cardOnClose = cardOnClose;
            M = new EditorModel(img, scale);
            if (overlay != null) M.BgKind = BGKind.None;
            Title = "Anotar — Captura de L";
            Icon = AppInfo.IconImage;
            Background = Brushes.White;
            FontFamily = Theme.Font;
            Topmost = Settings.Current.EditorOnTop;
            UseLayoutRounding = true;

            var mon = ScreenCapture.CursorMonitor();
            double sw = mon.WorkArea.Width / mon.Scale, sh = mon.WorkArea.Height / mon.Scale;
            double iw = img.PixelWidth / Math.Max(1, mon.Scale), ih = img.PixelHeight / Math.Max(1, mon.Scale);
            Width = Math.Min(sw * 0.9, Math.Max(1000, iw + (Settings.Current.EditorSidebar ? 320 : 80)));
            Height = Math.Min(sh * 0.9, Math.Max(620, ih + 170));
            MinWidth = 820; MinHeight = 500;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            canvas = new EditorCanvas(M);
            canvas.ViewChanged += UpdateUndo;
            canvas.SelectionChanged += () => { RebuildOptions(); RebuildLayers(); };
            M.OptionsChanged += () => { RebuildTopSafe(); RebuildLayersLater(); };
            topHost.PreviewMouseUp += (s, e) => { if (topPending) { topPending = false; Dispatcher.BeginInvoke(new Action(RebuildTop), System.Windows.Threading.DispatcherPriority.Background); } };
            topHost.LostMouseCapture += (s, e) => { if (topPending && Mouse.Captured == null) { topPending = false; Dispatcher.BeginInvoke(new Action(RebuildTop), System.Windows.Threading.DispatcherPriority.Background); } };
            M.Changed += () => { UpdateUndo(); RebuildLayersLater(); };

            var root = new DockPanel();
            DockPanel.SetDock(topHost, Dock.Top);
            root.Children.Add(topHost);
            DockPanel.SetDock(bottomHost, Dock.Bottom);
            root.Children.Add(bottomHost);
            BuildSidebar();
            DockPanel.SetDock(sidebar, Dock.Left);
            root.Children.Add(sidebar);
            BuildLayersPanel();
            DockPanel.SetDock(layersPanel, Dock.Right);
            root.Children.Add(layersPanel);
            root.Children.Add(new Border { Background = Theme.Brush(0xF2F2F5), Child = canvas });
            Content = root;

            showSidebar = Settings.Current.RememberBackgroundTool && Settings.Current.EditorSidebar;
            showLayers = Settings.Current.EditorLayers;
            ApplyPanels();

            PreviewKeyDown += OnKey;
            Closing += OnClosing;
            Deactivated += (s, e) => { };
            RebuildTop();
            RebuildBottom();
            RebuildLayers();
            UpdateUndo();
            Loaded += (s, e) => canvas.Focus();
        }

        void ApplyPanels()
        {
            sidebar.Visibility = showSidebar && !M.CropMode ? Visibility.Visible : Visibility.Collapsed;
            layersPanel.Visibility = showLayers && !M.CropMode ? Visibility.Visible : Visibility.Collapsed;
        }

        // ---------- Piezas comunes ----------

        static Button SquareToggle(string icon, bool active, string tip, Action click)
        {
            var b = new Button { Width = 36, Height = 30, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 8, 0) };
            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            bd.SetValue(Border.BackgroundProperty, active ? Theme.Accent : Theme.Brush(0x000000, 18));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            b.Template = tpl;
            b.Content = Icons.Make(icon, 17, active ? Brushes.White : Theme.Brush(0x1C1C1E, 217));
            UI.Tip(b, tip);
            b.Click += (s, e) => click();
            return b;
        }

        static Button Flat(UIElement content, double w, double h, Brush bg, double radius = 9)
        {
            var b = new Button { Width = w, Height = h, Cursor = Cursors.Hand, Content = content };
            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            bd.SetValue(Border.BackgroundProperty, bg ?? Brushes.Transparent);
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            b.Template = tpl;
            return b;
        }

        static Border PillGroup(params UIElement[] items)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var i in items) sp.Children.Add(i);
            return new Border { CornerRadius = new CornerRadius(11), Background = Theme.Brush(0x000000, 15), Padding = new Thickness(3), Child = sp, VerticalAlignment = VerticalAlignment.Center };
        }

        Button ToolButton(Tool t)
        {
            bool active = !M.CropMode && M.Tool == t;
            var b = Flat(Icons.Make(ToolInfo.Icon(t), 17, active ? Brushes.White : Theme.Brush(0x1C1C1E, 217)), 32, 28, active ? Theme.Accent : null, 8);
            b.Margin = new Thickness(1, 0, 1, 0);
            UI.Tip(b, EditorKeys.Tip(ToolInfo.Title(t), EditorKeys.ForTool(t)));
            b.Click += (s, e) => SelectTool(t);
            return b;
        }

        /// <summary>Arrastrar una herramienta a un lado cambia su lugar en la barra (se recuerda). Un clic la elige.</summary>
        void MakeReorderable(Button b, int index, List<Button> all)
        {
            const double slot = 34;        // 32 de ancho + 1 de margen a cada lado
            Point? down = null;
            bool dragging = false;
            int target = index;
            b.PreviewMouseLeftButtonDown += (s, e) => { down = e.GetPosition(this); dragging = false; target = index; };
            b.PreviewMouseMove += (s, e) =>
            {
                if (down == null || e.LeftButton != MouseButtonState.Pressed) return;
                double dx = e.GetPosition(this).X - down.Value.X;
                if (!dragging)
                {
                    if (Math.Abs(dx) < 5) return;
                    dragging = true;
                    Panel.SetZIndex(b, 10);
                    b.RenderTransformOrigin = new Point(0.5, 0.5);
                    b.Effect = UI.Shadow(8, 0.25, 2);
                    if (!b.IsMouseCaptured) b.CaptureMouse();
                }
                dx = Math.Max(-index * slot, Math.Min((all.Count - 1 - index) * slot, dx));
                var tg = new TransformGroup();
                tg.Children.Add(new ScaleTransform(1.08, 1.08));
                tg.Children.Add(new TranslateTransform(dx, 0));
                b.RenderTransform = tg;
                target = Math.Max(0, Math.Min(all.Count - 1, index + (int)Math.Round(dx / slot)));
                for (int k = 0; k < all.Count; k++)
                {
                    if (k == index) continue;
                    double shift = 0;
                    if (target > index && k > index && k <= target) shift = -slot;
                    if (target < index && k < index && k >= target) shift = slot;
                    var cur = all[k].RenderTransform as TranslateTransform;
                    if (cur == null || Math.Abs(cur.X - shift) > 0.5)
                    {
                        var tt = new TranslateTransform(cur?.X ?? 0, 0);
                        all[k].RenderTransform = tt;
                        tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(shift, TimeSpan.FromMilliseconds(140)) { EasingFunction = new QuadraticEase() });
                    }
                }
                e.Handled = true;
            };
            b.PreviewMouseLeftButtonUp += (s, e) =>
            {
                down = null;
                if (!dragging) return;
                dragging = false;
                e.Handled = true;           // no es un clic: no elige la herramienta
                if (b.IsMouseCaptured) b.ReleaseMouseCapture();
                foreach (var x in all) { x.RenderTransform = null; x.Effect = null; Panel.SetZIndex(x, 0); }
                if (target != index) Dispatcher.BeginInvoke(new Action(() => M.MoveTool(index, target)), System.Windows.Threading.DispatcherPriority.Background);
            };
            b.LostMouseCapture += (s, e) =>
            {
                if (!dragging) return;
                dragging = false; down = null;
                foreach (var x in all) { x.RenderTransform = null; x.Effect = null; Panel.SetZIndex(x, 0); }
                if (target != index) Dispatcher.BeginInvoke(new Action(() => M.MoveTool(index, target)), System.Windows.Threading.DispatcherPriority.Background);
            };
        }

        /// <summary>«Agregar imagen»: un clic abre sus opciones; arrastrándolo se mueve como las herramientas.</summary>
        Button AddImageButton()
        {
            var b = Flat(Icons.Make("image", 17, Theme.Brush(0x1C1C1E, 217)), 32, 28, null, 8);
            b.Margin = new Thickness(1, 0, 1, 0);
            UI.Tip(b, "Agregar imagen", true);
            b.Click += (s, e) => ShowList(b, new List<PickItem>
            {
                new PickItem("Desde un archivo…", "folder", false, InsertImageFromFile) { Check = false },
                new PickItem("Pegar del portapapeles", "clipboard", false, () => { var img = Imaging.ImageFromClipboard(); if (img != null) M.InsertImage(img); }) { Check = false },
                new PickItem("Unir capturas al lado…", "splitH", false, () => M.JoinImages(true, this)) { Check = false, Divider = true },
                new PickItem("Unir capturas debajo…", "splitV", false, () => M.JoinImages(false, this)) { Check = false },
            }, 220);
            return b;
        }

        void SelectTool(Tool t)
        {
            canvas.CommitText();          // el texto que se estaba escribiendo queda aceptado
            QuickPalette.CloseCurrent();
            if (M.CropMode) M.CancelCrop();
            M.Tool = t;
            canvas.Focus();
        }

        static Button IconButton(string icon, string tip, Action click, bool enabled = true, double size = 16)
        {
            var b = Flat(Icons.Make(icon, size, enabled ? Theme.TextMain : Theme.Brush(0xB0B0B8)), 30, 30, null);
            b.IsEnabled = enabled;
            UI.Tip(b, tip);
            b.Click += (s, e) => click();
            return b;
        }

        static FrameworkElement Chevron() { var c = Icons.Make("chevronDown", 9, Theme.TextSoft, 2.6); c.Margin = new Thickness(4, 0, 0, 0); return c; }

        /// <summary>Botón que abre una lista (subopciones con animación suave al aparecer y al pasar el puntero).</summary>
        Button Picker(UIElement face, List<PickItem> items, double minWidth = 180, Brush bg = null)
        {
            var b = Flat(face, double.NaN, 30, bg ?? Theme.Brush(0x000000, 15));
            b.Padding = new Thickness(0);
            if (face is FrameworkElement fe) fe.Margin = new Thickness(8, 0, 8, 0);
            b.Click += (s, e) => ShowList(b, items, minWidth);
            return b;
        }

        void ShowList(FrameworkElement target, List<PickItem> items, double minWidth)
        {
            var sp = new StackPanel { MinWidth = minWidth };
            Popup pop = null;
            foreach (var it in items)
            {
                if (it.Divider) sp.Children.Add(new Border { Height = 1, Background = Theme.Line, Margin = new Thickness(6, 4, 6, 4) });
                var row = new DockPanel { Height = 30 };
                var check = Icons.Make("check", 12, Theme.Accent, 2.4);
                check.Width = 14; check.Margin = new Thickness(8, 0, 6, 0);
                check.Opacity = it.Selected && it.Check ? 1 : 0;
                row.Children.Add(check);
                if (it.Icon != null) { var ic = Icons.Make(it.Icon, 15); ic.Margin = new Thickness(0, 0, 8, 0); row.Children.Add(ic); }
                row.Children.Add(UI.Text(it.Title, 13));
                var item = it;
                var btn = Flat(row, double.NaN, 30, null, 7);
                btn.HorizontalContentAlignment = HorizontalAlignment.Left;
                row.HorizontalAlignment = HorizontalAlignment.Stretch;
                btn.HorizontalAlignment = HorizontalAlignment.Stretch;
                var hover = new Border { CornerRadius = new CornerRadius(7), Child = btn, Background = Brushes.Transparent };
                btn.MouseEnter += (s, e) => hover.Background = Theme.Brush(0x000000, 14);
                btn.MouseLeave += (s, e) => hover.Background = Brushes.Transparent;
                btn.Click += (s, e) => { pop.IsOpen = false; item.Run?.Invoke(); if (!canvas.IsEditingText) canvas.Focus(); };
                sp.Children.Add(hover);
            }
            var card = new Border { Background = Brushes.White, CornerRadius = new CornerRadius(12), Padding = new Thickness(5), Margin = new Thickness(10), BorderBrush = Theme.Line, BorderThickness = new Thickness(1), Effect = UI.Shadow(16, 0.2, 3), Child = sp };
            pop = OpenPopup(target, card);
        }

        static Popup OpenPopup(FrameworkElement target, FrameworkElement content)
        {
            var pop = new Popup { PlacementTarget = target, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, PopupAnimation = PopupAnimation.Fade, Child = content, VerticalOffset = 2 };
            // Aparece con un pequeño deslizamiento hacia abajo.
            var tt = new TranslateTransform(0, -6);
            content.RenderTransform = tt;
            pop.Opened += (s, e) => tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-6, 0, TimeSpan.FromMilliseconds(160)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            pop.IsOpen = true;
            return pop;
        }

        static FrameworkElement WideSlider(double min, double max, double value, Action<double> set, double width, bool snap = false)
        {
            var s = UI.Slider(min, max, Math.Max(min, Math.Min(max, value)), set, width);
            if (snap) { s.IsSnapToTickEnabled = true; s.TickFrequency = 1; }
            return s;
        }

        static FrameworkElement Labeled(string icon, FrameworkElement control, TextBlock value = null)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 4, 0) };
            var ic = Icons.Make(icon, 13, Theme.TextSoft);
            ic.Margin = new Thickness(0, 0, 6, 0);
            sp.Children.Add(ic);
            sp.Children.Add(control);
            if (value != null) { value.Margin = new Thickness(6, 0, 0, 0); sp.Children.Add(value); }
            return sp;
        }

        // ---------- Barra superior ----------

        void RebuildTop()
        {
            ApplyPanels();
            if (M.CropMode) { topHost.Child = CropTopBar(); RebuildBottom(); return; }
            var g = new DockPanel { LastChildFill = true, Margin = new Thickness(12, 0, 14, 0) };
            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(SquareToggle("crop", false, EditorKeys.Tip("Recortar y redimensionar", EditorKeyAction.Crop), ToggleCrop));
            left.Children.Add(SquareToggle("background", showSidebar, EditorKeys.Tip("Fondo", EditorKeyAction.Background), ToggleSidebar));
            // Favoritos: siempre a la vista, al lado de Fondo.
            var fav = SquareToggle(M.FavoriteTemplate != null || (favoritesPopup?.IsOpen ?? false) ? "heartFill" : "heart", favoritesPopup?.IsOpen ?? false, EditorKeys.Tip("Favoritos", EditorKeyAction.Favorites), () => ToggleFavorites());
            favButton = fav;
            left.Children.Add(fav);
            DockPanel.SetDock(left, Dock.Left);
            g.Children.Add(left);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            right.Children.Add(SquareToggle("layers", showLayers, "Capas", ToggleLayers));
            undoBtn = IconButton("undo", "Deshacer (Ctrl+Z)", () => { canvas.CommitText(); M.Undo(); }, M.CanUndo);
            redoBtn = IconButton("redo", "Rehacer (Ctrl+Y)", () => M.Redo(), M.CanRedo);
            right.Children.Add(undoBtn);
            right.Children.Add(redoBtn);
            var saveAs = UI.Btn("Guardar como…", () => Save(true));
            saveAs.Margin = new Thickness(8, 0, 0, 0);
            if (!OverlayMode) right.Children.Add(saveAs);
            var done = UI.Btn(OverlayMode ? "Poner en el video" : "Listo", Done, "Primary");
            done.Margin = new Thickness(8, 0, 0, 0);
            done.MinWidth = 70;
            right.Children.Add(done);
            DockPanel.SetDock(right, Dock.Right);
            g.Children.Add(right);

            // Herramientas y sus opciones: si la ventana es angosta, se desplazan.
            var tools = new StackPanel { Orientation = Orientation.Horizontal };
            var order = M.ToolOrder;
            var toolButtons = new List<Button>();
            foreach (var t in order) { var tb = t == Tool.Image ? AddImageButton() : ToolButton(t); toolButtons.Add(tb); tools.Children.Add(tb); }
            for (int k = 0; k < toolButtons.Count; k++) MakeReorderable(toolButtons[k], k, toolButtons);
            var resetMenu = new ContextMenu();
            var resetItem = new MenuItem { Header = "Restablecer el orden de las herramientas" };
            resetItem.Click += (s, e) => M.ResetToolOrder();
            resetMenu.Items.Add(resetItem);
            tools.ContextMenu = resetMenu;
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            row.Children.Add(PillGroup(tools));
            options.Margin = new Thickness(8, 0, 0, 0);
            if (options.Parent is Panel op) op.Children.Remove(options);
            row.Children.Add(options);
            var scroll = new ScrollViewer { Content = row, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalAlignment = VerticalAlignment.Center };
            scroll.PreviewMouseWheel += (s, e) => { scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - e.Delta * 0.5); e.Handled = true; };
            g.Children.Add(scroll);
            topHost.Child = g;
            RebuildOptions();
            RebuildBottom();
        }

        Button favButton;
        bool topPending;

        /// <summary>No se rehace la barra mientras se arrastra uno de sus deslizadores (se rehace al soltar).</summary>
        void RebuildTopSafe()
        {
            if (Mouse.Captured is DependencyObject d && topHost.IsAncestorOf(d)) { topPending = true; return; }
            RebuildTop();
        }

        void ToggleFavorites()
        {
            if (favoritesPopup != null && favoritesPopup.IsOpen) { favoritesPopup.IsOpen = false; return; }
            if (M.CropMode) return;
            if (favButton == null) RebuildTop();
            favoritesPopup = OpenPopup(favButton, FavoritesList());
            favoritesPopup.Closed += (s, e) => { favoritesPopup = null; RebuildTop(); };
            RebuildTop();
        }

        /// <summary>Favoritos: estilos guardados tal cual (con su ángulo, forma, relleno…). Clic derecho: Renombrar o Eliminar.</summary>
        FrameworkElement FavoritesList()
        {
            var sp = new StackPanel { Width = 270 };
            var title = UI.Text("Favoritos", 11, FontWeights.SemiBold, Theme.TextSoft);
            title.Margin = new Thickness(8, 4, 0, 4);
            sp.Children.Add(title);
            if (M.Favorites.Count == 0)
            {
                var t = UI.Text("Aún no hay favoritos. Elige un elemento y toca ♡ para guardarlo tal cual.", 12, null, Theme.TextSoft, true);
                t.Margin = new Thickness(8, 4, 8, 6);
                sp.Children.Add(t);
            }
            foreach (var f in M.Favorites.ToList())
            {
                var fav = f;
                var row = new DockPanel { Height = 32 };
                var hex = fav.Settings != null && fav.Settings.TryGetValue("color", out var ce) && ce.ValueKind == System.Text.Json.JsonValueKind.String ? ce.GetString() : null;
                var dot = new Ellipse { Width = 14, Height = 14, Fill = hex != null ? new SolidColorBrush(Theme.FromHexString(hex)) : Theme.Brush(0x000000, 30), Stroke = Theme.Brush(0x000000, 30), StrokeThickness = 0.5, Margin = new Thickness(8, 0, 8, 0) };
                row.Children.Add(dot);
                Enum.TryParse(fav.Tool, out Tool ft);
                var ic = Icons.Make(ToolInfo.Icon(ft), 14);
                ic.Margin = new Thickness(0, 0, 8, 0);
                row.Children.Add(ic);
                var name = UI.Text(fav.Name, 13);
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                row.Children.Add(name);
                var btn = Flat(row, double.NaN, 32, null, 8);
                btn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                var hover = new Border { CornerRadius = new CornerRadius(8), Child = btn };
                btn.MouseEnter += (s, e) => hover.Background = Theme.Brush(0x000000, 14);
                btn.MouseLeave += (s, e) => hover.Background = Brushes.Transparent;
                btn.Click += (s, e) => { if (favoritesPopup != null) favoritesPopup.IsOpen = false; if (!M.InsertFavorite(fav)) M.ApplyFavorite(fav); canvas.RaiseSelectionChanged(); canvas.Focus(); };
                var menu = new ContextMenu();
                if (M.SelectionIds.Count > 0)
                {
                    var put = new MenuItem { Header = "Ponerle este estilo a lo elegido" };
                    put.Click += (s, e) => { if (favoritesPopup != null) favoritesPopup.IsOpen = false; M.ApplyFavorite(fav); canvas.RaiseSelectionChanged(); canvas.Focus(); };
                    menu.Items.Add(put);
                }
                var ren = new MenuItem { Header = "Renombrar" };
                ren.Click += (s, e) => RenameFavorite(hover, fav);
                var del = new MenuItem { Header = "Eliminar" };
                del.Click += (s, e) => { M.DeleteFavorite(fav); if (favoritesPopup != null) favoritesPopup.Child = FavoritesList(); };
                menu.Items.Add(ren); menu.Items.Add(del);
                hover.ContextMenu = menu;
                sp.Children.Add(hover);
            }
            sp.Children.Add(new Border { Height = 1, Background = Theme.Line, Margin = new Thickness(4, 4, 4, 4) });
            var addRow = new StackPanel { Orientation = Orientation.Horizontal };
            var hi = Icons.Make("heartFill", 15, Theme.Accent);
            hi.Margin = new Thickness(8, 0, 8, 0);
            addRow.Children.Add(hi);
            addRow.Children.Add(UI.Text(M.Selected != null ? "Agregar lo elegido a Favoritos" : "Agregar el estilo actual", 13, FontWeights.Medium));
            var add = Flat(addRow, double.NaN, 32, null, 8);
            add.HorizontalContentAlignment = HorizontalAlignment.Left;
            var t0 = M.Selected?.Tool ?? M.Tool;
            add.IsEnabled = t0 != Tool.Select && t0 != Tool.Image;
            add.Opacity = add.IsEnabled ? 1 : 0.4;
            add.Click += (s, e) => { M.SaveFavorite(); if (favoritesPopup != null) favoritesPopup.Child = FavoritesList(); };
            sp.Children.Add(add);
            return new Border { Background = Brushes.White, CornerRadius = new CornerRadius(12), Padding = new Thickness(6), Margin = new Thickness(10), BorderBrush = Theme.Line, BorderThickness = new Thickness(1), Effect = UI.Shadow(16, 0.2, 3), Child = sp };
        }

        void RenameFavorite(Border row, FavoriteData f)
        {
            var tb = new TextBox { Style = Theme.Style("Field"), Text = f.Name, Margin = new Thickness(4, 2, 4, 2) };
            row.Child = tb;
            tb.Focus(); tb.SelectAll();
            bool done = false;
            void Finish(bool save) { if (done) return; done = true; if (save) M.RenameFavorite(f, tb.Text); if (favoritesPopup != null) favoritesPopup.Child = FavoritesList(); }
            tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) { Finish(true); e.Handled = true; } else if (e.Key == Key.Escape) { Finish(false); e.Handled = true; } };
            tb.LostKeyboardFocus += (s, e) => Finish(true);
        }

        void InsertImageFromFile()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp;*.heic" };
            if (dlg.ShowDialog(this) == true) { var img = Imaging.Load(dlg.FileName); if (img != null) M.InsertImage(img); }
        }

        // ---------- Barra de recorte ----------

        FrameworkElement CropTopBar()
        {
            var g = new DockPanel { LastChildFill = true, Margin = new Thickness(12, 0, 14, 0) };
            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(SquareToggle("crop", true, "Salir del recorte", () => { M.CancelCrop(); canvas.FitToWindow(); }));
            var ratio = Picker(Face(UI.Text(ToolInfo.Title(M.CropRatio), 13)), Enum.GetValues(typeof(CropRatio)).Cast<CropRatio>()
                .Select(r => new PickItem(ToolInfo.Title(r), null, M.CropRatio == r, () => { M.CropRatio = r; M.ApplyRatioToDraft(); RebuildTop(); })).ToList(), 140, Brushes.Transparent);
            ratio.Width = 96;
            ratio.Margin = new Thickness(0, 0, 8, 0);
            left.Children.Add(ratio);
            left.Children.Add(PillGroup(
                IconButton("rotateLeft", "Girar a la izquierda", () => M.Orient("left")),
                IconButton("rotateRight", "Girar a la derecha", () => M.Orient("right")),
                IconButton("flipH", "Voltear horizontal", () => M.Orient("flipH")),
                IconButton("flipV", "Voltear vertical", () => M.Orient("flipV"))));
            DockPanel.SetDock(left, Dock.Left);
            g.Children.Add(left);
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var lbl = UI.Text("Tamaño de la imagen:", 12, null, Theme.TextSoft);
            lbl.Margin = new Thickness(0, 0, 8, 0);
            right.Children.Add(lbl);
            var size = UI.Btn($"{(int)M.CropDraft.Width} × {(int)M.CropDraft.Height} px", () => { });
            size.Click += (s, e) => OpenPopup(size, ResizeForm());
            right.Children.Add(size);
            var cancel = UI.Btn("Cancelar", () => { M.CancelCrop(); canvas.FitToWindow(); });
            cancel.Margin = new Thickness(8, 0, 0, 0);
            right.Children.Add(cancel);
            var ok = UI.Btn("Recortar", () => { M.ApplyCrop(); canvas.FitToWindow(); }, "Primary");
            ok.Margin = new Thickness(8, 0, 0, 0);
            right.Children.Add(ok);
            DockPanel.SetDock(right, Dock.Right);
            g.Children.Add(right);
            g.Children.Add(new Border());
            M.Changed -= CropLabelUpdate;
            M.Changed += CropLabelUpdate;
            cropSizeButton = size;
            return g;
        }

        Button cropSizeButton;
        void CropLabelUpdate()
        {
            if (!M.CropMode || cropSizeButton == null) return;
            cropSizeButton.Content = $"{(int)M.CropDraft.Width} × {(int)M.CropDraft.Height} px";
        }

        static FrameworkElement Face(params UIElement[] parts)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var p in parts) sp.Children.Add(p);
            sp.Children.Add(Chevron());
            return sp;
        }

        FrameworkElement ResizeForm()
        {
            var sp = new StackPanel { Width = 260 };
            sp.Children.Add(UI.Text("Cambiar tamaño", 13, FontWeights.SemiBold));
            double w0 = Math.Max(1, M.CropDraft.Width), h0 = Math.Max(1, M.CropDraft.Height);
            var wf = new TextBox { Style = Theme.Style("Field"), Width = 80, Text = ((int)w0).ToString() };
            var hf = new TextBox { Style = Theme.Style("Field"), Width = 80, Text = ((int)h0).ToString() };
            var keep = new CheckBox { Content = "Mantener proporción", IsChecked = true, Margin = new Thickness(0, 8, 0, 0) };
            bool syncing = false;
            wf.TextChanged += (s, e) => { if (syncing || keep.IsChecked != true) return; if (int.TryParse(wf.Text, out int w) && w > 0) { syncing = true; hf.Text = Math.Max(1, (int)Math.Round(w * h0 / w0)).ToString(); syncing = false; } };
            FrameworkElement Row(string t, TextBox f)
            {
                var r = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
                var l = UI.Text(t, 12.5); l.Width = 50; r.Children.Add(l); r.Children.Add(f);
                var px = UI.Text("px", 12.5, null, Theme.TextSoft); px.Margin = new Thickness(6, 0, 0, 0); r.Children.Add(px);
                return r;
            }
            sp.Children.Add(Row("Ancho", wf));
            sp.Children.Add(Row("Alto", hf));
            sp.Children.Add(keep);
            var note = UI.Text("Primero se aplica el recorte y luego el tamaño.", 11, null, Theme.TextSoft, true);
            note.Margin = new Thickness(0, 8, 0, 0);
            sp.Children.Add(note);
            var go = UI.Btn("Cambiar", () =>
            {
                if (int.TryParse(wf.Text, out int w) && int.TryParse(hf.Text, out int h) && w > 1 && h > 1 && w <= 20000 && h <= 20000)
                {
                    M.ApplyCrop();
                    M.ResizeImage(w, h);
                    canvas.FitToWindow();
                }
            }, "Primary");
            go.HorizontalAlignment = HorizontalAlignment.Right;
            go.Margin = new Thickness(0, 10, 0, 0);
            sp.Children.Add(go);
            return new Border { Background = Brushes.White, CornerRadius = new CornerRadius(12), Padding = new Thickness(16), Margin = new Thickness(10), BorderBrush = Theme.Line, BorderThickness = new Thickness(1), Effect = UI.Shadow(16, 0.2, 3), Child = sp };
        }

        // ---------- Opciones de la herramienta ----------

        void RebuildOptions()
        {
            options.Children.Clear();
            if (M.CropMode) return;
            var sel = M.Selected;
            var t = M.OptionsTool;
            switch (t)
            {
                case Tool.Arrow:
                    options.Children.Add(StyleMenu(ToolInfo.Icon(M.ArrowStyle), Enum.GetValues(typeof(ArrowStyle)).Cast<ArrowStyle>()
                        .Select(s => new PickItem(ToolInfo.Title(s), ToolInfo.Icon(s), M.ArrowStyle == s, () => M.SetArrowStyle(s))).ToList()));
                    Add(ColorButton(false)); Add(WidthButton());
                    break;
                case Tool.Text:
                    options.Children.Add(StyleMenu("textformat", Enum.GetValues(typeof(TextStyle)).Cast<TextStyle>()
                        .Select(s => new PickItem(ToolInfo.Title(s), null, M.TextStyle == s, () => M.SetTextStyle(s))).ToList()));
                    Add(ColorButton(false));
                    if (ToolInfo.HasBox(M.TextStyle))
                    {
                        // Caja: color de fondo y redondeo de sus esquinas.
                        Add(ColorButton(true));
                        Add(Labeled("corner", WideSlider(0, 1, M.TextBoxRound, v => M.SetTextBoxRound(v), 90)));
                    }
                    else if (M.TextStyle == TextStyle.Outlined)
                    {
                        // Contorno: su color (blanco por defecto) y su grosor.
                        Add(ColorButton(true));
                        Add(Labeled("textbox", WideSlider(0.02, 0.2, M.TextOutline, v => M.SetTextOutline(v), 90)));
                    }
                    Add(TextSizePicker());
                    Add(FontButton());
                    Add(TextFormatBar());
                    break;
                case Tool.Eyedropper:
                    Add(EyedropperBar());
                    break;
                case Tool.Image:
                case Tool.Select:
                    if (sel != null && sel.Tool == Tool.Image && M.SelectionIds.Count == 1) Add(ImageCropBar(sel));
                    break;
                case Tool.Formula:
                    Add(ColorButton(false)); Add(TextSizePicker());
                    break;
                case Tool.Stamp:
                    {
                        Add(StampPicker()); Add(ColorButton(false));
                        Add(Labeled("size", WideSlider(16, 240, M.StampSizePt, v => M.SetStampSize(v), 100)));
                        break;
                    }
                case Tool.TextGrab:
                    {
                        var hint = UI.Text("Arrastra sobre el texto que quieres copiar", 12, FontWeights.Normal, Theme.TextSoft);
                        hint.VerticalAlignment = VerticalAlignment.Center;
                        Add(hint);
                        break;
                    }
                case Tool.Pixelate:
                    options.Children.Add(StyleMenu(ToolInfo.Icon(M.BlurMode), Enum.GetValues(typeof(BlurMode)).Cast<BlurMode>()
                        .Select(s => new PickItem(ToolInfo.Title(s), ToolInfo.Icon(s), M.BlurMode == s, () => M.SetBlurMode(s))).ToList()));
                    if (M.BlurMode != BlurMode.Blackout) Add(WideSlider(0, 1, M.BlurIntensity, v => M.SetBlurIntensity(v), 120));
                    break;
                case Tool.Spotlight:
                    options.Children.Add(StyleMenu(ToolInfo.Icon(M.SpotShape), Enum.GetValues(typeof(SpotShape)).Cast<SpotShape>()
                        .Select(s => new PickItem(ToolInfo.Title(s), ToolInfo.Icon(s), M.SpotShape == s, () => M.SetSpotShape(s))).ToList()));
                    if (M.SpotShape == SpotShape.Rounded) Add(Labeled("corner", WideSlider(0, 80, M.SpotRadius, v => M.SetSpotRadius(v), 100)));
                    Add(Labeled("contrast", WideSlider(0, 1, M.SpotIntensity, v => M.SetSpotIntensity(v), 110)));
                    break;
                case Tool.Magnifier:
                    {
                        // Lupa: forma, color y grosor del borde, aumento y si amplía otro lugar.
                        options.Children.Add(StyleMenu(ToolInfo.Icon(M.MagnifierShape), Enum.GetValues(typeof(SpotShape)).Cast<SpotShape>()
                            .Select(s => new PickItem(ToolInfo.Title(s), ToolInfo.Icon(s), M.MagnifierShape == s, () => M.SetMagnifierShape(s))).ToList()));
                        Add(ColorButton(false)); Add(WidthButton());
                        var val = UI.Text($"×{M.MagnifierZoom:0.0}", 12, FontWeights.SemiBold);
                        val.Width = 34;
                        Add(Labeled("magnifier", WideSlider(1.25, 8, M.MagnifierZoom, v => { M.SetMagnifierZoom(v); val.Text = $"×{v:0.0}"; }, 100), val));
                        if (sel?.Tool == Tool.Magnifier)
                            Add(IconButton(M.MagnifierDetached ? "attach" : "detach", M.MagnifierDetached ? "Ampliar lo que está debajo" : "Mostrar otro lugar", () => M.SetMagnifierDetached(!M.MagnifierDetached)));
                        break;
                    }
                case Tool.FilledRect:
                    Add(ColorButton(false)); Add(CornerSlider());
                    break;
                case Tool.Rect:
                    Add(ColorButton(false)); Add(WidthButton()); Add(CornerSlider());
                    break;
                case Tool.Polygon:
                    Add(ColorButton(false)); Add(WidthButton()); Add(CountSlider("polygon", M.PolygonSides, v => M.SetPolygonSides(v)));
                    break;
                case Tool.Star:
                    Add(ColorButton(false)); Add(WidthButton()); Add(CountSlider("star7", M.StarPoints, v => M.SetStarPoints(v)));
                    Add(Labeled("starDepth", WideSlider(0.2, 0.9, M.StarRatio, v => M.SetStarRatio(v), 90)));
                    break;
                case Tool.Counter:
                    Add(CounterOptions()); Add(ColorButton(false));
                    break;
                case Tool.Ellipse:
                case Tool.Line:
                case Tool.Pencil:
                case Tool.Highlighter:
                    Add(ColorButton(false)); Add(WidthButton());
                    break;
            }
            if (sel != null && sel.CanScale)
            {
                // Tamaño de la figura elegida (también: Ctrl + jalar un vértice o una esquina).
                var r = M.ShapeSizeRange;
                var val = UI.Text(((int)Math.Round(M.ShapeSize)).ToString(), 12, FontWeights.SemiBold);
                val.Width = 34;
                Add(Labeled("size", WideSlider(r.min, r.max, M.ShapeSize, v => { M.SetShapeSize(v); val.Text = ((int)Math.Round(v)).ToString(); }, 110), val));
            }
            if (ToolInfo.HasShadow(t)) Add(ShadowButton());
            if (sel != null && sel.CanRotate) Add(RotationField(sel));
            if (M.AlignCount >= 2) Add(AlignButton());
        }

        /// <summary>Sombra del elemento: interruptor y cuánta (0 = sin sombra, 100 % = la de siempre).</summary>
        Button ShadowButton()
        {
            var ic = Icons.Make("shadow", 15, M.ObjShadow > 0.01 ? Theme.TextMain : Theme.TextSoft);
            var b = Flat(Face(ic), double.NaN, 30, Theme.Brush(0x000000, 15));
            ((FrameworkElement)b.Content).Margin = new Thickness(8, 0, 8, 0);
            b.Click += (s, e) =>
            {
                var sp = new StackPanel { Width = 220 };
                var head = new DockPanel { LastChildFill = true };
                var val = UI.Text((int)Math.Round(M.ObjShadow * 100) + "%", 12, FontWeights.SemiBold);
                val.Width = 40; val.TextAlignment = TextAlignment.Right;
                Slider sl = null;
                var sw = UI.Switch(M.ObjShadow > 0.01, on => { M.SetShadow(on ? 1 : 0); if (sl != null) sl.Value = M.ObjShadow; val.Text = (int)Math.Round(M.ObjShadow * 100) + "%"; canvas.Redraw(); });
                DockPanel.SetDock(sw, Dock.Right);
                head.Children.Add(sw);
                head.Children.Add(UI.Text("Sombra", 13, FontWeights.SemiBold));
                sp.Children.Add(head);
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
                sl = UI.Slider(0, 2, M.ObjShadow, v => { M.SetShadow(v); val.Text = (int)Math.Round(v * 100) + "%"; sw.IsChecked = v > 0.01; canvas.Redraw(); }, 170);
                row.Children.Add(sl);
                row.Children.Add(val);
                sp.Children.Add(row);
                var pop = OpenPopup(b, new Border { Background = Brushes.White, CornerRadius = new CornerRadius(12), Padding = new Thickness(14), Margin = new Thickness(10), BorderBrush = Theme.Line, BorderThickness = new Thickness(1), Effect = UI.Shadow(16, 0.2, 3), Child = sp });
                pop.Closed += (o, a2) => M.NotifyOptions();
            };
            return b;
        }

        // ---------- Tipo de letra ----------

        /// <summary>Unos cuantos conocidos arriba (solo los instalados) y luego todos.</summary>
        static readonly string[] CuratedFonts = { "Segoe UI", "Arial", "Calibri", "Cambria", "Georgia", "Times New Roman", "Verdana", "Tahoma",
            "Trebuchet MS", "Bahnschrift", "Consolas", "Courier New", "Comic Sans MS", "Impact", "Segoe Print", "Segoe Script", "Ink Free" };

        static List<string> installedFonts;
        static List<string> InstalledFonts => installedFonts ??= Fonts.SystemFontFamilies.Select(f => f.Source).Distinct().OrderBy(s => s, StringComparer.CurrentCultureIgnoreCase).ToList();

        /// <summary>Lista de tipos de letra (cada uno se ve con su propia letra).</summary>
        public static void ShowFontMenu(FrameworkElement target, string current, Action<string> pick)
        {
            var sp = new StackPanel { MinWidth = 220 };
            Popup pop = null;
            void Row(string family, string title)
            {
                var row = new DockPanel { Height = 30 };
                var check = Icons.Make("check", 12, Theme.Accent, 2.4);
                check.Width = 14; check.Margin = new Thickness(8, 0, 6, 0);
                check.Opacity = family == current ? 1 : 0;
                row.Children.Add(check);
                var t = UI.Text(title, 14);
                if (family != null) { try { t.FontFamily = new FontFamily(family); } catch { } }
                row.Children.Add(t);
                var btn = Flat(row, double.NaN, 30, null, 7);
                btn.HorizontalContentAlignment = HorizontalAlignment.Left;
                btn.HorizontalAlignment = HorizontalAlignment.Stretch;
                var hover = new Border { CornerRadius = new CornerRadius(7), Child = btn, Background = Brushes.Transparent };
                btn.MouseEnter += (s, e) => hover.Background = Theme.Brush(0x000000, 14);
                btn.MouseLeave += (s, e) => hover.Background = Brushes.Transparent;
                btn.Click += (s, e) => { pop.IsOpen = false; pick(family); };
                sp.Children.Add(hover);
            }
            Row(null, "Predeterminada");
            var all = InstalledFonts;
            foreach (var f in CuratedFonts.Where(f => all.Contains(f))) Row(f, f);
            sp.Children.Add(new Border { Height = 1, Background = Theme.Line, Margin = new Thickness(6, 4, 6, 4) });
            foreach (var f in all) Row(f, f);
            var scroll = new ScrollViewer { Content = sp, MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var card = new Border { Background = Brushes.White, CornerRadius = new CornerRadius(12), Padding = new Thickness(5), Margin = new Thickness(10), BorderBrush = Theme.Line, BorderThickness = new Thickness(1), Effect = UI.Shadow(16, 0.2, 3), Child = scroll };
            pop = OpenPopup(target, card);
        }

        Button FontButton()
        {
            var name = M.TextFontName ?? "Predeterminada";
            var aa = UI.Text("Aa", 13, FontWeights.SemiBold);
            if (M.TextFontName != null) { try { aa.FontFamily = new FontFamily(M.TextFontName); } catch { } }
            var label = UI.Text(name, 12, FontWeights.Medium);
            label.MaxWidth = 110; label.TextTrimming = TextTrimming.CharacterEllipsis; label.Margin = new Thickness(5, 0, 0, 0);
            var face = Face(aa, label);
            var b = Flat(face, double.NaN, 30, Theme.Brush(0x000000, 15));
            b.Padding = new Thickness(0);
            face.Margin = new Thickness(8, 0, 8, 0);
            b.Click += (s, e) =>
            {
                if (canvas.IsEditingText) ShowFontMenu(b, M.TextFontName, f => canvas.ApplyEditingFont(f));
                else ShowFontMenu(b, M.TextFontName, f => { M.SetTextFont(f); RebuildOptions(); canvas.Focus(); });
            };
            return b;
        }

        /// <summary>Ícono y texto en una fila (sin flechita).</summary>
        static FrameworkElement Inline(params UIElement[] parts)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var p in parts) sp.Children.Add(p);
            return sp;
        }

        // ---------- Alinear y repartir ----------

        Button AlignButton()
        {
            var items = new List<PickItem>
            {
                new PickItem("Alinear a la izquierda", "alignLeft", false, () => M.Align(EditorModel.AlignMode.Left)) { Check = false },
                new PickItem("Centrar en horizontal", "alignCenterX", false, () => M.Align(EditorModel.AlignMode.CenterX)) { Check = false },
                new PickItem("Alinear a la derecha", "alignRight", false, () => M.Align(EditorModel.AlignMode.Right)) { Check = false },
                new PickItem("Alinear arriba", "alignTop", false, () => M.Align(EditorModel.AlignMode.Top)) { Check = false, Divider = true },
                new PickItem("Centrar en vertical", "alignCenterY", false, () => M.Align(EditorModel.AlignMode.CenterY)) { Check = false },
                new PickItem("Alinear abajo", "alignBottom", false, () => M.Align(EditorModel.AlignMode.Bottom)) { Check = false },
            };
            if (M.AlignCount >= 3)
            {
                items.Add(new PickItem("Mismo espacio a lo ancho", "spreadX", false, () => M.Align(EditorModel.AlignMode.SpreadX)) { Check = false, Divider = true });
                items.Add(new PickItem("Mismo espacio a lo alto", "spreadY", false, () => M.Align(EditorModel.AlignMode.SpreadY)) { Check = false });
            }
            return Picker(Face(Icons.Make("alignLeft", 15)), items, 210);
        }

        // ---------- Cuentagotas (herramienta) ----------

        /// <summary>El color tomado, con su código: copiarlo, usarlo para dibujar o guardarlo en «Mis colores».</summary>
        FrameworkElement EyedropperBar()
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (!M.PickedColor.HasValue)
            {
                sp.Children.Add(UI.Text("Haz clic en la captura para tomar un color", 12, FontWeights.Normal, Theme.TextSoft));
                return sp;
            }
            var c = M.PickedColor.Value;
            sp.Children.Add(new Ellipse { Width = 20, Height = 20, Fill = new SolidColorBrush(c), Stroke = Theme.Brush(0x000000, 50), StrokeThickness = 1, VerticalAlignment = VerticalAlignment.Center });
            var hex = new TextBox { Text = Theme.ToHex(c), IsReadOnly = true, BorderThickness = new Thickness(0), Background = Brushes.Transparent, FontFamily = Theme.FontMono, FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 4, 0) };
            sp.Children.Add(hex);
            Button Small(string icon, string title, Action a)
            {
                var face = Inline(Icons.Make(icon, 12, Theme.TextMain, 1.8), UI.Text(title, 12, FontWeights.Medium));
                ((FrameworkElement)((Panel)face).Children[1]).Margin = new Thickness(5, 0, 0, 0);
                var b = Flat(face, double.NaN, 26, Theme.Brush(0x000000, 15), 8);
                face.Margin = new Thickness(9, 0, 9, 0);
                b.Margin = new Thickness(6, 0, 0, 0);
                b.Click += (s, e) => { a(); canvas.Focus(); };
                return b;
            }
            sp.Children.Add(Small("copy", "Copiar", () => M.CopyHex(c)));
            sp.Children.Add(Small("pencil", "Usar", () => M.UsePickedColor()));
            sp.Children.Add(Small("plus", "Guardar", () => M.SavePickedColor()));
            return sp;
        }

        // ---------- Recortar una imagen ----------

        FrameworkElement ImageCropBar(Annotation a)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            bool cropping = M.ImageCropId == a.Id;
            var face = Inline(Icons.Make(cropping ? "check" : "crop", 13, cropping ? Brushes.White : Theme.TextMain, 2), UI.Text(cropping ? "Listo" : "Recortar imagen", 12, FontWeights.Medium, cropping ? Brushes.White : Theme.TextMain));
            ((FrameworkElement)((Panel)face).Children[1]).Margin = new Thickness(6, 0, 0, 0);
            var b = Flat(face, double.NaN, 28, cropping ? Theme.Accent : Theme.Brush(0x000000, 15));
            face.Margin = new Thickness(10, 0, 10, 0);
            b.Click += (s, e) =>
            {
                if (cropping) { M.ImageCropId = null; M.Notify(); } else M.BeginImageCrop(a.Id);
                RebuildOptions(); canvas.Focus();
            };
            sp.Children.Add(b);
            if (a.ImageCrop.HasValue)
            {
                var whole = Flat(UI.Text("Imagen entera", 12, FontWeights.Medium), double.NaN, 28, Theme.Brush(0x000000, 15));
                ((FrameworkElement)whole.Content).Margin = new Thickness(10, 0, 10, 0);
                whole.Margin = new Thickness(6, 0, 0, 0);
                whole.Click += (s, e) => { M.ResetImageCrop(a.Id); RebuildOptions(); canvas.Focus(); };
                sp.Children.Add(whole);
            }
            return sp;
        }

        void Add(UIElement e) { if (e is FrameworkElement f) f.Margin = new Thickness(6, 0, 0, 0); options.Children.Add(e); }

        Button TextSizePicker() => Picker(Face(UI.Text($"{(int)M.FontSizePt} pt", 12, FontWeights.Medium)), EditorModel.TextSizes
            .Select(s => new PickItem($"{(int)s} pt", null, (int)M.FontSizePt == (int)s, () =>
            {
                // Escribiendo: el tamaño va a lo seleccionado (o a todo si no hay selección).
                if (canvas.IsEditingText) canvas.ApplyEditingSize(s * M.Scale); else M.SetFontSize(s);
            })).ToList(), 110);

        /// <summary>Cuentagotas: el próximo clic en la captura toma su color y lo agrega a «Mis colores».</summary>
        void BeginEyedropper()
        {
            QuickPalette.CloseCurrent();
            M.Eyedropping = true;
            canvas.Focus();
        }

        /// <summary>Sello elegido en la barra; abre la cuadrícula de sellos.</summary>
        Button StampPicker()
        {
            var face = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 8, 0) };
            face.Children.Add(new Image { Source = Stamps.Preview(M.StampGlyph, Stamps.IsSymbol(M.StampGlyph) ? M.Color : Colors.Black, 16), Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center });
            var chev = Icons.Make("chevronDown", 8, Theme.TextSoft, 2); chev.Margin = new Thickness(5, 0, 0, 0);
            face.Children.Add(chev);
            var b = Flat(face, double.NaN, 30, Theme.Brush(0x000000, 15));
            b.Click += (s, e) =>
            {
                Popup pop = null;
                var grid = StampGrid(g => { pop.IsOpen = false; M.SetStampGlyph(g); RebuildOptions(); });
                pop = OpenPopup(b, new Border { Background = Brushes.White, CornerRadius = new CornerRadius(12), Padding = new Thickness(12), Margin = new Thickness(10), BorderBrush = Theme.Line, BorderThickness = new Thickness(1), Effect = UI.Shadow(16, 0.2, 3), Child = grid });
            };
            return b;
        }

        /// <summary>Cuadrícula de sellos (barra de arriba y paleta del clic derecho).</summary>
        public FrameworkElement StampGrid(Action<string> pick, int columns = 5)
        {
            var wrap = new WrapPanel { Width = columns * 34 };
            foreach (var g in Stamps.All)
            {
                var gg = g;
                bool on = M.StampGlyph == g;
                var img = new Image { Source = Stamps.Preview(g, Stamps.IsSymbol(g) ? M.Color : Colors.Black, 18), Width = 17, Height = 17 };
                var bt = Flat(img, 28, 28, on ? Theme.AccentSoft : Theme.Brush(0x000000, 12), 7);
                bt.Margin = new Thickness(0, 0, 6, 6);
                bt.Click += (s, e) => pick(gg);
                QuickPalette.Soft(bt);
                wrap.Children.Add(bt);
            }
            return wrap;
        }

        Button StyleMenu(string icon, List<PickItem> items)
        {
            var b = Picker(Face(Icons.Make(icon, 15)), items);
            return b;
        }

        FrameworkElement CornerSlider() => Labeled("corner", WideSlider(0, 80, M.RectRadius, v => M.SetRectRadius(v), 100));

        FrameworkElement CountSlider(string icon, double value, Action<double> set)
        {
            var val = UI.Text(((int)Math.Round(value)).ToString(), 12, FontWeights.SemiBold);
            val.Width = 18;
            return Labeled(icon, WideSlider(3, 12, value, v => { set(Math.Round(v)); val.Text = ((int)Math.Round(v)).ToString(); }, 110, true), val);
        }

        Button ColorButton(bool box)
        {
            FrameworkElement swatch;
            if (box)
            {
                var fill = M.TextBoxColor ?? (M.TextStyle == TextStyle.Outlined ? Colors.White : EditorRender.BoxFill(new Annotation { Color = M.Color, TextStyle = M.TextStyle }));
                var g = new Grid { Width = 22, Height = 16 };
                g.Children.Add(new Border { CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(fill), BorderBrush = Theme.Brush(0x000000, 50), BorderThickness = new Thickness(1) });
                var a = UI.Text("A", 10, FontWeights.Bold, new SolidColorBrush(M.Color));
                a.HorizontalAlignment = HorizontalAlignment.Center;
                g.Children.Add(a);
                swatch = g;
            }
            else swatch = new Ellipse { Width = 18, Height = 18, Fill = new SolidColorBrush(M.Color), Stroke = Theme.Brush(0x000000, 50), StrokeThickness = 1 };
            var b = Flat(Face(swatch), double.NaN, 30, Theme.Brush(0x000000, 15));
            ((FrameworkElement)b.Content).Margin = new Thickness(8, 0, 8, 0);
            b.Click += (s, e) => OpenColorList(b, box);
            return b;
        }

        /// <summary>Lista de colores (no se cierra al elegir: ✕ o clic fuera). Mis colores: arrastra para ordenar, clic derecho › Eliminar.</summary>
        void OpenColorList(FrameworkElement target, bool box)
        {
            Popup pop = null;
            FrameworkElement Build()
            {
                var cur = box ? M.TextBoxColor : M.Color;
                var sp = new StackPanel();
                var top = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
                var x = Flat(Icons.Make("close", 10, Theme.TextSoft, 2.4), 22, 22, Theme.Brush(0x000000, 12), 11);
                x.Click += (s, e) => pop.IsOpen = false;
                DockPanel.SetDock(x, Dock.Right);
                top.Children.Add(x);
                top.Children.Add(new Border());
                sp.Children.Add(top);
                if (box)
                {
                    var auto = UI.Btn("Automático", () => { M.SetTextBoxColor(null); pop.Child = Build(); });
                    if (M.TextBoxColor == null) auto.Background = Theme.AccentSoft;
                    auto.HorizontalAlignment = HorizontalAlignment.Left;
                    auto.Margin = new Thickness(0, 0, 0, 10);
                    sp.Children.Add(auto);
                }
                var cols = new StackPanel { Orientation = Orientation.Horizontal };
                bool names = Settings.Current.ShowColorNames;
                var basic = new StackPanel { Width = names ? 130 : 32 };
                foreach (var (n, h) in Theme.NamedColors)
                {
                    var c = Theme.Hex(h);
                    basic.Children.Add(ColorRow(c, names ? n : null, cur.HasValue && cur.Value == c, () => { Pick(c, box); pop.Child = Build(); }));
                }
                cols.Children.Add(basic);
                var mine = new StackPanel { Margin = new Thickness(22, 0, 0, 0), Width = names ? 120 : 40, MinHeight = Theme.NamedColors.Length * 30 };
                mine.Children.Add(UI.Text("Mis colores", 11, FontWeights.SemiBold, Theme.TextSoft));
                if (M.CustomColors.Count == 0) mine.Children.Add(UI.Text("Aún no hay", 12, null, Theme.Brush(0xB0B0B8)));
                var list = M.CustomColors.ToList();
                for (int i = 0; i < list.Count; i++)
                {
                    var hex = list[i];
                    var c = Theme.FromHexString(hex);
                    var r = ColorRow(c, names ? hex.ToUpperInvariant() : null, cur.HasValue && cur.Value == c, () => { Pick(c, box); pop.Child = Build(); });
                    var menu = new ContextMenu();
                    var del = new MenuItem { Header = "Eliminar color" };
                    del.Click += (s, e) => { M.RemoveCustomColor(hex); pop.Child = Build(); };
                    menu.Items.Add(del);
                    r.ContextMenu = menu;
                    // Arrastrar para ordenar (arriba o abajo).
                    int idx = i;
                    Point start = default; bool dragging = false;
                    r.PreviewMouseLeftButtonDown += (s, e) => { start = e.GetPosition(mine); dragging = false; };
                    r.PreviewMouseMove += (s, e) =>
                    {
                        if (e.LeftButton != MouseButtonState.Pressed) return;
                        var p = e.GetPosition(mine);
                        if (!dragging && Math.Abs(p.Y - start.Y) > 5) { dragging = true; r.CaptureMouse(); }
                        if (dragging) r.RenderTransform = new TranslateTransform(0, p.Y - start.Y);
                    };
                    r.PreviewMouseLeftButtonUp += (s, e) =>
                    {
                        if (!dragging) return;
                        r.ReleaseMouseCapture();
                        var p = e.GetPosition(mine);
                        int to = Math.Max(0, Math.Min(list.Count - 1, idx + (int)Math.Round((p.Y - start.Y) / 30)));
                        M.MoveCustomColor(hex, to);
                        pop.Child = Build();
                        e.Handled = true;
                    };
                    mine.Children.Add(r);
                }
                cols.Children.Add(mine);
                sp.Children.Add(cols);
                sp.Children.Add(new Border { Height = 1, Background = Theme.Line, Margin = new Thickness(0, 10, 0, 10) });
                var addRow = new StackPanel { Orientation = Orientation.Horizontal };
                var plus = new Grid { Width = 20, Height = 20 };
                plus.Children.Add(new Ellipse { Fill = Theme.AccentSoft });
                var pic = Icons.Make("plus", 12, Theme.Accent, 2.4);
                var rt = new RotateTransform(); pic.RenderTransform = rt; pic.RenderTransformOrigin = new Point(0.5, 0.5);
                plus.Children.Add(pic);
                addRow.Children.Add(plus);
                var at = UI.Text("Agregar color", 12.5, FontWeights.Medium, Theme.Accent); at.Margin = new Thickness(8, 0, 0, 0);
                addRow.Children.Add(at);
                var add = Flat(addRow, double.NaN, 26, null);
                add.HorizontalAlignment = HorizontalAlignment.Left;
                add.MouseEnter += (s, e) => rt.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(90, TimeSpan.FromMilliseconds(200)));
                add.MouseLeave += (s, e) => rt.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(200)));
                add.Click += (s, e) =>
                {
                    pop.IsOpen = false;
                    var startC = box ? (M.TextBoxColor ?? Colors.White) : M.Color;
                    var dlg = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(startC.R, startC.G, startC.B) };
                    if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                    var c = Color.FromRgb(dlg.Color.R, dlg.Color.G, dlg.Color.B);
                    if (box) { M.AddCustomColor(c, false); M.SetTextBoxColor(c); } else M.AddCustomColor(c, true);
                };
                sp.Children.Add(add);
                // Cuentagotas: el próximo clic en la captura toma su color y lo agrega a «Mis colores».
                var dropRow = new StackPanel { Orientation = Orientation.Horizontal };
                var dropIc = new Grid { Width = 20, Height = 20 };
                dropIc.Children.Add(new Ellipse { Fill = Theme.AccentSoft });
                var dpic = Icons.Make("eyedropper", 12, Theme.Accent, 2); dpic.HorizontalAlignment = HorizontalAlignment.Center; dpic.VerticalAlignment = VerticalAlignment.Center;
                dropIc.Children.Add(dpic);
                dropRow.Children.Add(dropIc);
                var dt = UI.Text(EditorKeys.Tip("Cuentagotas", EditorKeyAction.Eyedropper), 12.5, FontWeights.Medium, Theme.Accent); dt.Margin = new Thickness(8, 0, 0, 0);
                dropRow.Children.Add(dt);
                var drop = Flat(dropRow, double.NaN, 26, null);
                drop.HorizontalAlignment = HorizontalAlignment.Left;
                drop.Margin = new Thickness(0, 4, 0, 0);
                drop.Click += (s, e) => { pop.IsOpen = false; BeginEyedropper(); };
                sp.Children.Add(drop);
                // El código del color, para copiarlo.
                sp.Children.Add(HexRow(box ? M.TextBoxColor : M.Color, c => M.CopyHex(c)));
                return new Border { Background = Brushes.White, CornerRadius = new CornerRadius(12), Padding = new Thickness(16), Margin = new Thickness(10), BorderBrush = Theme.Line, BorderThickness = new Thickness(1), Effect = UI.Shadow(16, 0.2, 3), Child = sp };
            }
            pop = OpenPopup(target, Build());
            pop.Closed += (s, e) => RebuildOptions();
        }

        void Pick(Color c, bool box) { if (box) M.SetTextBoxColor(c); else M.SetColor(c); }

        static FrameworkElement ColorRow(Color c, string name, bool selected, Action click)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Height = 30, Background = Brushes.Transparent, Cursor = Cursors.Hand };
            var g = new Grid { Width = 22, Height = 22, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(new Ellipse { Fill = new SolidColorBrush(c), Stroke = Theme.Brush(0x000000, 40), StrokeThickness = 1 });
            if (selected) g.Children.Add(new Ellipse { Width = 28, Height = 28, Margin = new Thickness(-3), Stroke = Theme.Accent, StrokeThickness = 2 });
            var st = new ScaleTransform(1, 1); g.RenderTransform = st; g.RenderTransformOrigin = new Point(0.5, 0.5);
            sp.Children.Add(g);
            if (name != null) { var t = UI.Text(name, 12.5); t.Margin = new Thickness(10, 0, 0, 0); sp.Children.Add(t); }
            void To(double v) { var an = new DoubleAnimation(v, TimeSpan.FromMilliseconds(120)); st.BeginAnimation(ScaleTransform.ScaleXProperty, an); st.BeginAnimation(ScaleTransform.ScaleYProperty, an); }
            sp.MouseEnter += (s, e) => To(1.14);
            sp.MouseLeave += (s, e) => To(1);
            sp.MouseLeftButtonUp += (s, e) => { if (e.Handled) return; To(0.88); click(); };
            return sp;
        }

        Button WidthButton()
        {
            var line = new Line { X1 = 3, Y1 = 15, X2 = 15, Y2 = 3, Stroke = Theme.TextMain, StrokeThickness = Math.Min(6, Math.Max(1, M.WidthPt * 0.6)), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 18, Height = 18 };
            var b = Flat(Face(line), double.NaN, 30, Theme.Brush(0x000000, 15));
            ((FrameworkElement)b.Content).Margin = new Thickness(8, 0, 8, 0);
            b.Click += (s, e) =>
            {
                Popup pop = null;
                var sp = new StackPanel();
                foreach (var w in EditorModel.WidthPresets)
                {
                    var ww = w;
                    var l = new Line { X1 = 12, Y1 = 24, X2 = 36, Y2 = 8, Stroke = Theme.TextMain, StrokeThickness = w, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 48, Height = 32 };
                    var it = Flat(l, 48, 32, Math.Abs(M.WidthPt - w) < 0.01 ? Theme.AccentSoft : null, 8);
                    it.Click += (o, a) => { pop.IsOpen = false; M.SetWidth(ww); };
                    QuickPalette.Soft(it);
                    sp.Children.Add(it);
                }
                pop = OpenPopup(b, new Border { Background = Brushes.White, CornerRadius = new CornerRadius(12), Padding = new Thickness(8), Margin = new Thickness(10), BorderBrush = Theme.Line, BorderThickness = new Thickness(1), Effect = UI.Shadow(16, 0.2, 3), Child = sp });
            };
            return b;
        }

        Button CounterOptions()
        {
            var b = Flat(Face(UI.Text(ToolInfo.Label(M.CounterStyle, Math.Max(1, M.CounterStart)), 12, FontWeights.Bold)), double.NaN, 30, Theme.Brush(0x000000, 15));
            ((FrameworkElement)b.Content).Margin = new Thickness(8, 0, 8, 0);
            b.Click += (s, e) =>
            {
                Popup pop = null;
                var sp = new StackPanel { Width = 290 };
                foreach (CounterStyle st in Enum.GetValues(typeof(CounterStyle)))
                {
                    var s2 = st;
                    var row = new StackPanel { Orientation = Orientation.Horizontal };
                    var ck = Icons.Make("check", 12, Theme.Accent, 2.4); ck.Opacity = M.CounterStyle == st ? 1 : 0; ck.Margin = new Thickness(4, 0, 10, 0);
                    row.Children.Add(ck); row.Children.Add(UI.Text(ToolInfo.Title(st), 13));
                    var it = Flat(row, double.NaN, 30, null, 7);
                    it.HorizontalContentAlignment = HorizontalAlignment.Left;
                    it.HorizontalAlignment = HorizontalAlignment.Stretch;
                    it.Click += (o, a) => { pop.IsOpen = false; M.SetCounterStyle(s2); };
                    sp.Children.Add(it);
                }
                sp.Children.Add(new Border { Height = 1, Background = Theme.Line, Margin = new Thickness(0, 6, 0, 6) });
                var start = new DockPanel();
                start.Children.Add(UI.Text("Número inicial:", 13));
                var tb = new TextBox { Style = Theme.Style("Field"), Width = 60, Text = M.CounterStart.ToString(), HorizontalContentAlignment = HorizontalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
                tb.TextChanged += (o, a) => { if (int.TryParse(tb.Text, out int v)) M.SetCounterStart(v); };
                start.Children.Add(tb);
                sp.Children.Add(start);
                sp.Children.Add(new Border { Height = 1, Background = Theme.Line, Margin = new Thickness(0, 6, 0, 6) });
                // Paso a paso: cada número se une con el siguiente con una flecha suave.
                var steps = StepsToggle(() => { pop.IsOpen = false; });
                sp.Children.Add(steps);
                if (M.CounterArrows) sp.Children.Add(CounterLinkOptions(() => { pop.IsOpen = false; }));
                sp.Children.Add(new Border { Height = 1, Background = Theme.Line, Margin = new Thickness(0, 6, 0, 6) });
                sp.Children.Add(UI.Text("Tamaño", 13));
                var sizes = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
                foreach (var (n, v) in new[] { ("Pequeño", 1.0), ("Mediano", 3.0), ("Grande", 5.0), ("Muy grande", 8.0) })
                {
                    var vv = v;
                    var sb = Flat(UI.Text(n, 11, FontWeights.Medium), double.NaN, 24, Math.Abs(M.WidthPt - v) < 0.01 ? Theme.AccentSoft : Theme.Brush(0x000000, 15), 7);
                    ((FrameworkElement)sb.Content).Margin = new Thickness(8, 0, 8, 0);
                    sb.Margin = new Thickness(0, 0, 6, 0);
                    sb.Click += (o, a) => M.SetWidth(vv);
                    QuickPalette.Soft(sb);
                    sizes.Children.Add(sb);
                }
                sp.Children.Add(sizes);
                pop = OpenPopup(b, new Border { Background = Brushes.White, CornerRadius = new CornerRadius(12), Padding = new Thickness(14), Margin = new Thickness(10), BorderBrush = Theme.Line, BorderThickness = new Thickness(1), Effect = UI.Shadow(16, 0.2, 3), Child = sp });
            };
            return b;
        }

        /// <summary>Flechas del «Paso a paso»: qué tan transparentes y de qué color.</summary>
        public static FrameworkElement CounterLinkOptionsFor(EditorModel M, Action changed, double width = 260)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 6, 0, 2) };
            var head = new DockPanel();
            head.Children.Add(Icons.Make("contrast", 11, Theme.TextSoft));
            var tt = UI.Text("Transparencia", 11, FontWeights.SemiBold, Theme.TextSoft); tt.Margin = new Thickness(6, 0, 0, 0);
            head.Children.Add(tt);
            sp.Children.Add(head);
            var sl = UI.Slider(0, 0.9, 1 - M.CounterLinkOpacity, v => M.SetCounterLinkOpacity(1 - v), width);
            sl.Margin = new Thickness(0, 4, 0, 6);
            sp.Children.Add(sl);
            var row = new WrapPanel();
            bool auto = !M.CounterLinkColor.HasValue;
            var autoB = new Button { Content = UI.Text("Auto", 10, FontWeights.SemiBold), Padding = new Thickness(6, 1, 6, 1), Height = 20, Margin = new Thickness(0, 0, 5, 0), Cursor = Cursors.Hand, Style = Theme.Style("IconBtn"), Background = auto ? Theme.AccentSoft : Theme.Brush(0x000000, 15) };
            autoB.Click += (s, e) => { M.SetCounterLinkColor(null); changed?.Invoke(); };
            row.Children.Add(autoB);
            foreach (var (name, hex) in Theme.NamedColors.Take(8))
            {
                var col = Theme.Hex(hex);
                bool on = M.CounterLinkColor.HasValue && M.CounterLinkColor.Value == col;
                var dot = new Button { Width = 18, Height = 18, Margin = new Thickness(0, 0, 4, 0), Cursor = Cursors.Hand, Style = Theme.Style("IconBtn"),
                    Content = new Ellipse { Width = 15, Height = 15, Fill = new SolidColorBrush(col), Stroke = on ? Theme.Accent : Theme.Brush(0x000000, 40), StrokeThickness = on ? 2 : 1 } };
                dot.Click += (s, e) => { M.SetCounterLinkColor(col); changed?.Invoke(); };
                UI.Tip(dot, name, true);
                row.Children.Add(dot);
            }
            sp.Children.Add(row);
            return sp;
        }

        FrameworkElement CounterLinkOptions(Action changed) => CounterLinkOptionsFor(M, changed);

        /// <summary>Código del color (p. ej. «#FF2D2D») con un botón para copiarlo.</summary>
        public static FrameworkElement HexRow(Color? c, Action<Color> copy)
        {
            var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0), Height = 24 };
            if (!c.HasValue) return row;
            var col = c.Value;
            var dot = new Ellipse { Width = 14, Height = 14, Fill = new SolidColorBrush(col), Stroke = Theme.Brush(0x000000, 40), StrokeThickness = 1, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(dot);
            var b = new Button { Width = 26, Height = 22, Cursor = Cursors.Hand, Style = Theme.Style("IconBtn"), Background = Theme.AccentSoft, Content = Icons.Make("copy", 12, Theme.Accent, 1.8) };
            b.Click += (s, e) => copy(col);
            UI.Tip(b, "Copiar el código", true);
            DockPanel.SetDock(b, Dock.Right);
            row.Children.Add(b);
            var t = new TextBox { Text = $"#{col.R:X2}{col.G:X2}{col.B:X2}", IsReadOnly = true, BorderThickness = new Thickness(0), Background = Brushes.Transparent, FontFamily = Theme.FontMono, FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            row.Children.Add(t);
            return row;
        }

        /// <summary>Interruptor «Paso a paso» (flechas entre los números).</summary>
        FrameworkElement StepsToggle(Action after)
        {
            var row = new DockPanel { Height = 30 };
            var ic = Icons.Make("steps", 15, M.CounterArrows ? Theme.Accent : Theme.TextMain);
            row.Children.Add(ic);
            var sw = new Border { Width = 30, Height = 18, CornerRadius = new CornerRadius(9), Background = M.CounterArrows ? Theme.Accent : Theme.Brush(0x000000, 38), HorizontalAlignment = HorizontalAlignment.Right };
            var knob = new Ellipse { Width = 14, Height = 14, Fill = Brushes.White, HorizontalAlignment = M.CounterArrows ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new Thickness(2, 0, 2, 0), Effect = UI.Shadow(2, 0.2, 0.5) };
            sw.Child = knob;
            DockPanel.SetDock(sw, Dock.Right);
            row.Children.Add(sw);
            var t = UI.Text("Paso a paso", 13); t.Margin = new Thickness(8, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(t);
            var b = Flat(row, double.NaN, 30, null, 7);
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.Click += (s, e) => { M.SetCounterArrows(!M.CounterArrows); after?.Invoke(); };
            return b;
        }

        /// <summary>Giro: ↺ y ↻ de 15° en 15°, el ángulo exacto escrito y volver a 0°.</summary>
        FrameworkElement RotationField(Annotation sel)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var tb = new TextBox { Width = 38, Text = Math.Round(sel.Rotation, 1).ToString(), BorderThickness = new Thickness(0), Background = Brushes.Transparent, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold, FontSize = 12 };
            void Commit()
            {
                var s = tb.Text.Replace(",", ".").Replace("°", "").Trim();
                if (double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v)) M.SetRotation(v);
                RebuildOptions();
            }
            tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) { Commit(); canvas.Focus(); e.Handled = true; } };
            tb.LostKeyboardFocus += (s, e) => Commit();
            sp.Children.Add(IconButton("rotateLeft", "Girar 15° a la izquierda", () => { M.SetRotation(sel.Rotation - 15); RebuildOptions(); }, true, 13));
            sp.Children.Add(tb);
            sp.Children.Add(UI.Text("°", 12, FontWeights.SemiBold));
            sp.Children.Add(IconButton("rotateRight", "Girar 15° a la derecha", () => { M.SetRotation(sel.Rotation + 15); RebuildOptions(); }, true, 13));
            if (Math.Abs(sel.Rotation) > 0.001)
                sp.Children.Add(IconButton("undo", "Quitar el giro (0°)", () => { M.SetRotation(0); RebuildOptions(); }, true, 13));
            return new Border { CornerRadius = new CornerRadius(9), Background = Theme.Brush(0x000000, 15), Padding = new Thickness(4, 0, 4, 0), Height = 30, Child = sp };
        }

        /// <summary>Negrita, cursiva, subrayado y tachado de todo el texto elegido (mientras se escribe: Ctrl+B, I, U).</summary>
        FrameworkElement TextFormatBar()
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            Button F(string label, FontWeight w, FontStyle st, TextDecorationCollection deco, string kind, string tip)
            {
                var t = new TextBlock { Text = label, FontWeight = w, FontStyle = st, TextDecorations = deco, FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
                var b = Flat(t, 28, 28, null, 7);
                UI.Tip(b, tip);
                b.Click += (s, e) => ToggleWholeText(kind);
                return b;
            }
            sp.Children.Add(F("N", FontWeights.Bold, FontStyles.Normal, null, "bold", "Negrita (Ctrl+B)"));
            sp.Children.Add(F("K", FontWeights.Normal, FontStyles.Italic, null, "italic", "Cursiva (Ctrl+I)"));
            sp.Children.Add(F("S", FontWeights.Normal, FontStyles.Normal, TextDecorations.Underline, "underline", "Subrayado (Ctrl+U)"));
            sp.Children.Add(F("abc", FontWeights.Normal, FontStyles.Normal, TextDecorations.Strikethrough, "strike", "Tachado"));
            return new Border { CornerRadius = new CornerRadius(9), Background = Theme.Brush(0x000000, 15), Padding = new Thickness(2, 1, 2, 1), Child = sp };
        }

        void ToggleWholeText(string kind)
        {
            var a = M.Selected;
            if (a == null || a.Tool != Tool.Text || string.IsNullOrEmpty(a.Text)) return;
            M.PushUndo();
            int len = a.Text.Length;
            bool all(Func<TextSpan, bool> has) => a.Spans.Any(s => s.Start <= 0 && s.Start + s.Length >= len && has(s));
            switch (kind)
            {
                case "bold":
                    bool notBold = all(s => s.Bold == false);
                    foreach (var s in a.Spans) s.Bold = null;
                    if (!notBold) a.Spans.Add(new TextSpan { Start = 0, Length = len, Bold = false });
                    break;
                case "italic":
                    bool it = all(s => s.Italic == true);
                    foreach (var s in a.Spans) s.Italic = null;
                    if (!it) a.Spans.Add(new TextSpan { Start = 0, Length = len, Italic = true });
                    break;
                case "underline":
                    bool u = all(s => s.Underline);
                    foreach (var s in a.Spans) s.Underline = false;
                    if (!u) a.Spans.Add(new TextSpan { Start = 0, Length = len, Underline = true });
                    break;
                default:
                    bool k = all(s => s.Strike);
                    foreach (var s in a.Spans) s.Strike = false;
                    if (!k) a.Spans.Add(new TextSpan { Start = 0, Length = len, Strike = true });
                    break;
            }
            a.Spans.RemoveAll(s => s.Bold == null && s.Italic == null && !s.Underline && !s.Strike && string.IsNullOrEmpty(s.Color));
            M.Notify();
        }

        void ToggleCrop()
        {
            canvas.CommitText();
            QuickPalette.CloseCurrent();
            if (M.CropMode) M.ApplyCrop(); else M.EnterCrop();
            canvas.FitToWindow();
        }

        void ToggleSidebar()
        {
            showSidebar = !showSidebar;
            Settings.Current.EditorSidebar = showSidebar;
            Settings.Save();
            if (showSidebar && !M.HasBackground) { M.BgKind = BGKind.Gradient; M.NotifyOptions(); }
            RefreshSidebar();
            RebuildTop();
        }

        void ToggleLayers()
        {
            showLayers = !showLayers;
            Settings.Current.EditorLayers = showLayers;
            Settings.Save();
            RebuildTop();
            RebuildLayers();
        }

        void UpdateUndo()
        {
            if (undoBtn != null && undoBtn.IsEnabled != M.CanUndo) RebuildTopLater();
            if (redoBtn != null && redoBtn.IsEnabled != M.CanRedo) RebuildTopLater();
        }

        bool topQueued;
        void RebuildTopLater()
        {
            if (topQueued) return;
            topQueued = true;
            Dispatcher.BeginInvoke(new Action(() => { topQueued = false; if (!M.CropMode) RebuildTopSafe(); }), System.Windows.Threading.DispatcherPriority.Background);
        }

        // ---------- Barra inferior ----------

        void RebuildBottom()
        {
            var g = new DockPanel { LastChildFill = true, Margin = new Thickness(14, 0, 14, 0) };
            var zoomItems = new List<PickItem> { new PickItem("Ajustar a la ventana", null, canvas.Fit, () => canvas.FitToWindow()) };
            foreach (var z in new[] { 0.25, 0.5, 0.75, 1.0, 1.5, 2.0, 3.0 })
            {
                var zz = z;
                zoomItems.Add(new PickItem($"{(int)(z * 100)} %", null, !canvas.Fit && Math.Abs(canvas.RealZoom - z) < 0.001, () => { canvas.SetRealZoom(zz); RebuildBottom(); }) { Divider = z == 0.25 });
            }
            var zoom = Picker(UI.Text(canvas.Fit ? "Ajustar" : $"{Math.Round(canvas.RealZoom * 100)} %", 12, FontWeights.Medium), zoomItems, 180);
            zoom.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(zoom, Dock.Left);
            g.Children.Add(zoom);
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (!M.CropMode)
            {
                right.Children.Add(BottomIcon("share", "Compartir", Share));
                right.Children.Add(BottomIcon("pin", LocalPinTip(), Pin));
                right.Children.Add(BottomIcon("copy", "Copiar (Ctrl+C)", CopyAndPark));
            }
            DockPanel.SetDock(right, Dock.Right);
            g.Children.Add(right);
            FrameworkElement center;
            if (M.CropMode)
            {
                center = UI.Btn("Revertir al original", () => { M.RevertToOriginal(); canvas.FitToWindow(); });
            }
            else
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(Icons.Make("drag", 13, Theme.Brush(0xB0B0B8)));
                var t = UI.Text("Arrastrar", 12, FontWeights.Medium); t.Margin = new Thickness(8, 0, 8, 0);
                sp.Children.Add(t);
                sp.Children.Add(Icons.Make("drag", 13, Theme.Brush(0xB0B0B8)));
                var cap = new Border { CornerRadius = new CornerRadius(15), BorderBrush = Theme.Brush(0x000000, 38), BorderThickness = new Thickness(1), Padding = new Thickness(16, 0, 16, 0), Height = 30, Child = sp, Background = Brushes.Transparent, Cursor = Cursors.SizeAll };
                cap.PreviewMouseLeftButtonDown += (s, e) => { e.Handled = true; DragOut(); };
                center = cap;
            }
            center.HorizontalAlignment = HorizontalAlignment.Center;
            center.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(center);
            bottomHost.Child = g;
        }

        static Button BottomIcon(string icon, string tip, Action click)
        {
            var b = Flat(Icons.Make(icon, 15), 38, 30, Theme.Brush(0x000000, 15));
            b.Margin = new Thickness(6, 0, 0, 0);
            UI.Tip(b, tip);
            b.Click += (s, e) => click();
            return b;
        }

        static string LocalPinTip()
        {
            var p = Settings.Current.LocalPin;
            return p == null ? "Fijar en pantalla" : $"Fijar en pantalla ({p.Display})";
        }

        // ---------- Capas ----------

        void BuildLayersPanel()
        {
            var dp = new DockPanel();
            var head = new DockPanel { Margin = new Thickness(14, 12, 14, 6) };
            layersCount = UI.Text("0", 11, FontWeights.Medium, Theme.TextSoft);
            DockPanel.SetDock(layersCount, Dock.Right);
            head.Children.Add(layersCount);
            head.Children.Add(UI.Text("Capas", 13, FontWeights.SemiBold));
            DockPanel.SetDock(head, Dock.Top);
            dp.Children.Add(head);
            dp.Children.Add(new ScrollViewer { Content = layersList, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            layersPanel.Child = dp;
        }

        bool layersQueued;
        void RebuildLayersLater()
        {
            if (layersQueued || layersPanel.Visibility != Visibility.Visible) return;
            layersQueued = true;
            Dispatcher.BeginInvoke(new Action(() => { layersQueued = false; RebuildLayers(); }), System.Windows.Threading.DispatcherPriority.Background);
        }

        /// <summary>Color suave fijo para cada grupo.</summary>
        static Brush GroupTint(Guid g)
        {
            var tints = new uint[] { 0xFF2D78, 0xFF8A00, 0x30B0C7, 0xAF52DE, 0x34C759, 0x0A84FF, 0x00C7BE, 0x5856D6 };
            int h = g.GetHashCode() & 0x7fffffff;
            return Theme.Brush(tints[h % tints.Length]);
        }

        void RebuildLayers()
        {
            if (layersPanel.Visibility != Visibility.Visible) return;
            layersList.Children.Clear();
            if (layersCount != null) layersCount.Text = M.Annotations.Count.ToString();
            if (M.Annotations.Count == 0)
            {
                var t = UI.Text("Aquí aparecen las anotaciones que agregues.", 11, null, Theme.TextSoft, true);
                t.Margin = new Thickness(14, 0, 14, 0);
                layersList.Children.Add(t);
                return;
            }
            for (int i = M.Annotations.Count - 1; i >= 0; i--)
            {
                var a = M.Annotations[i];
                int index = i;
                var row = new Grid { Height = 34, Background = Brushes.Transparent };
                for (int c = 0; c < 8; c++) row.ColumnDefinitions.Add(new ColumnDefinition { Width = c == 2 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
                var handle = new Border { Width = 22, Background = Brushes.Transparent, Cursor = Cursors.SizeNS, Child = Icons.Make("drag", 13, Theme.Brush(0x000000, 115)) };
                handle.MouseLeftButtonDown += (s, e) =>
                {
                    DragDrop.DoDragDrop(handle, a.Id.ToString(), DragDropEffects.Move);
                    e.Handled = true;
                };
                row.Children.Add(handle);
                var icon = Icons.Make(ToolInfo.Icon(a.Tool), 14, ToolInfo.UsesColor(a.Tool) ? new SolidColorBrush(a.Color) : (Brush)Theme.TextSoft);
                icon.Margin = new Thickness(4, 0, 6, 0);
                Grid.SetColumn(icon, 1);
                row.Children.Add(icon);
                var name = UI.Text(M.LayerName(a), 12, null, Theme.TextMain);
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                Grid.SetColumn(name, 2);
                row.Children.Add(name);
                if (a.IsRotated)
                {
                    var rt = UI.Text($"{Math.Round(a.Rotation)}°", 10, FontWeights.Medium, Theme.TextSoft);
                    rt.Margin = new Thickness(4, 0, 0, 0);
                    Grid.SetColumn(rt, 3);
                    row.Children.Add(rt);
                }
                if (a.GroupId.HasValue)
                {
                    // Marca de grupo: los del mismo grupo tienen el mismo color.
                    var gi = Icons.Make("group", 10, GroupTint(a.GroupId.Value), 2.2);
                    gi.Margin = new Thickness(4, 0, 0, 0);
                    Grid.SetColumn(gi, 4);
                    row.Children.Add(gi);
                }
                var lockB = Flat(Icons.Make(a.Locked ? "lockFill" : "unlock", 12, a.Locked ? Theme.Accent : Theme.Brush(0x000000, 90)), 22, 22, null, 6);
                lockB.Click += (s, e) => { M.ToggleLock(a.Id); RebuildLayers(); };
                Grid.SetColumn(lockB, 5);
                row.Children.Add(lockB);
                var eye = Flat(Icons.Make(a.Hidden ? "eyeSlash" : "eye", 12, a.Hidden ? Theme.TextSoft : Theme.Brush(0x1C1C1E, 190)), 22, 22, null, 6);
                eye.Click += (s, e) => { M.ToggleHidden(a.Id); RebuildLayers(); };
                Grid.SetColumn(eye, 6);
                row.Children.Add(eye);
                var trash = Flat(Icons.Make("trash", 12, Theme.Brush(0x1C1C1E, 140)), 22, 22, null, 6);
                trash.Click += (s, e) => { canvas.CommitText(); M.Delete(a.Id); RebuildLayers(); };
                Grid.SetColumn(trash, 7);
                row.Children.Add(trash);
                row.Opacity = a.Hidden ? 0.45 : 1;
                row.MouseRightButtonUp += (s, e) =>
                {
                    canvas.CommitText();
                    var menu = canvas.LayerMenu(a, false);
                    menu.Closed += (_, __) => RebuildLayers();
                    menu.PlacementTarget = row;
                    menu.Placement = PlacementMode.MousePoint;
                    menu.IsOpen = true;
                    e.Handled = true;
                };
                row.MouseLeftButtonDown += (s, e) =>
                {
                    if (e.ClickCount == 2) { Rename(row, name, a); e.Handled = true; return; }
                    if (a.Hidden) return;
                    canvas.CommitText();
                    // Ctrl + clic: varias capas a la vez (para moverlas, agruparlas o cambiarles el estilo juntas).
                    if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) M.ToggleInSelection(a.Id); else M.SelectOnly(a.Id);
                    M.Notify();
                    RebuildTop();
                    RebuildLayers();
                };
                row.AllowDrop = true;
                row.Drop += (s, e) =>
                {
                    if (e.Data.GetData(typeof(string)) is string sid && Guid.TryParse(sid, out var id) && id != a.Id)
                    {
                        M.Reorder(id, index);
                        RebuildLayers();
                    }
                };
                bool sel = M.IsSelected(a.Id);
                var border = new Border { CornerRadius = new CornerRadius(8), Child = row, Margin = new Thickness(6, 0, 6, 0), Padding = new Thickness(2, 0, 4, 0), Background = sel ? new SolidColorBrush(Color.FromArgb((byte)(a.Id == M.SelectedId ? 36 : 23), Theme.AccentColor.R, Theme.AccentColor.G, Theme.AccentColor.B)) : Brushes.Transparent };
                layersList.Children.Add(border);
            }
        }

        void Rename(Grid row, TextBlock name, Annotation a)
        {
            var tb = new TextBox { Style = Theme.Style("Field"), Text = M.LayerName(a), Margin = new Thickness(2, 3, 2, 3) };
            Grid.SetColumn(tb, 2);
            row.Children.Remove(name);
            row.Children.Add(tb);
            tb.Focus();
            tb.SelectAll();
            bool finished = false;
            void Finish() { if (finished) return; finished = true; M.Rename(a.Id, tb.Text); RebuildLayers(); }
            tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) { Finish(); e.Handled = true; } else if (e.Key == Key.Escape) { finished = true; RebuildLayers(); e.Handled = true; } };
            tb.LostKeyboardFocus += (s, e) => Finish();
        }

        // ---------- Fondo ----------

        readonly StackPanel side = new StackPanel { Margin = new Thickness(14, 14, 14, 16) };
        bool allGradients = true;
        static readonly uint[] PlainColors =
        {
            0x000000, 0xFFFFFF, 0xE11D48, 0xF97316, 0xF59E0B, 0x16A34A, 0x2563EB, 0x7C3AED,
            0x262626, 0xE5E7EB, 0xFCA5A5, 0xFDBA74, 0xFDE68A, 0x86EFAC, 0x93C5FD, 0xC4B5FD,
        };

        void BuildSidebar()
        {
            sidebar.Child = new ScrollViewer { Content = side, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            RefreshSidebar();
        }

        void Pick(Action set) { set(); M.NotifyOptions(); RefreshSidebar(); }

        void RefreshSidebar()
        {
            side.Children.Clear();
            var none = Flat(UI.Text("Ninguno", 13, FontWeights.Medium), double.NaN, 34, Theme.Brush(0x000000, 18), 10);
            none.HorizontalAlignment = HorizontalAlignment.Stretch;
            var noneWrap = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(2), BorderBrush = M.HasBackground ? Brushes.Transparent : Theme.Accent, Child = none };
            none.Click += (s, e) => Pick(() => M.BgKind = BGKind.None);
            side.Children.Add(noneWrap);

            var gh = new DockPanel { Margin = new Thickness(0, 16, 0, 8) };
            var more = Flat(UI.Text(allGradients ? "Ver menos" : "Ver más", 11, FontWeights.Medium, Theme.Accent), double.NaN, 20, null);
            more.Click += (s, e) => { allGradients = !allGradients; RefreshSidebar(); };
            DockPanel.SetDock(more, Dock.Right);
            gh.Children.Add(more);
            gh.Children.Add(UI.Text("Degradados", 12, FontWeights.SemiBold, Theme.TextSoft));
            side.Children.Add(gh);
            var grads = new WrapPanel();
            int count = allGradients ? Backgrounds.Gradients.Length : 10;
            for (int i = 0; i < count; i++)
            {
                int k = i;
                grads.Children.Add(Tile(new ImageBrush(Backgrounds.Swatch(i)), M.BgKind == BGKind.Gradient && M.BgGradient == i, () => Pick(() => { M.BgKind = BGKind.Gradient; M.BgGradient = k; })));
            }
            side.Children.Add(grads);

            side.Children.Add(SideTitle("Fondos de pantalla"));
            var walls = new WrapPanel();
            foreach (var f in Backgrounds.Wallpapers())
            {
                var file = f;
                var thumb = Imaging.LoadThumb(f, 120);
                if (thumb == null) continue;
                var tile = Tile(new ImageBrush(thumb) { Stretch = Stretch.UniformToFill }, M.BgKind == BGKind.Wallpaper && M.BgWallpaper == f, () => Pick(() => { M.BgKind = BGKind.Wallpaper; M.BgWallpaper = file; }));
                if (Backgrounds.IsUserWallpaper(f))
                {
                    // Los fondos propios se pueden borrar (× al pasar el puntero o clic derecho); los de fábrica no.
                    var grid = new Grid { Margin = tile.Margin };
                    tile.Margin = new Thickness(0);
                    grid.Children.Add(tile);
                    var x = Flat(Icons.Make("close", 8, Brushes.White, 2.6), 16, 16, Theme.Brush(0x000000, 166), 8);
                    x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Top;
                    x.Margin = new Thickness(0, -6, -6, 0);
                    x.Visibility = Visibility.Hidden;
                    x.Click += (s, e) => RemoveWallpaper(file);
                    grid.Children.Add(x);
                    grid.MouseEnter += (s, e) => x.Visibility = Visibility.Visible;
                    grid.MouseLeave += (s, e) => x.Visibility = Visibility.Hidden;
                    var menu = new ContextMenu();
                    var del = new MenuItem { Header = "Eliminar fondo" };
                    del.Click += (s, e) => RemoveWallpaper(file);
                    menu.Items.Add(del);
                    grid.ContextMenu = menu;
                    walls.Children.Add(grid);
                }
                else walls.Children.Add(tile);
            }
            var add = new Button { Width = 38, Height = 38, Margin = new Thickness(0, 0, 8, 8), Cursor = Cursors.Hand };
            var at = new ControlTemplate(typeof(Button));
            var ab = new FrameworkElementFactory(typeof(Grid));
            var rect = new FrameworkElementFactory(typeof(Rectangle));
            rect.SetValue(Shape.StrokeProperty, Theme.Brush(0x000000, 90));
            rect.SetValue(Shape.StrokeThicknessProperty, 1.2);
            rect.SetValue(Shape.StrokeDashArrayProperty, new DoubleCollection { 3.3, 2.5 });
            rect.SetValue(Rectangle.RadiusXProperty, 9.0);
            rect.SetValue(Rectangle.RadiusYProperty, 9.0);
            rect.SetValue(Shape.FillProperty, Brushes.Transparent);
            ab.AppendChild(rect);
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            ab.AppendChild(cp);
            at.VisualTree = ab;
            add.Template = at;
            add.Content = Icons.Make("plus", 13, Theme.TextSoft, 2.2);
            add.Click += (s, e) =>
            {
                var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.heic", Multiselect = true };
                if (dlg.ShowDialog(this) == true)
                {
                    foreach (var f in dlg.FileNames) if (!Settings.Current.UserWallpapers.Contains(f)) Settings.Current.UserWallpapers.Add(f);
                    Settings.Save();
                    Pick(() => { M.BgKind = BGKind.Wallpaper; M.BgWallpaper = dlg.FileNames.Last(); });
                }
            };
            QuickPalette.Soft(add);
            walls.Children.Add(add);
            side.Children.Add(walls);

            if (M.BgKind == BGKind.Wallpaper)
            {
                // Ajustes del fondo de pantalla: desenfoque al estilo de Apple, tamaño y posición.
                var box = new StackPanel();
                box.Children.Add(WallSlider("Desenfoque", "blurSmooth", 0, 1, M.WallpaperBlur, v => { M.WallpaperBlur = v; M.NotifyOptions(); }, v => $"{Math.Round(v * 100)} %"));
                box.Children.Add(WallSlider("Tamaño", "magnifier", 1, 4, M.WallpaperZoom, v => { M.WallpaperZoom = v; M.NotifyOptions(); }, v => $"{Math.Round(v * 100)} %"));
                box.Children.Add(WallSlider("Horizontal", "flipH", -1, 1, M.WallpaperOffsetX, v => { M.WallpaperOffsetX = v; M.NotifyOptions(); }, v => Position(v, "Izq.", "Der.")));
                box.Children.Add(WallSlider("Vertical", "flipV", -1, 1, M.WallpaperOffsetY, v => { M.WallpaperOffsetY = v; M.NotifyOptions(); }, v => Position(v, "Arriba", "Abajo")));
                if (Math.Abs(M.WallpaperZoom - 1) > 0.001 || Math.Abs(M.WallpaperOffsetX) > 0.001 || Math.Abs(M.WallpaperOffsetY) > 0.001)
                {
                    var rs = new StackPanel { Orientation = Orientation.Horizontal };
                    rs.Children.Add(Icons.Make("undo", 12, Theme.Accent));
                    var rt = UI.Text("Tamaño normal y centrado", 11, FontWeights.Medium, Theme.Accent); rt.Margin = new Thickness(6, 0, 0, 0);
                    rs.Children.Add(rt);
                    var reset = Flat(rs, double.NaN, 24, null);
                    reset.HorizontalAlignment = HorizontalAlignment.Left;
                    reset.Click += (s, e) => { M.ResetWallpaperFrame(); RefreshSidebar(); };
                    box.Children.Add(reset);
                }
                side.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = Theme.Brush(0x000000, 10), Padding = new Thickness(10), Margin = new Thickness(0, 6, 0, 0), Child = box });
            }

            side.Children.Add(SideTitle("Desenfocado"));
            var blurs = new WrapPanel();
            var blurred = M.BlurredImage;
            for (int v = 0; v < 3; v++)
            {
                int k = v;
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    Backgrounds.DrawAspectFill(dc, blurred, new Rect(0, 0, 76, 76));
                    if (v == 1) dc.DrawRectangle(Theme.Brush(0xFFFFFF, 90), null, new Rect(0, 0, 76, 76));
                    if (v == 2) dc.DrawRectangle(Theme.Brush(0x000000, 102), null, new Rect(0, 0, 76, 76));
                }
                blurs.Children.Add(Tile(new ImageBrush(Imaging.Render(dv, 76, 76)), M.BgKind == BGKind.Blurred && M.BgBlur == v, () => Pick(() => { M.BgKind = BGKind.Blurred; M.BgBlur = k; })));
            }
            side.Children.Add(blurs);

            side.Children.Add(SideTitle("Color liso"));
            var cols = new WrapPanel();
            foreach (var h in PlainColors)
            {
                var c = Theme.Hex(h);
                bool sel = M.BgKind == BGKind.Color && M.BgColor == c;
                var g = new Grid { Width = 20, Height = 20, Margin = new Thickness(0, 0, 7, 8), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                g.Children.Add(new Ellipse { Fill = new SolidColorBrush(c), Stroke = Theme.Brush(0x000000, 38), StrokeThickness = 1 });
                if (sel) g.Children.Add(new Ellipse { Margin = new Thickness(-3), Stroke = Theme.Accent, StrokeThickness = 2.5 });
                g.MouseLeftButtonUp += (s, e) => Pick(() => { M.BgKind = BGKind.Color; M.BgColor = c; });
                QuickPalette.Soft(g, 1.14, 0.88);
                cols.Children.Add(g);
            }
            side.Children.Add(cols);
            var other = UI.Btn("Otro color", () =>
            {
                var dlg = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(M.BgColor.R, M.BgColor.G, M.BgColor.B) };
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) Pick(() => { M.BgKind = BGKind.Color; M.BgColor = Color.FromRgb(dlg.Color.R, dlg.Color.G, dlg.Color.B); });
            });
            other.HorizontalAlignment = HorizontalAlignment.Left;
            side.Children.Add(other);

            side.Children.Add(new Border { Height = 1, Background = Theme.Line, Margin = new Thickness(0, 14, 0, 10) });
            side.Children.Add(SideSlider("Margen", 0, 200, M.Padding, v => { M.Padding = Math.Round(v); M.NotifyOptions(); }));
            side.Children.Add(SideSlider("Interior", 0, 80, M.Inset, v => { M.Inset = Math.Round(v); M.NotifyOptions(); }));
            var bal = new CheckBox { Content = "Equilibrar color del interior", IsChecked = M.AutoBalance, FontSize = 12, Margin = new Thickness(0, 4, 0, 4) };
            bal.Checked += (s, e) => { M.AutoBalance = true; M.NotifyOptions(); };
            bal.Unchecked += (s, e) => { M.AutoBalance = false; M.NotifyOptions(); };
            side.Children.Add(bal);
            side.Children.Add(SideSlider("Sombra", 0, 1, M.Shadow, v => { M.Shadow = v; M.NotifyOptions(); }));
            side.Children.Add(SideSlider("Esquinas", 0, 40, M.Corners, v => { M.Corners = Math.Round(v); M.NotifyOptions(); }));

            var bottom = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            var alignBox = new StackPanel();
            alignBox.Children.Add(UI.Text("Alineación", 12, FontWeights.Medium, Theme.TextSoft));
            var align = new UniformGrid { Rows = 3, Columns = 3, Width = 62, Height = 62, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) };
            for (int i = 0; i < 9; i++)
            {
                int k = i;
                var cell = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(4), Background = M.Alignment == i ? Theme.Accent : Theme.Brush(0x000000, 26), Cursor = Cursors.Hand };
                cell.MouseLeftButtonUp += (s, e) => Pick(() => M.Alignment = k);
                QuickPalette.Soft(cell);
                align.Children.Add(cell);
            }
            alignBox.Children.Add(align);
            bottom.Children.Add(alignBox);
            var ratioBox = new StackPanel { Margin = new Thickness(16, 0, 0, 0) };
            ratioBox.Children.Add(UI.Text("Proporción", 12, FontWeights.Medium, Theme.TextSoft));
            var ratio = UI.Dropdown(Enum.GetValues(typeof(BGRatio)).Cast<BGRatio>().Select(r => (ToolInfo.Title(r), r)).ToList(), M.BgRatio, v => { M.BgRatio = v; M.NotifyOptions(); }, 100);
            ratio.Margin = new Thickness(0, 6, 0, 0);
            ratioBox.Children.Add(ratio);
            bottom.Children.Add(ratioBox);
            side.Children.Add(bottom);
        }

        void RemoveWallpaper(string file)
        {
            Backgrounds.RemoveWallpaper(file);
            if (M.BgKind == BGKind.Wallpaper && M.BgWallpaper == file) { M.BgKind = BGKind.Gradient; M.NotifyOptions(); }
            RefreshSidebar();
        }

        static string Position(double v, string neg, string pos) => Math.Abs(v) < 0.005 ? "Centro" : $"{(v < 0 ? neg : pos)} {Math.Round(Math.Abs(v) * 100)} %";

        static FrameworkElement WallSlider(string title, string icon, double min, double max, double value, Action<double> set, Func<double, string> text)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            var head = new DockPanel();
            var val = UI.Text(text(value), 11, FontWeights.Medium, Theme.TextSoft);
            DockPanel.SetDock(val, Dock.Right);
            head.Children.Add(val);
            var ic = Icons.Make(icon, 12, Theme.TextSoft); ic.Margin = new Thickness(0, 0, 6, 0);
            head.Children.Add(ic);
            head.Children.Add(UI.Text(title, 12));
            sp.Children.Add(head);
            var s = UI.Slider(min, max, value, v => { set(v); val.Text = text(v); }, 190);
            s.Margin = new Thickness(0, 4, 0, 0);
            sp.Children.Add(s);
            return sp;
        }

        static TextBlock SideTitle(string t) { var x = UI.Text(t, 12, FontWeights.SemiBold, Theme.TextSoft); x.Margin = new Thickness(0, 16, 0, 8); return x; }

        static FrameworkElement Tile(Brush fill, bool selected, Action click)
        {
            var b = new Border
            {
                Width = 38, Height = 38, Margin = new Thickness(0, 0, 8, 8), CornerRadius = new CornerRadius(9), Background = fill, Cursor = Cursors.Hand,
                BorderBrush = selected ? Theme.Accent : Theme.Brush(0x000000, 30), BorderThickness = new Thickness(selected ? 2.5 : 1),
            };
            b.MouseLeftButtonUp += (s, e) => click();
            QuickPalette.Soft(b);
            return b;
        }

        static FrameworkElement SideSlider(string title, double min, double max, double value, Action<double> set)
        {
            var g = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var t = UI.Text(title, 12);
            t.Width = 64;
            g.Children.Add(t);
            g.Children.Add(UI.Slider(min, max, value, set, 140));
            return g;
        }

        // ---------- Teclado ----------

        void OnKey(object sender, KeyEventArgs e)
        {
            if (canvas.IsEditingText) return;
            if (Keyboard.FocusedElement is TextBox) return;
            var mods = Keyboard.Modifiers;
            bool ctrl = (mods & ModifierKeys.Control) != 0, shift = (mods & ModifierKeys.Shift) != 0, alt = (mods & ModifierKeys.Alt) != 0;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            // Espacio mientras se dibuja: mueve lo que se está dibujando (nada más).
            if (key == Key.Space && canvas.IsDrawing) { e.Handled = true; return; }

            var pin = Settings.Current.LocalPin;
            if (pin != null && pin.Vk == (uint)KeyInterop.VirtualKeyFromKey(key) && pin.Mods == ModsOf(mods)) { Pin(); e.Handled = true; return; }

            if (ctrl)
            {
                if (alt && key == Key.C) { M.CopyStyle(); e.Handled = true; return; }
                if (alt && key == Key.V) { M.PasteStyle(); e.Handled = true; return; }
                switch (key)
                {
                    // Ctrl+W: cierra la ventana de anotaciones sin preguntar y la deja en la tarjeta (lo que antes hacía Esc).
                    case Key.W: QuickPalette.CloseCurrent(); if (M.CropMode) M.CancelCrop(); Park(true); e.Handled = true; return;
                    case Key.Z: if (shift) M.Redo(); else M.Undo(); e.Handled = true; return;
                    case Key.Y: M.Redo(); e.Handled = true; return;
                    case Key.C: CopyAndPark(); e.Handled = true; return;
                    case Key.S: if (shift) Save(true); else SaveAndClose(); e.Handled = true; return;
                    case Key.D: M.Duplicate(); canvas.RaiseSelectionChanged(); e.Handled = true; return;
                    case Key.A: if (!M.CropMode) { M.SelectAll(); canvas.RaiseSelectionChanged(); } e.Handled = true; return;
                    case Key.G: if (shift) M.UngroupSelection(); else M.GroupSelection(); e.Handled = true; return;
                    case Key.L: if (M.SelectedId.HasValue) M.ToggleLock(M.SelectedId.Value); e.Handled = true; return;
                    case Key.V: var img = Imaging.ImageFromClipboard(); if (img != null) M.InsertImage(img); e.Handled = true; return;
                    case Key.D0: case Key.NumPad0: canvas.FitToWindow(); RebuildBottom(); e.Handled = true; return;
                    case Key.D1: case Key.NumPad1: canvas.SetRealZoom(1); RebuildBottom(); e.Handled = true; return;
                    case Key.OemPlus: case Key.Add: canvas.SetRealZoom(canvas.RealZoom * 1.25); RebuildBottom(); e.Handled = true; return;
                    case Key.OemMinus: case Key.Subtract: canvas.SetRealZoom(canvas.RealZoom / 1.25); RebuildBottom(); e.Handled = true; return;
                }
                return;
            }
            switch (key)
            {
                case Key.Escape:
                    // Esc nunca cierra la ventana: primero cierra la paleta (la herramienta sigue activa);
                    // luego deja la herramienta y pasa a Seleccionar (V).
                    if (QuickPalette.Current != null) { QuickPalette.CloseCurrent(); }
                    else if (M.Eyedropping) { M.Eyedropping = false; canvas.Cursor = Cursors.Arrow; }
                    else if (M.ImageCropId != null) { M.ImageCropId = null; M.Notify(); RebuildTop(); }
                    else if (M.CropMode) { M.CancelCrop(); canvas.FitToWindow(); }
                    else if (M.Tool != Tool.Select) { SelectTool(Tool.Select); }
                    else if (M.SelectedId != null) { M.SetSelection(null, new HashSet<Guid>()); M.Notify(); RebuildTop(); RebuildLayers(); }
                    e.Handled = true; return;
                case Key.Enter:
                    if (M.ImageCropId != null) { M.ImageCropId = null; M.Notify(); RebuildTop(); e.Handled = true; }
                    else if (M.CropMode) { M.ApplyCrop(); canvas.FitToWindow(); e.Handled = true; }
                    else if (M.Selected?.Tool == Tool.Text) { canvas.BeginTextEdit(M.Selected, false); e.Handled = true; }
                    return;
                case Key.Delete:
                case Key.Back:
                    if (M.SelectedId.HasValue) { M.DeleteSelected(); canvas.RaiseSelectionChanged(); e.Handled = true; }
                    return;
                case Key.Left: canvas.Nudge(shift ? -10 : -1, 0); e.Handled = true; return;
                case Key.Right: canvas.Nudge(shift ? 10 : 1, 0); e.Handled = true; return;
                case Key.Up: canvas.Nudge(0, shift ? -10 : -1); e.Handled = true; return;
                case Key.Down: canvas.Nudge(0, shift ? 10 : 1); e.Handled = true; return;
            }
            var act = EditorKeys.ActionFor(key, mods);
            if (act == null) return;
            e.Handled = true;
            switch (act.Value)
            {
                case EditorKeyAction.IncreaseSize: M.BumpSize(1); break;
                case EditorKeyAction.DecreaseSize: M.BumpSize(-1); break;
                case EditorKeyAction.Background: ToggleSidebar(); break;
                case EditorKeyAction.Favorites: ToggleFavorites(); break;
                case EditorKeyAction.Crop: ToggleCrop(); break;
                case EditorKeyAction.Eyedropper: SelectTool(Tool.Eyedropper); break;
                default:
                    var t = EditorKeys.ToolOf(act.Value);
                    if (t.HasValue) SelectTool(t.Value);
                    break;
            }
        }

        static uint ModsOf(ModifierKeys m)
        {
            uint r = 0;
            if ((m & ModifierKeys.Control) != 0) r |= Native.MOD_CONTROL;
            if ((m & ModifierKeys.Alt) != 0) r |= Native.MOD_ALT;
            if ((m & ModifierKeys.Shift) != 0) r |= Native.MOD_SHIFT;
            if ((m & ModifierKeys.Windows) != 0) r |= Native.MOD_WIN;
            return r;
        }

        // ---------- Acciones ----------

        public BitmapSource ExportImage()
        {
            canvas.CommitText();
            QuickPalette.CloseCurrent();
            if (M.CropMode) M.ApplyCrop();
            return M.Export();
        }

        void CopyAndPark()
        {
            var img = ExportImage();
            if (Imaging.CopyToClipboard(img)) HUD.Toast("Copiado al portapapeles", "copy");
            Park(true);
        }

        /// <summary>Ctrl+S: guarda y cierra el editor por completo, sin tarjeta de acceso rápido.</summary>
        void SaveAndClose()
        {
            if (OverlayMode) { Done(); return; }
            if (!Save(false)) return;
            var c = QuickAccess.Shared.Cards.FirstOrDefault(x => x.Editor == this);
            if (c != null) { c.Editor = null; c.CloseCard(); }
            Discard();
        }

        bool Save(bool ask)
        {
            var img = ExportImage();
            try
            {
                string p;
                if (ask) p = CaptureController.SaveAs(img, this);
                else if (saveTarget != null && Directory.Exists(System.IO.Path.GetDirectoryName(saveTarget))) { Imaging.Save(img, saveTarget); p = saveTarget; }
                else p = CaptureController.SaveToFolder(img);
                if (p == null) return false;
                saveTarget = p;
                ProjectStore.Save(M, p);                 // se puede volver a abrir con sus anotaciones editables
                History.Shared.AddImage(img);
                HUD.Toast("Guardado", "save", System.IO.Path.GetFileName(p));
                return true;
            }
            catch (Exception ex) { HUD.Toast("No se pudo guardar", "close", ex.Message); return false; }
        }

        void Pin()
        {
            var img = ExportImage();
            Park(false);
            PinWindow.Show(img, M.Scale, this, null);
        }

        void DragOut()
        {
            try
            {
                var img = ExportImage();
                string path = Imaging.TempPng(img);
                var data = new DataObject();
                data.SetFileDropList(new StringCollection { path });
                data.SetImage(img);
                DragDrop.DoDragDrop(this, data, DragDropEffects.Copy);
            }
            catch { }
        }

        /// <summary>Compartir con las apps de Windows (correo, Teams, WhatsApp, etc.).</summary>
        void Share()
        {
            try
            {
                var img = ExportImage();
                string path = Imaging.TempPng(img);
                if (!ShareUI.Show(this, path, "Captura de L")) { Imaging.CopyToClipboard(img, path); HUD.Toast("Copiado para compartir", "copy"); }
            }
            catch { }
        }

        /// <summary>Listo: guarda en tu carpeta y cierra.</summary>
        void Done()
        {
            if (overlayDone != null)
            {
                // Anotando sobre un video: lo dibujado vuelve al editor de video.
                canvas.CommitText();
                var f = overlayDone;
                overlayDone = null;
                overlayFinished = true;
                f(M);
                Discard();
                return;
            }
            if (OverlayMode) return;
            if (!Save(false)) return;
            Park(true);
        }

        /// <summary>Esconde el editor sin perder lo editado. Con card: deja su tarjeta de acceso rápido.</summary>
        public void Park(bool card)
        {
            // Anotando sobre un video no hay tarjetas: se cierra (sin poner nada en el video).
            if (OverlayMode) { Discard(); return; }
            canvas.CommitText();
            QuickPalette.CloseCurrent();
            var img = M.Export();
            IsParked = true;
            Hide();
            if (card && cardOnClose) QuickAccess.Shared.Replace(this, img, M.Scale);
            else if (card) { Discard(); }
        }

        public void Reopen()
        {
            IsParked = false;
            var c = QuickAccess.Shared.Cards.FirstOrDefault(x => x.Editor == this);
            if (c != null) { c.Editor = null; c.CloseCard(); }
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            canvas.Focus();
        }

        public void Discard()
        {
            reallyClose = true;
            Close();
        }

        void OnClosing(object sender, CancelEventArgs e)
        {
            QuickPalette.CloseCurrent();
            if (reallyClose) return;
            // La X deja la tarjeta (si está activada) para no perder lo editado.
            if (cardOnClose)
            {
                e.Cancel = true;
                Park(true);
            }
        }
    }
}
