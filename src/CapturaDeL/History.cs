using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CapturaDeL
{
    public class HistoryItem
    {
        public string Path { get; set; }
        public string Kind { get; set; } = "Captura";   // Captura | Video | GIF
        public DateTime Date { get; set; } = DateTime.Now;
        public int Width { get; set; }
        public int Height { get; set; }
    }

    /// <summary>Historial de capturas y grabaciones (en %LOCALAPPDATA%\Captura de L\Historial).</summary>
    public class History
    {
        public static readonly History Shared = new History();
        public event Action Changed;
        public List<HistoryItem> Items { get; private set; } = new List<HistoryItem>();

        public static string Folder
        {
            get
            {
                string p = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Captura de L", "Historial");
                Directory.CreateDirectory(p);
                return p;
            }
        }

        string IndexPath => System.IO.Path.Combine(Folder, "historial.json");

        History() { Load(); }

        void Load()
        {
            try
            {
                if (File.Exists(IndexPath))
                    Items = JsonSerializer.Deserialize<List<HistoryItem>>(File.ReadAllText(IndexPath)) ?? new List<HistoryItem>();
            }
            catch { Items = new List<HistoryItem>(); }
            Items = Items.Where(i => File.Exists(i.Path)).ToList();
        }

        void Persist()
        {
            try { File.WriteAllText(IndexPath, JsonSerializer.Serialize(Items)); } catch { }
            Changed?.Invoke();
        }

        public HistoryItem AddImage(BitmapSource img)
        {
            try
            {
                string name = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".png";
                string p = System.IO.Path.Combine(Folder, name);
                File.WriteAllBytes(p, Imaging.EncodePng(img));
                var it = new HistoryItem { Path = p, Kind = "Captura", Width = img.PixelWidth, Height = img.PixelHeight };
                Items.Insert(0, it);
                Trim();
                Persist();
                return it;
            }
            catch { return null; }
        }

        public HistoryItem AddFile(string file, string kind)
        {
            try
            {
                string p = System.IO.Path.Combine(Folder, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + System.IO.Path.GetExtension(file));
                File.Copy(file, p, true);
                var it = new HistoryItem { Path = p, Kind = kind };
                Items.Insert(0, it);
                Trim();
                Persist();
                return it;
            }
            catch { return null; }
        }

        void Trim()
        {
            int limit = Settings.Current.HistoryLimit;
            if (limit <= 0) return;
            while (Items.Count > limit)
            {
                var last = Items[Items.Count - 1];
                Items.RemoveAt(Items.Count - 1);
                try { File.Delete(last.Path); } catch { }
            }
        }

        public void Remove(HistoryItem it)
        {
            Items.Remove(it);
            try { File.Delete(it.Path); } catch { }
            Persist();
        }

        public void Clear()
        {
            foreach (var it in Items) { try { File.Delete(it.Path); } catch { } }
            Items.Clear();
            Persist();
        }
    }

    /// <summary>Ventana del historial.</summary>
    public class HistoryWindow : Window
    {
        static HistoryWindow instance;
        readonly WrapPanel grid = new WrapPanel { Margin = new Thickness(14) };
        string filter = "Todo";

        public static void ShowWindow()
        {
            if (instance == null) { instance = new HistoryWindow(); instance.Closed += (s, e) => instance = null; }
            instance.Show();
            if (instance.WindowState == WindowState.Minimized) instance.WindowState = WindowState.Normal;
            instance.Activate();
        }

        HistoryWindow()
        {
            Title = "Historial — Captura de L";
            Width = 900; Height = 620; MinWidth = 520; MinHeight = 360;
            Background = Brushes.White;
            FontFamily = Theme.Font;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Icon = AppInfo.IconImage;
            var root = new DockPanel();
            var top = new DockPanel { Margin = new Thickness(16, 14, 16, 4) };
            var title = UI.Text("Historial", 20, FontWeights.SemiBold);
            top.Children.Add(title);
            var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            right.Children.Add(UI.Segmented(new List<(string, string)> { ("Todo", "Todo"), ("Capturas", "Captura"), ("Grabaciones", "Video") }, "Todo", v => { filter = v; Refresh(); }));
            var clear = UI.Btn("Borrar todo", () =>
            {
                if (MessageBox.Show(this, "¿Borrar todo el historial? No se puede deshacer.", "Captura de L", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                    History.Shared.Clear();
            });
            clear.Margin = new Thickness(10, 0, 0, 0);
            right.Children.Add(clear);
            DockPanel.SetDock(right, Dock.Right);
            top.Children.Insert(0, right);
            DockPanel.SetDock(top, Dock.Top);
            root.Children.Add(top);
            root.Children.Add(new ScrollViewer { Content = grid, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Content = root;
            History.Shared.Changed += Refresh;
            Closed += (s, e) => History.Shared.Changed -= Refresh;
            Refresh();
        }

        void Refresh()
        {
            Dispatcher.Invoke(() =>
            {
                grid.Children.Clear();
                var items = History.Shared.Items.Where(i => filter == "Todo" || (filter == "Captura" ? i.Kind == "Captura" : i.Kind != "Captura")).ToList();
                if (items.Count == 0)
                {
                    var t = UI.Text("Aún no hay nada aquí.", 14, null, Theme.TextSoft);
                    t.Margin = new Thickness(10, 30, 0, 0);
                    grid.Children.Add(t);
                    return;
                }
                foreach (var it in items) grid.Children.Add(Tile(it));
            });
        }

        FrameworkElement Tile(HistoryItem it)
        {
            var img = new Image { Stretch = Stretch.Uniform, Height = 120 };
            if (it.Kind == "Captura" || it.Kind == "GIF") img.Source = Imaging.LoadThumb(it.Path, 360);
            var thumb = new Border
            {
                Background = Theme.Panel,
                CornerRadius = new CornerRadius(10),
                Height = 132,
                Width = 196,
                Padding = new Thickness(6),
                Child = img.Source != null ? img : (UIElement)Icons.Make("video", 40, Theme.TextSoft),
            };
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
            void A(string icon, string tip, Action a) => actions.Children.Add(UI.IconBtn(icon, tip, a, 16));
            if (it.Kind == "Captura")
            {
                A("copy", "Copiar", () => { var b = Imaging.Load(it.Path); if (b != null && Imaging.CopyToClipboard(b, it.Path)) HUD.Toast("Copiado al portapapeles", "copy"); });
                A("edit", "Anotar", () => { var b = Imaging.Load(it.Path); if (b != null) EditorWindow.Open(b, 1, false); });
                A("pin", "Fijar en la pantalla", () => { var b = Imaging.Load(it.Path); if (b != null) PinWindow.Show(b, 1, null, null); });
            }
            else
            {
                A("play", "Abrir", () => OpenFile(it.Path));
                A("edit", "Editar video", () => VideoEditorWindow.Open(it.Path));
            }
            A("save", "Guardar en la carpeta de exportación", () =>
            {
                try
                {
                    string dest = FileNames.Unique(Settings.Current.SaveFolder, FileNames.Next(), System.IO.Path.GetExtension(it.Path));
                    File.Copy(it.Path, dest);
                    HUD.Toast("Guardado", "save", System.IO.Path.GetFileName(dest));
                }
                catch (Exception ex) { HUD.Toast("No se pudo guardar", "close", ex.Message); }
            });
            A("folder", "Mostrar en la carpeta", () => Process.Start("explorer.exe", $"/select,\"{it.Path}\""));
            A("trash", "Eliminar", () => History.Shared.Remove(it));
            var label = UI.Text($"{it.Kind} · {it.Date:dd/MM HH:mm}", 11.5, null, Theme.TextSoft);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.Margin = new Thickness(0, 6, 0, 0);
            var sp = new StackPanel { Margin = new Thickness(8), Width = 196 };
            sp.Children.Add(thumb);
            sp.Children.Add(label);
            sp.Children.Add(actions);
            thumb.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount == 2)
                {
                    if (it.Kind == "Captura") { var b = Imaging.Load(it.Path); if (b != null) EditorWindow.Open(b, 1, false); }
                    else OpenFile(it.Path);
                }
            };
            return sp;
        }

        static void OpenFile(string p)
        {
            try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); } catch { }
        }
    }
}
