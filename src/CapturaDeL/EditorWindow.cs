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
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace CapturaDeL
{
    /// <summary>Ventana de anotaciones.</summary>
    public class EditorWindow : Window
    {
        public static readonly List<EditorWindow> Open_ = new List<EditorWindow>();

        public readonly EditorModel M;
        readonly EditorCanvas canvas;
        readonly bool cardOnClose;
        public bool IsParked { get; private set; }
        bool reallyClose;
        string saveTarget;

        readonly Dictionary<Tool, ToggleButton> toolButtons = new Dictionary<Tool, ToggleButton>();
        ToggleButton cropBtn, bgBtn, layersBtn;
        readonly StackPanel options = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        readonly Border sidebar = new Border { Width = 286, Background = Brushes.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(1, 0, 0, 0) };
        readonly Border layersPanel = new Border { Width = 230, Background = Brushes.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 1, 0) };
        readonly StackPanel layersList = new StackPanel();
        TextBlock zoomLabel;
        Button undoBtn, redoBtn;

        public static EditorWindow Open(BitmapSource img, double scale, bool cardOnClose)
        {
            var w = new EditorWindow(img, scale, cardOnClose);
            Open_.Add(w);
            w.Closed += (s, e) => Open_.Remove(w);
            w.Show();
            w.Activate();
            return w;
        }

        EditorWindow(BitmapSource img, double scale, bool cardOnClose)
        {
            this.cardOnClose = cardOnClose;
            M = new EditorModel(img, scale);
            Title = "Anotar — Captura de L";
            Icon = AppInfo.IconImage;
            Background = Brushes.White;
            FontFamily = Theme.Font;
            Topmost = Settings.Current.EditorOnTop;
            UseLayoutRounding = true;

            var mon = ScreenCapture.CursorMonitor();
            double sw = mon.WorkArea.Width / mon.Scale, sh = mon.WorkArea.Height / mon.Scale;
            double iw = img.PixelWidth / Math.Max(1, mon.Scale), ih = img.PixelHeight / Math.Max(1, mon.Scale);
            Width = Math.Min(sw * 0.9, Math.Max(940, iw + (Settings.Current.EditorSidebar ? 340 : 80)));
            Height = Math.Min(sh * 0.9, Math.Max(600, ih + 190));
            MinWidth = 760; MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            canvas = new EditorCanvas(M);
            canvas.ViewChanged += UpdateBottom;
            canvas.SelectionChanged += () => { RebuildOptions(); RebuildLayers(); };
            M.OptionsChanged += () => { SyncTools(); RebuildOptions(); };
            M.Changed += () => { UpdateBottom(); RebuildLayersLater(); };

            var root = new DockPanel();
            var top = BuildToolbar();
            DockPanel.SetDock(top, Dock.Top);
            root.Children.Add(top);
            var opts = new Border { Height = 46, Background = Brushes.White, BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 0, 1), Child = new ScrollViewer { Content = options, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(12, 0, 12, 0) } };
            DockPanel.SetDock(opts, Dock.Top);
            root.Children.Add(opts);
            var bottom = BuildBottom();
            DockPanel.SetDock(bottom, Dock.Bottom);
            root.Children.Add(bottom);
            BuildLayersPanel();
            DockPanel.SetDock(layersPanel, Dock.Left);
            root.Children.Add(layersPanel);
            BuildSidebar();
            DockPanel.SetDock(sidebar, Dock.Right);
            root.Children.Add(sidebar);
            root.Children.Add(new Border { Background = Theme.Brush(0xF2F2F5), Child = canvas });
            Content = root;

            sidebar.Visibility = (Settings.Current.RememberBackgroundTool ? Settings.Current.EditorSidebar : false) ? Visibility.Visible : Visibility.Collapsed;
            layersPanel.Visibility = Settings.Current.EditorLayers ? Visibility.Visible : Visibility.Collapsed;
            bgBtn.IsChecked = sidebar.Visibility == Visibility.Visible;
            layersBtn.IsChecked = layersPanel.Visibility == Visibility.Visible;

            PreviewKeyDown += OnKey;
            Closing += OnClosing;
            SyncTools();
            RebuildOptions();
            RebuildLayers();
            UpdateBottom();
            Loaded += (s, e) => canvas.Focus();
        }

        // ---------- Barra de herramientas ----------

        FrameworkElement BuildToolbar()
        {
            var bar = new Grid { Height = 52, Background = Brushes.White };
            var left = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
            layersBtn = ToolToggle("layers", "Capas", () => ToggleLayers());
            left.Children.Add(layersBtn);
            bar.Children.Add(left);

            var center = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            foreach (var t in ToolInfo.Toolbar)
            {
                var tt = t;
                var b = ToolToggle(ToolInfo.Icon(t), EditorKeys.Tip(ToolInfo.Title(t), EditorKeys.ForTool(t)), () => { canvas.CommitText(); if (M.CropMode) M.CancelCrop(); M.Tool = tt; });
                toolButtons[t] = b;
                center.Children.Add(b);
            }
            center.Children.Add(new Border { Width = 1, Height = 22, Background = Theme.Line, Margin = new Thickness(8, 0, 8, 0) });
            cropBtn = ToolToggle("crop", EditorKeys.Tip("Recortar y redimensionar", EditorKeyAction.Crop), () => ToggleCrop());
            center.Children.Add(cropBtn);
            bar.Children.Add(center);

            var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            bgBtn = ToolToggle("background", EditorKeys.Tip("Fondo", EditorKeyAction.Background), () => ToggleSidebar());
            right.Children.Add(bgBtn);
            bar.Children.Add(right);
            return new Border { Child = bar, BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 0, 1) };
        }

        ToggleButton ToolToggle(string icon, string tip, Action click)
        {
            var b = new ToggleButton { Style = Theme.Style("ToolBtn"), Content = Icons.Make(icon, 18), Margin = new Thickness(1, 0, 1, 0) };
            UI.Tip(b, tip);
            b.Click += (s, e) => click();
            return b;
        }

        void SyncTools()
        {
            foreach (var kv in toolButtons) kv.Value.IsChecked = !M.CropMode && kv.Key == M.Tool;
            if (cropBtn != null) cropBtn.IsChecked = M.CropMode;
        }

        void ToggleCrop()
        {
            canvas.CommitText();
            if (M.CropMode) M.ApplyCrop(); else M.EnterCrop();
            SyncTools();
            RebuildOptions();
        }

        void ToggleSidebar()
        {
            bool show = sidebar.Visibility != Visibility.Visible;
            sidebar.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            bgBtn.IsChecked = show;
            Settings.Current.EditorSidebar = show;
            Settings.Save();
            if (show && !M.HasBackground) { M.BgKind = BGKind.Gradient; M.NotifyOptions(); RefreshSidebar(); }
        }

        void ToggleLayers()
        {
            bool show = layersPanel.Visibility != Visibility.Visible;
            layersPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            layersBtn.IsChecked = show;
            Settings.Current.EditorLayers = show;
            Settings.Save();
            RebuildLayers();
        }

        // ---------- Opciones de la herramienta ----------

        void RebuildOptions()
        {
            options.Children.Clear();
            if (M.CropMode) { CropOptions(); return; }
            var sel = M.Selected;
            Tool t = sel?.Tool ?? M.Tool;
            if (t == Tool.Select) { options.Children.Add(Hint("Haz clic en un objeto para cambiarlo. Supr lo elimina.")); return; }
            if (ToolInfo.UsesColor(t)) { options.Children.Add(ColorButton()); Sep(); }
            if (ToolInfo.UsesWidth(t)) { options.Children.Add(WidthPicker()); Sep(); }
            switch (t)
            {
                case Tool.Arrow:
                    foreach (ArrowStyle st in Enum.GetValues(typeof(ArrowStyle)))
                    {
                        var s2 = st;
                        options.Children.Add(OptToggle(ToolInfo.Icon(st), ToolInfo.Title(st), M.ArrowStyle == st, () => M.SetArrowStyle(s2)));
                    }
                    Sep();
                    break;
                case Tool.Text:
                    options.Children.Add(UI.Dropdown(Enum.GetValues(typeof(TextStyle)).Cast<TextStyle>().Select(s => (ToolInfo.Title(s), s)).ToList(), M.TextStyle, v => M.SetTextStyle(v), 150));
                    options.Children.Add(Space(8));
                    options.Children.Add(UI.Dropdown(EditorModel.TextSizes.Select(s => ($"{s} pt", s)).ToList(), M.FontSizePt, v => M.SetFontSize(v), 90));
                    Sep();
                    options.Children.Add(Hint("Enter para terminar · Mayús+Enter: nueva línea"));
                    break;
                case Tool.Pixelate:
                    foreach (BlurMode bm in Enum.GetValues(typeof(BlurMode)))
                    {
                        var b2 = bm;
                        options.Children.Add(OptToggle(ToolInfo.Icon(bm), ToolInfo.Title(bm), M.BlurMode == bm, () => M.SetBlurMode(b2)));
                    }
                    if (M.BlurMode != BlurMode.Blackout)
                    {
                        Sep();
                        options.Children.Add(Label("Intensidad"));
                        options.Children.Add(UI.Slider(0, 1, M.BlurIntensity, v => M.SetBlurIntensity(v), 130));
                    }
                    break;
                case Tool.Spotlight:
                    foreach (SpotShape ss in Enum.GetValues(typeof(SpotShape)))
                    {
                        var s3 = ss;
                        options.Children.Add(OptToggle(ToolInfo.Icon(ss), ToolInfo.Title(ss), M.SpotShape == ss, () => M.SetSpotShape(s3)));
                    }
                    Sep();
                    if (M.SpotShape == SpotShape.Rounded)
                    {
                        options.Children.Add(Label("Esquinas"));
                        options.Children.Add(UI.Slider(0, 80, M.SpotRadius, v => M.SetSpotRadius(Math.Round(v)), 110));
                        options.Children.Add(Space(10));
                    }
                    options.Children.Add(Label("Oscuridad"));
                    options.Children.Add(UI.Slider(0, 1, M.SpotIntensity, v => M.SetSpotIntensity(v), 110));
                    break;
                case Tool.Counter:
                    options.Children.Add(UI.Dropdown(Enum.GetValues(typeof(CounterStyle)).Cast<CounterStyle>().Select(s => (ToolInfo.Title(s), s)).ToList(), M.CounterStyle, v => M.SetCounterStyle(v), 150));
                    options.Children.Add(Space(10));
                    options.Children.Add(Label("Número inicial"));
                    options.Children.Add(NumberField(M.CounterStart, 0, 9999, v => M.SetCounterStart(v)));
                    break;
            }
            if (sel != null)
            {
                Sep();
                if (sel.CanRotate)
                {
                    options.Children.Add(Label("Giro"));
                    options.Children.Add(NumberField((int)Math.Round(sel.Rotation), -180, 180, v => { M.PushUndo(); sel.Rotation = v; M.Notify(); }, "°"));
                    options.Children.Add(Space(6));
                }
                options.Children.Add(UI.IconBtn("copy", "Duplicar (Ctrl+D)", () => M.Duplicate(), 16));
                options.Children.Add(UI.IconBtn("trash", "Eliminar (Supr)", () => M.Delete(sel.Id), 16));
            }
        }

        void CropOptions()
        {
            options.Children.Add(Label("Proporción"));
            options.Children.Add(UI.Dropdown(Enum.GetValues(typeof(CropRatio)).Cast<CropRatio>().Select(r => (ToolInfo.Title(r), r)).ToList(), M.CropRatio, v => { M.CropRatio = v; M.ApplyRatioToDraft(); }, 110));
            Sep();
            options.Children.Add(Label("Tamaño de la imagen"));
            int w0 = M.Image.PixelWidth, h0 = M.Image.PixelHeight;
            var wf = new TextBox { Style = Theme.Style("Field"), Width = 70, Text = w0.ToString() };
            var hf = new TextBox { Style = Theme.Style("Field"), Width = 70, Text = h0.ToString() };
            bool syncing = false;
            wf.TextChanged += (s, e) => { if (syncing) return; if (int.TryParse(wf.Text, out int w) && w > 0) { syncing = true; hf.Text = Math.Max(1, (int)Math.Round(w * (double)h0 / w0)).ToString(); syncing = false; } };
            hf.TextChanged += (s, e) => { if (syncing) return; if (int.TryParse(hf.Text, out int h) && h > 0) { syncing = true; wf.Text = Math.Max(1, (int)Math.Round(h * (double)w0 / h0)).ToString(); syncing = false; } };
            options.Children.Add(wf);
            options.Children.Add(Label(" × "));
            options.Children.Add(hf);
            options.Children.Add(Space(6));
            options.Children.Add(UI.Btn("Cambiar tamaño", () =>
            {
                if (int.TryParse(wf.Text, out int w) && int.TryParse(hf.Text, out int h) && w > 1 && h > 1 && w <= 20000 && h <= 20000) { M.ResizeImage(w, h); RebuildOptions(); }
            }));
            Sep();
            options.Children.Add(UI.Btn("Cancelar", () => { M.CancelCrop(); SyncTools(); }));
            options.Children.Add(Space(6));
            options.Children.Add(UI.Btn("Recortar (Enter)", () => { M.ApplyCrop(); SyncTools(); }, "Primary"));
        }

        UIElement Hint(string t) => UI.Text(t, 12.5, null, Theme.TextSoft);
        UIElement Label(string t) { var x = UI.Text(t, 12.5, null, Theme.TextSoft); x.Margin = new Thickness(0, 0, 8, 0); return x; }
        UIElement Space(double w) => new Border { Width = w };
        void Sep() => options.Children.Add(new Border { Width = 1, Height = 22, Background = Theme.Line, Margin = new Thickness(10, 0, 10, 0) });

        ToggleButton OptToggle(string icon, string tip, bool on, Action a)
        {
            var b = new ToggleButton { Style = Theme.Style("ToolBtn"), Content = Icons.Make(icon, 17), IsChecked = on, Width = 32, Height = 32 };
            UI.Tip(b, tip);
            b.Click += (s, e) => a();
            return b;
        }

        UIElement NumberField(int value, int min, int max, Action<int> set, string suffix = null)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var tb = new TextBox { Style = Theme.Style("Field"), Width = 56, Text = value.ToString(), HorizontalContentAlignment = HorizontalAlignment.Center };
            void Commit() { if (int.TryParse(tb.Text.Replace("°", ""), out int v)) { v = Math.Max(min, Math.Min(max, v)); tb.Text = v.ToString(); set(v); } else tb.Text = value.ToString(); }
            tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) { Commit(); canvas.Focus(); e.Handled = true; } };
            tb.LostKeyboardFocus += (s, e) => Commit();
            sp.Children.Add(UI.IconBtn("minus", null, () => { if (int.TryParse(tb.Text, out int v)) { v = Math.Max(min, v - 1); tb.Text = v.ToString(); set(v); } }, 14));
            sp.Children.Add(tb);
            sp.Children.Add(UI.IconBtn("plus", null, () => { if (int.TryParse(tb.Text, out int v)) { v = Math.Min(max, v + 1); tb.Text = v.ToString(); set(v); } }, 14));
            if (suffix != null) sp.Children.Add(UI.Text(suffix, 12.5, null, Theme.TextSoft));
            return sp;
        }

        UIElement WidthPicker()
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var w in EditorModel.WidthPresets)
            {
                var ww = w;
                var b = new ToggleButton { Style = Theme.Style("ToolBtn"), Width = 30, Height = 30, IsChecked = Math.Abs(M.WidthPt - w) < 0.01 };
                b.Content = new Ellipse { Width = 3 + w * 1.3, Height = 3 + w * 1.3, Fill = Theme.TextMain };
                UI.Tip(b, $"Grosor {w}");
                b.Click += (s, e) => M.SetWidth(ww);
                sp.Children.Add(b);
            }
            return sp;
        }

        FrameworkElement ColorButton()
        {
            var b = new Button { Style = Theme.Style("IconBtn"), Width = 36 };
            var sw = new Ellipse { Width = 20, Height = 20, Fill = new SolidColorBrush(M.Color), Stroke = Theme.Brush(0x000000, 50), StrokeThickness = 1 };
            b.Content = sw;
            UI.Tip(b, "Color" + (Settings.Current.ShowColorNames ? $": {Theme.ColorName(M.Color)}" : ""));
            var pop = new Popup { PlacementTarget = b, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true };
            b.Click += (s, e) => { pop.Child = Palette(c => { pop.IsOpen = false; M.SetColor(c); }); pop.IsOpen = true; };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(b);
            if (Settings.Current.ShowColorNames) { var n = UI.Text(Theme.ColorName(M.Color), 12.5, null, Theme.TextSoft); n.Margin = new Thickness(4, 0, 0, 0); sp.Children.Add(n); }
            return sp;
        }

        FrameworkElement Palette(Action<Color> pick)
        {
            var wrap = new WrapPanel { Width = 6 * 34 };
            void Add(Color c, string tip)
            {
                var d = new Button { Style = Theme.Style("IconBtn"), Width = 34, Height = 34 };
                d.Content = new Ellipse { Width = 22, Height = 22, Fill = new SolidColorBrush(c), Stroke = Theme.Brush(0x000000, 40), StrokeThickness = 1 };
                UI.Tip(d, tip);
                d.Click += (s, e) => pick(c);
                wrap.Children.Add(d);
            }
            foreach (var h in Theme.Palette) Add(Theme.Hex(h), Theme.ColorName(Theme.Hex(h)));
            var sp = new StackPanel();
            sp.Children.Add(wrap);
            if (Settings.Current.ShowColorNames)
            {
                var names = new WrapPanel { Width = 6 * 34, Margin = new Thickness(0, 6, 0, 0) };
                foreach (var (n, h) in Theme.NamedColors)
                {
                    var c = Theme.Hex(h);
                    var nb = new Button { Style = Theme.Style("Pill"), Padding = new Thickness(6, 3, 6, 3), Margin = new Thickness(2), FontSize = 11.5, Content = n };
                    nb.Click += (s, e) => pick(c);
                    names.Children.Add(nb);
                }
                sp.Children.Add(names);
            }
            if (Settings.Current.CustomColors.Count > 0)
            {
                var custom = new WrapPanel { Width = 6 * 34, Margin = new Thickness(0, 6, 0, 0) };
                foreach (var hex in Settings.Current.CustomColors.Take(12))
                {
                    var c = Theme.FromHexString(hex);
                    var d = new Button { Style = Theme.Style("IconBtn"), Width = 34, Height = 34 };
                    d.Content = new Ellipse { Width = 22, Height = 22, Fill = new SolidColorBrush(c), Stroke = Theme.Brush(0x000000, 40), StrokeThickness = 1 };
                    d.Click += (s, e) => pick(c);
                    custom.Children.Add(d);
                }
                sp.Children.Add(custom);
            }
            var more = UI.Btn("Otro color…", () =>
            {
                var dlg = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(M.Color.R, M.Color.G, M.Color.B) };
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    var c = Color.FromRgb(dlg.Color.R, dlg.Color.G, dlg.Color.B);
                    var hex = Theme.ToHex(c);
                    Settings.Current.CustomColors.Remove(hex);
                    Settings.Current.CustomColors.Insert(0, hex);
                    Settings.Save();
                    pick(c);
                }
            });
            more.Margin = new Thickness(0, 8, 0, 0);
            sp.Children.Add(more);
            return new Border { Background = Brushes.White, CornerRadius = new CornerRadius(10), Padding = new Thickness(8), Margin = new Thickness(8), BorderBrush = Theme.Line, BorderThickness = new Thickness(1), Effect = UI.Shadow(14, 0.2, 3), Child = sp };
        }

        // ---------- Barra inferior ----------

        FrameworkElement BuildBottom()
        {
            var g = new Grid { Height = 54, Background = Brushes.White };
            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(10, 0, 0, 0) };
            left.Children.Add(UI.IconBtn("minus", "Alejar (Ctrl+−)", () => canvas.SetRealZoom(canvas.RealZoom / 1.25), 15));
            zoomLabel = UI.Text("100 %", 12.5, null, Theme.TextSoft);
            zoomLabel.Width = 48; zoomLabel.TextAlignment = TextAlignment.Center;
            left.Children.Add(zoomLabel);
            left.Children.Add(UI.IconBtn("plus", "Acercar (Ctrl++)", () => canvas.SetRealZoom(canvas.RealZoom * 1.25), 15));
            left.Children.Add(UI.IconBtn("fit", "Ajustar a la ventana (Ctrl+0)", () => canvas.FitToWindow(), 15));
            left.Children.Add(new Border { Width = 1, Height = 22, Background = Theme.Line, Margin = new Thickness(8, 0, 8, 0) });
            left.Children.Add(UI.IconBtn("rotateLeft", "Girar a la izquierda", () => M.Orient("left"), 17));
            left.Children.Add(UI.IconBtn("rotateRight", "Girar a la derecha", () => M.Orient("right"), 17));
            left.Children.Add(UI.IconBtn("flipH", "Voltear horizontal", () => M.Orient("flipH"), 17));
            left.Children.Add(UI.IconBtn("flipV", "Voltear vertical", () => M.Orient("flipV"), 17));
            g.Children.Add(left);

            var center = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            undoBtn = UI.IconBtn("undo", "Deshacer (Ctrl+Z)", () => { canvas.CommitText(); M.Undo(); }, 18);
            redoBtn = UI.IconBtn("redo", "Rehacer (Ctrl+Y)", () => M.Redo(), 18);
            center.Children.Add(undoBtn);
            center.Children.Add(redoBtn);
            g.Children.Add(center);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 12, 0) };
            var drag = new Button { Style = Theme.Style("IconBtn"), Content = Icons.Make("drag", 18), Cursor = Cursors.SizeAll };
            UI.Tip(drag, "Arrastra la imagen a otra app");
            drag.PreviewMouseLeftButtonDown += (s, e) => { e.Handled = true; DragOut(); };
            right.Children.Add(drag);
            right.Children.Add(UI.IconBtn("pin", LocalPinTip(), Pin, 18));
            var copy = UI.Btn("Copiar", CopyAndPark, "Pill", "copy");
            copy.Margin = new Thickness(6, 0, 0, 0);
            UI.Tip(copy, "Copiar y cerrar (Ctrl+C)");
            right.Children.Add(copy);
            var save = UI.Btn("Guardar", () => Save(false), "Pill", "save");
            save.Margin = new Thickness(6, 0, 0, 0);
            UI.Tip(save, "Guardar (Ctrl+S) · Clic derecho: Guardar como…");
            save.MouseRightButtonUp += (s, e) => Save(true);
            right.Children.Add(save);
            var done = UI.Btn("Listo", Done, "Primary");
            done.Margin = new Thickness(6, 0, 0, 0);
            done.MinWidth = 72;
            right.Children.Add(done);
            g.Children.Add(right);
            return new Border { Child = g, BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 1, 0, 0) };
        }

        static string LocalPinTip()
        {
            var p = Settings.Current.LocalPin;
            return p == null ? "Fijar en la pantalla" : $"Fijar en la pantalla ({p.Display})";
        }

        void UpdateBottom()
        {
            if (zoomLabel != null) zoomLabel.Text = $"{Math.Round(canvas.RealZoom * 100)} %";
            if (undoBtn != null) undoBtn.IsEnabled = M.CanUndo;
            if (redoBtn != null) redoBtn.IsEnabled = M.CanRedo;
        }

        // ---------- Capas ----------

        void BuildLayersPanel()
        {
            var dp = new DockPanel();
            var title = UI.Text("Capas", 14, FontWeights.SemiBold);
            title.Margin = new Thickness(14, 12, 0, 8);
            DockPanel.SetDock(title, Dock.Top);
            dp.Children.Add(title);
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

        Guid? dragLayer;

        void RebuildLayers()
        {
            if (layersPanel.Visibility != Visibility.Visible) return;
            layersList.Children.Clear();
            if (M.Annotations.Count == 0)
            {
                var t = UI.Text("Sin objetos todavía.", 12.5, null, Theme.TextSoft);
                t.Margin = new Thickness(14, 4, 0, 0);
                layersList.Children.Add(t);
                return;
            }
            for (int i = M.Annotations.Count - 1; i >= 0; i--)
            {
                var a = M.Annotations[i];
                int index = i;
                var row = new Grid { Height = 36, Background = Brushes.Transparent };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var handle = new Border { Background = Brushes.Transparent, Cursor = Cursors.SizeNS, Child = Icons.Make("drag", 14, Theme.TextSoft) };
                handle.MouseLeftButtonDown += (s, e) =>
                {
                    dragLayer = a.Id;
                    DragDrop.DoDragDrop(handle, a.Id.ToString(), DragDropEffects.Move);
                    dragLayer = null;
                    e.Handled = true;
                };
                row.Children.Add(handle);
                var icon = Icons.Make(ToolInfo.Icon(a.Tool), 15, new SolidColorBrush(ToolInfo.UsesColor(a.Tool) ? a.Color : Theme.Hex(0x6E6E73)));
                Grid.SetColumn(icon, 1);
                row.Children.Add(icon);
                var name = UI.Text(M.LayerName(a), 12.5, null, a.Hidden ? Theme.TextSoft : Theme.TextMain);
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                name.Margin = new Thickness(4, 0, 4, 0);
                Grid.SetColumn(name, 2);
                row.Children.Add(name);
                var eye = UI.IconBtn(a.Hidden ? "eyeSlash" : "eye", a.Hidden ? "Mostrar" : "Ocultar", () => { M.ToggleHidden(a.Id); RebuildOptions(); RebuildLayers(); }, 15);
                eye.Width = 28; eye.Height = 28;
                Grid.SetColumn(eye, 3);
                row.Children.Add(eye);
                var trash = UI.IconBtn("trash", "Eliminar", () => { canvas.CommitText(); M.Delete(a.Id); RebuildOptions(); RebuildLayers(); }, 14);
                trash.Width = 28; trash.Height = 28;
                Grid.SetColumn(trash, 4);
                row.Children.Add(trash);
                // Clic derecho: Traer al frente, Enviar al fondo, Mostrar/Ocultar y Eliminar.
                row.MouseRightButtonUp += (s, e) =>
                {
                    canvas.CommitText();
                    var menu = canvas.LayerMenu(a, false);
                    menu.Closed += (_, __) => { RebuildOptions(); RebuildLayers(); };
                    menu.PlacementTarget = row;
                    menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
                    menu.IsOpen = true;
                    e.Handled = true;
                };
                row.MouseLeftButtonDown += (s, e) =>
                {
                    if (e.ClickCount == 2) { Rename(row, name, a); e.Handled = true; return; }
                    canvas.CommitText();
                    M.SelectedId = a.Id;
                    canvas.SyncOptionsFrom(a);
                    if (M.Tool != Tool.Select && M.Tool != a.Tool) { }
                    M.Notify();
                    RebuildOptions();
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
                var border = new Border { CornerRadius = new CornerRadius(7), Child = row, Margin = new Thickness(6, 1, 6, 1), Background = a.Id == M.SelectedId ? Theme.AccentSoft : Brushes.Transparent };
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

        readonly StackPanel side = new StackPanel { Margin = new Thickness(14, 12, 14, 14) };

        void BuildSidebar()
        {
            sidebar.Child = new ScrollViewer { Content = side, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            RefreshSidebar();
        }

        void RefreshSidebar()
        {
            side.Children.Clear();
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var sw = UI.Switch(M.HasBackground, on =>
            {
                M.BgKind = on ? (M.BgWallpaper != null && File.Exists(M.BgWallpaper) ? BGKind.Wallpaper : BGKind.Gradient) : BGKind.None;
                M.NotifyOptions();
                RefreshSidebar();
            });
            DockPanel.SetDock(sw, Dock.Right);
            head.Children.Add(sw);
            head.Children.Add(UI.Text("Fondo", 15, FontWeights.SemiBold));
            side.Children.Add(head);

            side.Children.Add(SideTitle("Degradados"));
            var grads = new WrapPanel();
            for (int i = 0; i < Backgrounds.Gradients.Length; i++)
            {
                int k = i;
                grads.Children.Add(Swatch(new ImageBrush(Backgrounds.Swatch(i)), M.BgKind == BGKind.Gradient && M.BgGradient == i, () => { M.BgKind = BGKind.Gradient; M.BgGradient = k; M.NotifyOptions(); RefreshSidebar(); }));
            }
            side.Children.Add(grads);

            side.Children.Add(SideTitle("Fondos de pantalla"));
            var walls = new WrapPanel();
            foreach (var f in Backgrounds.Wallpapers())
            {
                var file = f;
                var thumb = Imaging.LoadThumb(f, 120);
                if (thumb == null) continue;
                walls.Children.Add(Swatch(new ImageBrush(thumb) { Stretch = Stretch.UniformToFill }, M.BgKind == BGKind.Wallpaper && M.BgWallpaper == f, () => { M.BgKind = BGKind.Wallpaper; M.BgWallpaper = file; M.NotifyOptions(); RefreshSidebar(); }));
            }
            var add = new Button { Style = Theme.Style("Pill"), Width = 40, Height = 40, Margin = new Thickness(3), Padding = new Thickness(0), Content = Icons.Make("plus", 16) };
            UI.Tip(add, "Agregar un fondo de pantalla");
            add.Click += (s, e) =>
            {
                var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.webp", Multiselect = true };
                if (dlg.ShowDialog(this) == true)
                {
                    foreach (var f in dlg.FileNames) if (!Settings.Current.UserWallpapers.Contains(f)) Settings.Current.UserWallpapers.Add(f);
                    Settings.Save();
                    M.BgKind = BGKind.Wallpaper; M.BgWallpaper = dlg.FileNames.Last(); M.NotifyOptions();
                    RefreshSidebar();
                }
            };
            walls.Children.Add(add);
            side.Children.Add(walls);

            side.Children.Add(SideTitle("Desenfocado"));
            var blurs = new WrapPanel();
            var blurred = M.BlurredImage;
            for (int v = 0; v < 3; v++)
            {
                int k = v;
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    Backgrounds.DrawAspectFill(dc, blurred, new Rect(0, 0, 72, 72));
                    if (v == 1) dc.DrawRectangle(Theme.Brush(0xFFFFFF, 90), null, new Rect(0, 0, 72, 72));
                    if (v == 2) dc.DrawRectangle(Theme.Brush(0x000000, 102), null, new Rect(0, 0, 72, 72));
                }
                var swatch = Imaging.Render(dv, 72, 72);
                blurs.Children.Add(Swatch(new ImageBrush(swatch), M.BgKind == BGKind.Blurred && M.BgBlur == v, () => { M.BgKind = BGKind.Blurred; M.BgBlur = k; M.NotifyOptions(); RefreshSidebar(); }));
            }
            side.Children.Add(blurs);

            side.Children.Add(SideTitle("Color"));
            var cols = new WrapPanel();
            foreach (var h in Theme.Palette)
            {
                var c = Theme.Hex(h);
                cols.Children.Add(Swatch(new SolidColorBrush(c), M.BgKind == BGKind.Color && M.BgColor == c, () => { M.BgKind = BGKind.Color; M.BgColor = c; M.NotifyOptions(); RefreshSidebar(); }, 30));
            }
            side.Children.Add(cols);

            side.Children.Add(SideTitle("Ajustes"));
            side.Children.Add(SideSlider("Relleno", 0, 200, M.Padding, v => { M.Padding = Math.Round(v); M.NotifyOptions(); }));
            side.Children.Add(SideSlider("Borde interior", 0, 60, M.Inset, v => { M.Inset = Math.Round(v); M.NotifyOptions(); }));
            var bal = UI.Row("Equilibrio automático", UI.Switch(M.AutoBalance, on => { M.AutoBalance = on; M.NotifyOptions(); }), null, false);
            side.Children.Add(bal);
            side.Children.Add(SideSlider("Sombra", 0, 1, M.Shadow, v => { M.Shadow = v; M.NotifyOptions(); }));
            side.Children.Add(SideSlider("Esquinas", 0, 40, M.Corners, v => { M.Corners = Math.Round(v); M.NotifyOptions(); }));

            side.Children.Add(SideTitle("Proporción"));
            side.Children.Add(UI.Dropdown(Enum.GetValues(typeof(BGRatio)).Cast<BGRatio>().Select(r => (ToolInfo.Title(r), r)).ToList(), M.BgRatio, v => { M.BgRatio = v; M.NotifyOptions(); }, 120));

            side.Children.Add(SideTitle("Alineación"));
            var align = new UniformGrid { Rows = 3, Columns = 3, Width = 102, Height = 102, HorizontalAlignment = HorizontalAlignment.Left };
            for (int i = 0; i < 9; i++)
            {
                int k = i;
                var b = new ToggleButton { Style = Theme.Style("ToolBtn"), Width = 30, Height = 30, IsChecked = M.Alignment == i };
                b.Content = new Ellipse { Width = 8, Height = 8, Fill = M.Alignment == i ? Theme.Accent : Theme.Brush(0xB0B0B8) };
                b.Click += (s, e) => { M.Alignment = k; M.NotifyOptions(); RefreshSidebar(); };
                align.Children.Add(b);
            }
            side.Children.Add(align);
        }

        static TextBlock SideTitle(string t) { var x = UI.Text(t, 12, FontWeights.SemiBold, Theme.TextSoft); x.Margin = new Thickness(0, 14, 0, 6); return x; }

        static Button Swatch(Brush fill, bool selected, Action click, double size = 40)
        {
            var b = new Button { Style = Theme.Style("Pill"), Width = size, Height = size, Margin = new Thickness(3), Padding = new Thickness(0), Background = Brushes.Transparent };
            var t = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(size * 0.22));
            bd.SetValue(Border.BackgroundProperty, fill);
            bd.SetValue(Border.BorderBrushProperty, selected ? Theme.Accent : Theme.Brush(0x000000, 30));
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(selected ? 2.5 : 1));
            t.VisualTree = bd;
            b.Template = t;
            b.Click += (s, e) => click();
            return b;
        }

        static FrameworkElement SideSlider(string title, double min, double max, double value, Action<double> set)
        {
            var g = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var t = UI.Text(title, 12.5);
            t.Width = 100;
            g.Children.Add(t);
            var s = UI.Slider(min, max, value, set, 150);
            g.Children.Add(s);
            return g;
        }

        // ---------- Teclado ----------

        void OnKey(object sender, KeyEventArgs e)
        {
            if (canvas.IsEditingText) return;
            if (Keyboard.FocusedElement is TextBox) return;
            var mods = Keyboard.Modifiers;
            bool ctrl = (mods & ModifierKeys.Control) != 0, shift = (mods & ModifierKeys.Shift) != 0;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;

            var pin = Settings.Current.LocalPin;
            if (pin != null && pin.Vk == (uint)KeyInterop.VirtualKeyFromKey(key) && pin.Mods == ModsOf(mods)) { Pin(); e.Handled = true; return; }

            if (ctrl)
            {
                switch (key)
                {
                    case Key.Z: if (shift) M.Redo(); else M.Undo(); e.Handled = true; return;
                    case Key.Y: M.Redo(); e.Handled = true; return;
                    case Key.C: CopyAndPark(); e.Handled = true; return;
                    case Key.S: if (shift) Save(true); else SaveAndClose(); e.Handled = true; return;
                    case Key.D: M.Duplicate(); e.Handled = true; return;
                    case Key.V: var img = Imaging.ImageFromClipboard(); if (img != null) M.InsertImage(img); e.Handled = true; return;
                    case Key.D0: case Key.NumPad0: canvas.FitToWindow(); e.Handled = true; return;
                    case Key.D1: case Key.NumPad1: canvas.SetRealZoom(1); e.Handled = true; return;
                    case Key.OemPlus: case Key.Add: canvas.SetRealZoom(canvas.RealZoom * 1.25); e.Handled = true; return;
                    case Key.OemMinus: case Key.Subtract: canvas.SetRealZoom(canvas.RealZoom / 1.25); e.Handled = true; return;
                }
                return;
            }
            switch (key)
            {
                case Key.Escape:
                    if (M.CropMode) { M.CancelCrop(); SyncTools(); }
                    else if (M.SelectedId != null) { M.SelectedId = null; M.Notify(); RebuildOptions(); RebuildLayers(); }
                    else Park(true);
                    e.Handled = true; return;
                case Key.Enter:
                    if (M.CropMode) { M.ApplyCrop(); SyncTools(); e.Handled = true; }
                    else if (M.Selected?.Tool == Tool.Text) { canvas.BeginTextEdit(M.Selected, false); e.Handled = true; }
                    return;
                case Key.Delete:
                case Key.Back:
                    if (M.SelectedId.HasValue) { M.Delete(M.SelectedId.Value); e.Handled = true; }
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
                case EditorKeyAction.Crop: ToggleCrop(); break;
                default:
                    var t = EditorKeys.ToolOf(act.Value);
                    if (t.HasValue) { if (M.CropMode) M.CancelCrop(); M.Tool = t.Value; }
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

        void Done() => Park(true);

        /// <summary>Esconde el editor sin perder lo editado. Con card: deja su tarjeta de acceso rápido.</summary>
        public void Park(bool card)
        {
            canvas.CommitText();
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
