using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace CapturaDeL
{
    public enum PrefPane { General, Shortcuts, QuickAccess, Wallpaper, Captures, Recording, Annotate, About }

    public static class StartupItem
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "Captura de L";

        public static bool Enabled
        {
            get
            {
                try { using var k = Registry.CurrentUser.OpenSubKey(Key); return k?.GetValue(Name) != null; } catch { return false; }
            }
        }

        public static void Set(bool on)
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(Key, true) ?? Registry.CurrentUser.CreateSubKey(Key);
                if (on) k.SetValue(Name, $"\"{Environment.ProcessPath}\" --bandeja");
                else k.DeleteValue(Name, false);
            }
            catch { }
        }
    }

    /// <summary>Ajustes con barra lateral de colores.</summary>
    public class PreferencesWindow : Window
    {
        static PreferencesWindow instance;
        readonly ContentControl content = new ContentControl();
        readonly StackPanel nav = new StackPanel { Margin = new Thickness(10, 14, 10, 10) };
        PrefPane current;

        public static PreferencesWindow ShowPane(PrefPane pane = PrefPane.General)
        {
            if (instance == null) { instance = new PreferencesWindow(); instance.Closed += (s, e) => instance = null; }
            instance.Select(pane);
            instance.Show();
            if (instance.WindowState == WindowState.Minimized) instance.WindowState = WindowState.Normal;
            instance.Activate();
            return instance;
        }

        public static string PaneTitle(PrefPane p) => p switch
        {
            PrefPane.General => "General", PrefPane.Shortcuts => "Atajos", PrefPane.QuickAccess => "Acceso rápido",
            PrefPane.Wallpaper => "Fondos de pantalla", PrefPane.Captures => "Capturas", PrefPane.Recording => "Grabación",
            PrefPane.Annotate => "Anotar", _ => "Acerca de",
        };

        static string PaneIcon(PrefPane p) => p switch
        {
            PrefPane.General => "gear", PrefPane.Shortcuts => "keyboard", PrefPane.QuickAccess => "copy",
            PrefPane.Wallpaper => "image", PrefPane.Captures => "camera", PrefPane.Recording => "video",
            PrefPane.Annotate => "pencil", _ => "info",
        };

        static Color PaneColor(PrefPane p) => p switch
        {
            PrefPane.General => Theme.Hex(0x8E8E93), PrefPane.Shortcuts => Theme.Hex(0x6E6E73), PrefPane.QuickAccess => Theme.Hex(0x34C759),
            PrefPane.Wallpaper => Theme.Hex(0x5AC8FA), PrefPane.Captures => Theme.Hex(0x0A84FF), PrefPane.Recording => Theme.Hex(0xFF375F),
            PrefPane.Annotate => Theme.Hex(0xFF9F6E), _ => Theme.Hex(0x6A6FE6),
        };

        PreferencesWindow()
        {
            Title = "Ajustes — Captura de L";
            Icon = AppInfo.IconImage;
            Width = 860; Height = 640; MinWidth = 720; MinHeight = 480;
            Background = Brushes.White;
            FontFamily = Theme.Font;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var side = new Border { Background = Theme.Panel, BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 1, 0), Child = nav };
            grid.Children.Add(side);
            var scroll = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(28, 20, 28, 20) };
            Grid.SetColumn(scroll, 1);
            grid.Children.Add(scroll);
            Content = grid;
            BuildNav();
            PreviewKeyDown += OnRecorderKey;
        }

        void BuildNav()
        {
            nav.Children.Clear();
            foreach (PrefPane p in Enum.GetValues(typeof(PrefPane)))
            {
                var pane = p;
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(UI.Badge(PaneIcon(p), PaneColor(p), 24));
                var t = UI.Text(PaneTitle(p), 13.5);
                t.Margin = new Thickness(10, 0, 0, 0);
                sp.Children.Add(t);
                var b = new Border
                {
                    Child = sp, Padding = new Thickness(8, 6, 8, 6), CornerRadius = new CornerRadius(8), Cursor = Cursors.Hand,
                    Background = p == current ? Brushes.White : Brushes.Transparent, Margin = new Thickness(0, 1, 0, 1),
                };
                if (p == current) b.Effect = UI.Shadow(6, 0.1, 1);
                b.MouseLeftButtonUp += (s, e) => Select(pane);
                nav.Children.Add(b);
            }
        }

        public void Select(PrefPane p)
        {
            current = p;
            BuildNav();
            var sp = new StackPanel { MaxWidth = 620, HorizontalAlignment = HorizontalAlignment.Left };
            var title = UI.Text(PaneTitle(p), 22, FontWeights.SemiBold);
            title.Margin = new Thickness(0, 0, 0, 16);
            sp.Children.Add(title);
            switch (p)
            {
                case PrefPane.General: General(sp); break;
                case PrefPane.Shortcuts: Shortcuts(sp); break;
                case PrefPane.QuickAccess: QuickAccessPane(sp); break;
                case PrefPane.Wallpaper: Wallpapers(sp); break;
                case PrefPane.Captures: Captures(sp); break;
                case PrefPane.Recording: Recording(sp); break;
                case PrefPane.Annotate: Annotate(sp); break;
                default: About(sp); break;
            }
            content.Content = sp;
        }

        static AppSettings S => Settings.Current;
        static void Save() => Settings.Save();
        static CheckBox Sw(bool v, Action<bool> set) => UI.Switch(v, b => { set(b); Save(); });

        // ---------- General ----------

        void General(StackPanel sp)
        {
            sp.Children.Add(UI.Section("App"));
            sp.Children.Add(UI.CardRows(
                UI.Row("Abrir al iniciar Windows", Sw(StartupItem.Enabled, v => { S.StartWithWindows = v; StartupItem.Set(v); })),
                UI.Row("Mostrar ícono en la bandeja", Sw(S.ShowTrayIcon, v => { S.ShowTrayIcon = v; Tray.Shared?.UpdateVisibility(); }), "Si lo ocultas, abre Captura de L de nuevo para ver los Ajustes."),
                UI.Row("Mostrar nombres al pasar el ratón", Sw(S.ShowTips, v => S.ShowTips = v))));

            sp.Children.Add(UI.Section("Captura"));
            sp.Children.Add(UI.CardRows(
                UI.Row("Ocultar íconos del escritorio al capturar", Sw(S.HideIconsWhileCapturing, v => S.HideIconsWhileCapturing = v)),
                UI.Row("Sonido al capturar", Sw(S.PlaySound, v => { S.PlaySound = v; if (v) Sounds.Shutter(); }))));

            sp.Children.Add(UI.Section("Exportar"));
            var folder = UI.Btn(ShortPath(S.SaveFolder), null, "Pill", "folder");
            folder.MaxWidth = 280;
            folder.Click += (s, e) =>
            {
                var dlg = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = S.SaveFolder, Description = "Ubicación de exportación", UseDescriptionForTitle = true };
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) { S.SaveFolder = dlg.SelectedPath; Save(); Select(current); }
            };
            var prefix = new TextBox { Style = Theme.Style("Field"), Width = 200, Text = S.FilePrefix };
            prefix.LostKeyboardFocus += (s, e) => { S.FilePrefix = string.IsNullOrWhiteSpace(prefix.Text) ? "Captura de L" : prefix.Text.Trim(); Save(); };
            sp.Children.Add(UI.CardRows(
                UI.Row("Ubicación de exportación", folder, "Ahí se guarda desde el acceso rápido, después de capturar y con los demás botones de Guardar."),
                UI.Row("Formato de imagen", UI.Segmented(new List<(string, string)> { ("PNG", "png"), ("JPG", "jpg") }, S.ImageFormat, v => { S.ImageFormat = v; Save(); })),
                UI.Row("Nombre de los archivos", prefix)));

            sp.Children.Add(UI.Section("Después de capturar"));
            sp.Children.Add(AfterCaptureGrid());

            sp.Children.Add(UI.Section("Historial"));
            sp.Children.Add(UI.CardRows(
                UI.Row("Guardar en el historial", UI.Dropdown(new List<(string, int)> { ("Últimas 50", 50), ("Últimas 100", 100), ("Últimas 500", 500), ("Sin límite", 0) }, S.HistoryLimit, v => { S.HistoryLimit = v; Save(); }, 130)),
                UI.Row("Ver el historial", UI.Btn("Abrir", HistoryWindow.ShowWindow, "Pill", "history"))));
        }

        static string ShortPath(string p)
        {
            if (string.IsNullOrEmpty(p)) return "Elegir…";
            var name = System.IO.Path.GetFileName(p.TrimEnd('\\'));
            return string.IsNullOrEmpty(name) ? p : name;
        }

        Border AfterCaptureGrid()
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
            int row = 0;
            void AddRow(UIElement a, UIElement b, UIElement c)
            {
                g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(38) });
                foreach (var (e, col) in new[] { (a, 0), (b, 1), (c, 2) })
                {
                    if (e == null) continue;
                    if (e is FrameworkElement fe) { fe.VerticalAlignment = VerticalAlignment.Center; if (col > 0) fe.HorizontalAlignment = HorizontalAlignment.Center; }
                    Grid.SetRow(e, row); Grid.SetColumn(e, col);
                    g.Children.Add(e);
                }
                row++;
            }
            AddRow(UI.Text("Acción", 12, FontWeights.SemiBold, Theme.TextSoft), UI.Text("Captura", 12, FontWeights.SemiBold, Theme.TextSoft), UI.Text("Grabación", 12, FontWeights.SemiBold, Theme.TextSoft));
            AddRow(UI.Text("Mostrar acceso rápido"), Sw(S.AfterShowOverlay, v => S.AfterShowOverlay = v), Sw(S.RecAfterOverlay, v => S.RecAfterOverlay = v));
            AddRow(UI.Text("Copiar al portapapeles"), Sw(S.AfterCopy, v => S.AfterCopy = v), Sw(S.RecAfterCopy, v => S.RecAfterCopy = v));
            AddRow(UI.Text("Guardar"), Sw(S.AfterSave, v => S.AfterSave = v), Sw(S.RecAfterSave, v => S.RecAfterSave = v));
            AddRow(UI.Text("Abrir la herramienta de anotar / el editor de video"), Sw(S.AfterAnnotate, v => S.AfterAnnotate = v), Sw(S.RecAfterEditor, v => S.RecAfterEditor = v));
            AddRow(UI.Text("Fijar en la pantalla"), Sw(S.AfterPin, v => S.AfterPin = v), UI.Text("—", 13, null, Theme.TextSoft));
            var sp = new StackPanel();
            sp.Children.Add(UI.Text("Elige qué pasa después de tomar una captura o grabar un video.", 12, null, Theme.TextSoft, true));
            sp.Children.Add(new Border { Height = 8 });
            sp.Children.Add(g);
            return UI.Card(sp, new Thickness(14, 10, 14, 8));
        }

        // ---------- Atajos ----------

        string search = "";
        StackPanel shortcutList;

        void Shortcuts(StackPanel sp)
        {
            var box = new TextBox { Style = Theme.Style("Field"), Text = search, Width = 300, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 14) };
            var hint = UI.Text("Buscar atajos", 13, null, Theme.TextSoft);
            hint.IsHitTestVisible = false;
            hint.Margin = new Thickness(10, 0, 0, 14);
            hint.Visibility = string.IsNullOrEmpty(search) ? Visibility.Visible : Visibility.Collapsed;
            var g = new Grid();
            g.Children.Add(box);
            g.Children.Add(hint);
            box.TextChanged += (s, e) => { search = box.Text; hint.Visibility = string.IsNullOrEmpty(search) ? Visibility.Visible : Visibility.Collapsed; FillShortcuts(); };
            sp.Children.Add(g);
            shortcutList = new StackPanel();
            sp.Children.Add(shortcutList);
            FillShortcuts();
        }

        bool Matches(string title) => string.IsNullOrWhiteSpace(search) || title.IndexOf(search.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0;

        void FillShortcuts()
        {
            shortcutList.Children.Clear();
            var global = new List<Grid>();
            foreach (HotkeyAction a in Enum.GetValues(typeof(HotkeyAction)))
            {
                if (!Matches(HotkeyInfo.Title(a))) continue;
                var aa = a;
                var rec = GlobalRecorder(aa);
                var row = UI.Row(HotkeyInfo.Title(a), rec, HotkeyManager.Shared.Failed.Contains(a) ? "Lo usa otra app: elige otro" : null);
                if (HotkeyManager.Shared.Failed.Contains(a) && ((StackPanel)row.Children[0]).Children.Count > 1)
                    ((TextBlock)((StackPanel)row.Children[0]).Children[1]).Foreground = Theme.Brush(0xFF3B30);
                var icon = UI.Badge(HotkeyInfo.Icon(a), Theme.Indigo, 22);
                icon.Margin = new Thickness(0, 0, 10, 0);
                var left = (StackPanel)row.Children[0];
                var holder = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Remove(left);
                holder.Children.Add(icon);
                holder.Children.Add(left);
                Grid.SetColumn(holder, 0);
                row.Children.Insert(0, holder);
                global.Add(row);
            }
            if (global.Count > 0)
            {
                shortcutList.Children.Add(UI.Section("En todo Windows"));
                shortcutList.Children.Add(UI.CardRows(global.ToArray()));
                shortcutList.Children.Add(Note("Funcionan en cualquier app. Usa al menos Ctrl, Alt o Win (la tecla P no se permite). Clic derecho para quitar o restablecer."));
            }
            var local = new List<Grid>();
            foreach (EditorKeyAction a in Enum.GetValues(typeof(EditorKeyAction)))
            {
                if (!Matches(EditorKeys.Title(a))) continue;
                local.Add(UI.Row(EditorKeys.Title(a), EditorRecorder(a)));
            }
            if (Matches("Fijar en la pantalla")) local.Add(UI.Row("Fijar en la pantalla", LocalPinRecorder()));
            if (local.Count > 0)
            {
                shortcutList.Children.Add(UI.Section("Herramientas de anotar"));
                shortcutList.Children.Add(UI.CardRows(local.ToArray()));
                var reset = UI.Btn("Restablecer", () => { EditorKeys.ResetAll(); S.LocalPin = null; Save(); FillShortcuts(); });
                var dp = new DockPanel();
                DockPanel.SetDock(reset, Dock.Right);
                dp.Children.Add(reset);
                dp.Children.Add(Note("Solo en la ventana de anotaciones (nunca en otras apps). Clic derecho en una tecla para quitarla."));
                shortcutList.Children.Add(dp);
            }
        }

        static TextBlock Note(string t) { var x = UI.Text(t, 12, null, Theme.TextSoft, true); x.Margin = new Thickness(4, -6, 0, 18); return x; }

        // Grabación de atajos
        Button recordingButton;
        Action<KeyEventArgs> recordingHandler;

        void StartRecording(Button b, Action<KeyEventArgs> handler)
        {
            StopRecording();
            recordingButton = b;
            recordingHandler = handler;
            b.Content = "Pulsa el atajo…";
            b.Background = Theme.AccentSoft;
            HotkeyManager.Shared.UnregisterAll();
        }

        void StopRecording()
        {
            if (recordingButton == null) return;
            recordingButton = null;
            recordingHandler = null;
            HotkeyManager.Shared.RegisterAll();
            if (current == PrefPane.Shortcuts) FillShortcuts();
        }

        void OnRecorderKey(object sender, KeyEventArgs e)
        {
            if (recordingHandler == null) return;
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Escape) { StopRecording(); return; }
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
            recordingHandler(e);
        }

        static uint Mods()
        {
            var m = Keyboard.Modifiers;
            uint r = 0;
            if ((m & ModifierKeys.Control) != 0) r |= Native.MOD_CONTROL;
            if ((m & ModifierKeys.Alt) != 0) r |= Native.MOD_ALT;
            if ((m & ModifierKeys.Shift) != 0) r |= Native.MOD_SHIFT;
            if ((m & ModifierKeys.Windows) != 0) r |= Native.MOD_WIN;
            return r;
        }

        Button RecorderButton(string text)
        {
            var b = new Button { Style = Theme.Style("Pill"), MinWidth = 130, Content = text, FontFamily = Theme.Font };
            return b;
        }

        Button GlobalRecorder(HotkeyAction a)
        {
            var sc = HotkeyInfo.Get(a);
            var b = RecorderButton(sc?.Display ?? "Grabar atajo");
            b.Click += (s, e) => StartRecording(b, ev =>
            {
                var key = ev.Key == Key.System ? ev.SystemKey : ev.Key;
                if (key == Key.Back || key == Key.Delete) { HotkeyInfo.Set(a, null); StopRecording(); return; }
                var n = new Shortcut((uint)KeyInterop.VirtualKeyFromKey(key), Mods());
                if (!HotkeyInfo.IsSafe(n)) { System.Media.SystemSounds.Beep.Play(); return; }
                HotkeyInfo.Set(a, n);
                StopRecording();
                if (HotkeyManager.Shared.Failed.Contains(a)) HUD.Toast("Ese atajo ya lo usa otra app", "close", "Elige otra combinación.");
            });
            b.ContextMenu = RecorderMenu(() => { HotkeyInfo.Set(a, null); HotkeyManager.Shared.RegisterAll(); FillShortcuts(); }, () => { HotkeyInfo.Reset(a); HotkeyManager.Shared.RegisterAll(); FillShortcuts(); });
            return b;
        }

        Button EditorRecorder(EditorKeyAction a)
        {
            var k = EditorKeys.Get(a);
            var b = RecorderButton(k?.Label ?? "—");
            b.MinWidth = 70;
            b.Click += (s, e) => StartRecording(b, ev =>
            {
                var key = ev.Key == Key.System ? ev.SystemKey : ev.Key;
                if (key == Key.Back || key == Key.Delete) { EditorKeys.Set(a, null); StopRecording(); return; }
                if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0) { System.Media.SystemSounds.Beep.Play(); return; }
                uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);
                if (vk == 'P' || vk == 0) { System.Media.SystemSounds.Beep.Play(); return; }
                EditorKeys.Set(a, new EditorKey(vk, KeyLabel(vk)));
                StopRecording();
            });
            b.ContextMenu = RecorderMenu(() => { EditorKeys.Set(a, null); FillShortcuts(); }, () =>
            {
                S.EditorKeys.Remove(a.ToString()); S.EditorKeysCleared.Remove(a.ToString()); Save(); FillShortcuts();
            });
            return b;
        }

        Button LocalPinRecorder()
        {
            var b = RecorderButton(S.LocalPin?.Display ?? "Sin atajo");
            b.Click += (s, e) => StartRecording(b, ev =>
            {
                var key = ev.Key == Key.System ? ev.SystemKey : ev.Key;
                if (key == Key.Back || key == Key.Delete) { S.LocalPin = null; Save(); StopRecording(); return; }
                var n = new Shortcut((uint)KeyInterop.VirtualKeyFromKey(key), Mods());
                if (n.Mods == 0 || n.Vk == 'P') { System.Media.SystemSounds.Beep.Play(); return; }
                S.LocalPin = n; Save();
                StopRecording();
            });
            b.ContextMenu = RecorderMenu(() => { S.LocalPin = null; Save(); FillShortcuts(); }, () => { S.LocalPin = null; Save(); FillShortcuts(); });
            return b;
        }

        static ContextMenu RecorderMenu(Action clear, Action reset)
        {
            var m = new ContextMenu();
            var i1 = new MenuItem { Header = "Quitar atajo" }; i1.Click += (s, e) => clear();
            var i2 = new MenuItem { Header = "Restablecer" }; i2.Click += (s, e) => reset();
            m.Items.Add(i1); m.Items.Add(i2);
            return m;
        }

        static string KeyLabel(uint vk)
        {
            var state = new byte[256];
            var sb = new System.Text.StringBuilder(8);
            int n = Native.ToUnicode(vk, Native.MapVirtualKey(vk, 0), state, sb, sb.Capacity, 0);
            if (n > 0)
            {
                var s = sb.ToString(0, Math.Min(n, sb.Length)).Trim();
                if (s.Length > 0) return s.ToUpperInvariant();
            }
            return KeyNames.Name(vk);
        }

        // ---------- Acceso rápido ----------

        void QuickAccessPane(StackPanel sp)
        {
            sp.Children.Add(UI.Section("Aspecto"));
            var sizes = new List<(string, int)> { ("Pequeño", 0), ("Mediano", 1), ("Grande", 2) };
            var sizeLabel = UI.Text(SizeText(), 12, null, Theme.TextSoft);
            var sizeRow = new StackPanel { Orientation = Orientation.Horizontal };
            sizeRow.Children.Add(UI.Segmented(sizes, S.QaSize, v => { S.QaSize = v; Save(); sizeLabel.Text = SizeText(); }));
            sizeLabel.Margin = new Thickness(10, 0, 0, 0);
            sizeRow.Children.Add(sizeLabel);
            sp.Children.Add(UI.CardRows(
                UI.Row("Posición", UI.Segmented(new List<(string, bool)> { ("Izquierda", false), ("Derecha", true) }, S.QaRight, v => { S.QaRight = v; Save(); QuickAccess.Shared.Layout(); })),
                UI.Row("Mover a la pantalla activa", Sw(S.QaActiveScreen, v => S.QaActiveScreen = v)),
                UI.Row("Tamaño", sizeRow)));
            sp.Children.Add(UI.Section("Comportamiento"));
            sp.Children.Add(UI.CardRows(
                UI.Row("Cerrar automáticamente", Sw(S.QaAutoClose, v => S.QaAutoClose = v)),
                UI.Row("Al cerrarse", UI.Segmented(new List<(string, string)> { ("Guardar y cerrar", "saveClose"), ("Cerrar", "close") }, S.QaAutoCloseAction, v => { S.QaAutoCloseAction = v; Save(); })),
                UI.Row("Después de", UI.Dropdown(new List<(string, int)> { ("30 segundos", 30), ("1 minuto", 60), ("2 minutos", 120), ("5 minutos", 300), ("10 minutos", 600) }, S.QaAutoCloseInterval, v => { S.QaAutoCloseInterval = v; Save(); }, 130)),
                UI.Row("Cerrar al arrastrar", Sw(S.QaCloseAfterDrag, v => S.QaCloseAfterDrag = v)),
                UI.Row("Al pulsar Guardar", UI.Dropdown(new List<(string, bool)> { ("Guardar en la «Ubicación de exportación»", false), ("Preguntar dónde guardar", true) }, S.QaSaveAsk, v => { S.QaSaveAsk = v; Save(); }, 230), "Pulsa con Alt para elegir el destino.")));
        }

        static string SizeText()
        {
            var s = QuickAccess.CardSize;
            var scale = ScreenCapture.CursorMonitor().Scale;
            return $"{(int)(s.Width * scale)} × {(int)(s.Height * scale)} px";
        }

        // ---------- Fondos de pantalla ----------

        void Wallpapers(StackPanel sp)
        {
            sp.Children.Add(UI.Text("Fondos para tus capturas en el editor.", 12.5, null, Theme.TextSoft));
            sp.Children.Add(new Border { Height = 12 });
            var wrap = new WrapPanel();
            string bundled = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Fondos");
            foreach (var f in Backgrounds.Wallpapers())
            {
                var file = f;
                var thumb = Imaging.LoadThumb(f, 260);
                if (thumb == null) continue;
                var g = new Grid { Width = 150, Height = 96, Margin = new Thickness(0, 0, 12, 12) };
                g.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = new ImageBrush(thumb) { Stretch = Stretch.UniformToFill }, BorderBrush = Theme.Line, BorderThickness = new Thickness(1) });
                if (!f.StartsWith(bundled, StringComparison.OrdinalIgnoreCase))
                {
                    var del = UI.IconBtn("close", "Quitar", () => { S.UserWallpapers.Remove(file); Save(); Select(PrefPane.Wallpaper); }, 12);
                    del.Width = 24; del.Height = 24; del.Background = Brushes.White;
                    del.HorizontalAlignment = HorizontalAlignment.Right; del.VerticalAlignment = VerticalAlignment.Top; del.Margin = new Thickness(4);
                    g.Children.Add(del);
                }
                wrap.Children.Add(g);
            }
            var add = new Button { Style = Theme.Style("Pill"), Width = 150, Height = 96, Margin = new Thickness(0, 0, 12, 12) };
            var addSp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            addSp.Children.Add(Icons.Make("plus", 22));
            addSp.Children.Add(UI.Text("Agregar", 12.5));
            add.Content = addSp;
            add.Click += (s, e) =>
            {
                var dlg = new OpenFileDialog { Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.webp", Multiselect = true };
                if (dlg.ShowDialog(this) == true)
                {
                    foreach (var f in dlg.FileNames) if (!S.UserWallpapers.Contains(f)) S.UserWallpapers.Add(f);
                    Save();
                    Select(PrefPane.Wallpaper);
                }
            };
            wrap.Children.Add(add);
            sp.Children.Add(wrap);
        }

        // ---------- Capturas ----------

        void Captures(StackPanel sp)
        {
            sp.Children.Add(UI.Section("Al seleccionar"));
            sp.Children.Add(UI.CardRows(
                UI.Row("Capturar al soltar el ratón", Sw(!S.AdjustSelection, v => S.AdjustSelection = !v), "Si lo apagas, puedes ajustar el área y elegir una acción antes de capturar."),
                UI.Row("Congelar la pantalla", Sw(S.FreezeScreen, v => S.FreezeScreen = v)),
                UI.Row("Mostrar lupa", Sw(S.ShowMagnifier, v => S.ShowMagnifier = v)),
                UI.Row("Mostrar líneas guía", Sw(S.ShowCrosshair, v => S.ShowCrosshair = v))));
            sp.Children.Add(UI.Section("Captura"));
            sp.Children.Add(UI.CardRows(
                UI.Row("Incluir el cursor", Sw(S.ShowCursor, v => S.ShowCursor = v)),
                UI.Row("Sombra en las capturas de ventana", Sw(S.WindowShadow, v => S.WindowShadow = v)),
                UI.Row("Temporizador", UI.Segmented(new List<(string, int)> { ("3 s", 3), ("5 s", 5), ("10 s", 10) }, S.TimerSeconds, v => { S.TimerSeconds = v; Save(); }))));
        }

        // ---------- Grabación ----------

        void Recording(StackPanel sp)
        {
            sp.Children.Add(UI.Section("Video"));
            sp.Children.Add(UI.CardRows(
                UI.Row("Fotogramas por segundo", UI.Segmented(new List<(string, int)> { ("30", 30), ("60", 60) }, S.RecordFps, v => { S.RecordFps = v; Save(); })),
                UI.Row("Grabar el micrófono", Sw(S.RecordMic, v => S.RecordMic = v)),
                UI.Row("Grabar el audio del sistema", Sw(S.RecordSystemAudio, v => S.RecordSystemAudio = v)),
                UI.Row("Mostrar los clics", Sw(S.RecordClicks, v => S.RecordClicks = v)),
                UI.Row("Mostrar las teclas", Sw(S.RecordKeys, v => S.RecordKeys = v)),
                UI.Row("Mostrar la cámara", Sw(S.RecordWebcam, v => S.RecordWebcam = v)),
                UI.Row("Cuenta regresiva", Sw(S.RecordCountdown, v => S.RecordCountdown = v))));
            sp.Children.Add(UI.Section("GIF"));
            sp.Children.Add(UI.CardRows(
                UI.Row("Fotogramas por segundo", UI.Segmented(new List<(string, int)> { ("10", 10), ("15", 15), ("20", 20), ("25", 25) }, S.GifFps, v => { S.GifFps = v; Save(); })),
                UI.Row("Ancho máximo", UI.Segmented(new List<(string, int)> { ("640 px", 640), ("800 px", 800), ("1000 px", 1000), ("1280 px", 1280) }, S.GifMaxWidth, v => { S.GifMaxWidth = v; Save(); }))));
        }

        // ---------- Anotar ----------

        void Annotate(StackPanel sp)
        {
            sp.Children.Add(UI.Section("Herramientas"));
            sp.Children.Add(UI.CardRows(
                UI.Row("Invertir la dirección de la flecha", Sw(S.InvertArrow, v => S.InvertArrow = v), "También con Alt al dibujarla."),
                UI.Row("Dibujo suavizado", Sw(S.SmoothDrawing, v => S.SmoothDrawing = v)),
                UI.Row("Recordar si la herramienta de fondo estaba abierta", Sw(S.RememberBackgroundTool, v => S.RememberBackgroundTool = v)),
                UI.Row("Dibujar sombra en los objetos", Sw(S.ObjectShadow, v => S.ObjectShadow = v)),
                UI.Row("Ampliar el lienzo automáticamente", Sw(S.AutoExpandCanvas, v => S.AutoExpandCanvas = v)),
                UI.Row("Guías inteligentes", Sw(S.SmartGuides, v => S.SmartGuides = v), "Al mover un elemento aparecen líneas para alinearlo con otros o con el centro. Mantén Ctrl para moverlo libre.")));
            sp.Children.Add(UI.Section("Ventana"));
            sp.Children.Add(UI.CardRows(UI.Row("Siempre encima", Sw(S.EditorOnTop, v => S.EditorOnTop = v))));
            sp.Children.Add(UI.Section("Accesibilidad"));
            sp.Children.Add(UI.CardRows(UI.Row("Mostrar nombres de colores", Sw(S.ShowColorNames, v => S.ShowColorNames = v))));
        }

        // ---------- Acerca de ----------

        void About(StackPanel sp)
        {
            var img = new Image { Source = AppInfo.IconImage, Width = 96, Height = 96, HorizontalAlignment = HorizontalAlignment.Left };
            sp.Children.Add(img);
            var n = UI.Text("Captura de L", 20, FontWeights.SemiBold); n.Margin = new Thickness(0, 10, 0, 0);
            sp.Children.Add(n);
            sp.Children.Add(UI.Text($"Versión {AppInfo.Version} para Windows", 13, null, Theme.TextSoft));
            var d = UI.Text("Capturas, anotaciones y grabaciones de pantalla.", 13, null, Theme.TextMain, true); d.Margin = new Thickness(0, 10, 0, 16);
            sp.Children.Add(d);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(UI.Btn("Abrir carpeta de capturas", () => { try { Process.Start("explorer.exe", $"\"{S.SaveFolder}\""); } catch { } }, "Pill", "folder"));
            var h = UI.Btn("Historial", HistoryWindow.ShowWindow, "Pill", "history"); h.Margin = new Thickness(8, 0, 0, 0);
            row.Children.Add(h);
            sp.Children.Add(row);
            var info = UI.Text($"Grabador: {(FFmpeg.Available ? "incluido" : "no encontrado")} · Ajustes: {Settings.Folder}", 11.5, null, Theme.TextSoft, true);
            info.Margin = new Thickness(0, 18, 0, 0);
            sp.Children.Add(info);
        }
    }
}
