using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace CapturaDeL
{
    /// <summary>Tarjetas flotantes de acceso rápido (abajo a la izquierda o a la derecha).</summary>
    public class QuickAccess
    {
        public static readonly QuickAccess Shared = new QuickAccess();
        public readonly List<QuickCard> Cards = new List<QuickCard>();

        public static Size CardSize => Settings.Current.QaSize switch
        {
            0 => new Size(140, 102),
            2 => new Size(220, 160),
            _ => new Size(165, 120),
        };

        public QuickCard Add(BitmapSource img, double scale, string savedPath = null, EditorWindow editor = null)
        {
            var c = new QuickCard(img, scale, null, null) { SavedPath = savedPath, Editor = editor };
            Push(c);
            return c;
        }

        public QuickCard AddFile(string path, string kind, BitmapSource thumb)
        {
            var c = new QuickCard(thumb, 1, path, kind) { SavedPath = path };
            Push(c);
            return c;
        }

        void Push(QuickCard c)
        {
            Cards.Insert(0, c);
            c.Closed += (s, e) => { Cards.Remove(c); Layout(); };
            c.Show();
            Layout();
            foreach (var extra in Cards.Skip(6).ToList()) { Cards.Remove(extra); extra.CloseCard(); }
        }

        /// <summary>Reemplaza la tarjeta de un editor (al volver a minimizarlo).</summary>
        public QuickCard Replace(EditorWindow editor, BitmapSource img, double scale)
        {
            var old = Cards.FirstOrDefault(c => c.Editor == editor);
            if (old != null) { old.SetImage(img); return old; }
            return Add(img, scale, null, editor);
        }

        public void Layout()
        {
            var mon = Settings.Current.QaActiveScreen ? ScreenCapture.CursorMonitor() : ScreenCapture.Monitors().First(m => m.Primary);
            double s = mon.Scale;
            var size = CardSize;
            int w = (int)((size.Width + 24) * s), h = (int)((size.Height + 24) * s);
            int margin = (int)(6 * s);
            int x = Settings.Current.QaRight ? mon.WorkArea.Right - w - margin : mon.WorkArea.X + margin;
            int y = mon.WorkArea.Bottom - h - margin;
            foreach (var c in Cards)
            {
                Win.Place(c, new System.Drawing.Rectangle(x, y, w, h));
                y -= (int)((size.Height + 10) * s);
            }
        }

        public void CloseAll()
        {
            foreach (var c in Cards.ToList()) c.CloseCard();
        }
    }

    public class QuickCard : Window
    {
        public BitmapSource ImageSrc { get; private set; }
        public double ImgScale;
        public string SavedPath;
        public EditorWindow Editor;
        readonly string filePath;      // grabaciones
        readonly string kind;
        readonly Image thumb = new Image { Stretch = Stretch.UniformToFill };
        readonly Grid overlay = new Grid { Opacity = 0 };
        DispatcherTimer autoClose;
        Point downAt;
        bool dragging;

        public bool IsVideo => filePath != null;

        public QuickCard(BitmapSource img, double scale, string file, string kind)
        {
            ImageSrc = img; ImgScale = scale; filePath = file; this.kind = kind;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            FontFamily = Theme.Font;
            var size = QuickAccess.CardSize;
            Width = size.Width + 24; Height = size.Height + 24;

            thumb.Source = img;
            RenderOptions.SetBitmapScalingMode(thumb, BitmapScalingMode.HighQuality);
            var content = new Grid();
            content.Children.Add(new Border { Background = Theme.Panel });
            if (img != null) content.Children.Add(thumb);
            else content.Children.Add(Icons.Make("video", 42, Theme.TextSoft));
            if (IsVideo)
            {
                var tag = new Border { Background = Theme.Brush(0x000000, 150), CornerRadius = new CornerRadius(6), Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom };
                tag.Child = UI.Text(kind ?? "Video", 11, FontWeights.SemiBold, Brushes.White);
                content.Children.Add(tag);
            }
            BuildOverlay();
            content.Children.Add(overlay);
            var card = new Border
            {
                Width = size.Width,
                Height = size.Height,
                CornerRadius = new CornerRadius(12),
                BorderBrush = Theme.Brush(0x000000, 30),
                BorderThickness = new Thickness(1),
                Background = Brushes.White,
                Margin = new Thickness(12),
                Effect = UI.Shadow(14, 0.28, 3),
            };
            var clip = new Border { CornerRadius = new CornerRadius(11), ClipToBounds = true, Child = content };
            content.Clip = new RectangleGeometry(new Rect(0, 0, size.Width - 2, size.Height - 2), 11, 11);
            card.Child = clip;
            Content = card;

            MouseEnter += (s, e) => overlay.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(120)));
            MouseLeave += (s, e) => overlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(160)));
            PreviewMouseLeftButtonDown += (s, e) => { downAt = e.GetPosition(this); dragging = false; if (e.ClickCount == 2) { e.Handled = true; Edit(); } };
            PreviewMouseMove += (s, e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed || dragging) return;
                var p = e.GetPosition(this);
                if (Math.Abs(p.X - downAt.X) + Math.Abs(p.Y - downAt.Y) > 8 && !(e.OriginalSource is FrameworkElement fe && fe.TemplatedParent is Button)) StartDrag();
            };
            SourceInitialized += (s, e) => { Win.NoActivate(this); Win.Exclude(this); };
            Opacity = 0;
            Loaded += (s, e) => BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180)));
            StartAutoClose();
        }

        void BuildOverlay()
        {
            overlay.Children.Add(new Border { Background = Theme.Brush(0x000000, 90) });
            var center = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            center.Children.Add(Pill(IsVideo ? "Abrir" : "Copiar", IsVideo ? (Action)Open : Copy));
            var save = Pill("Guardar", Save);
            save.Margin = new Thickness(0, 6, 0, 0);
            center.Children.Add(save);
            overlay.Children.Add(center);
            overlay.Children.Add(Circle("close", "Cerrar", CloseCard, HorizontalAlignment.Left, VerticalAlignment.Top));
            if (!IsVideo) overlay.Children.Add(Circle("pin", "Fijar en la pantalla", Pin, HorizontalAlignment.Right, VerticalAlignment.Top));
            overlay.Children.Add(Circle("edit", IsVideo ? "Editar video" : "Anotar", Edit, HorizontalAlignment.Left, VerticalAlignment.Bottom));
            overlay.Children.Add(Circle("trash", "Eliminar", Delete, HorizontalAlignment.Right, VerticalAlignment.Bottom));
        }

        Button Pill(string text, Action a)
        {
            var b = new Button { Style = Theme.Style("Pill"), Content = text, Width = 86, Padding = new Thickness(6, 4, 6, 4), Background = Theme.Brush(0xFFFFFF, 240), FontSize = 12, FontWeight = FontWeights.SemiBold };
            b.Click += (s, e) => a();
            return b;
        }

        Button Circle(string icon, string tip, Action a, HorizontalAlignment h, VerticalAlignment v)
        {
            var b = new Button { Style = Theme.Style("Pill"), Width = 26, Height = 26, Padding = new Thickness(0), Background = Theme.Brush(0xFFFFFF, 240), HorizontalAlignment = h, VerticalAlignment = v, Margin = new Thickness(6) };
            b.Template = CircleTemplate();
            b.Content = Icons.Make(icon, 13, Theme.Brush(0x1C1C1E), 2.2);
            UI.Tip(b, tip);
            b.Click += (s, e) => a();
            return b;
        }

        static ControlTemplate circleTemplate;
        static ControlTemplate CircleTemplate()
        {
            if (circleTemplate != null) return circleTemplate;
            var t = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(13));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            t.VisualTree = bd;
            circleTemplate = t;
            return t;
        }

        public void SetImage(BitmapSource img)
        {
            ImageSrc = img;
            thumb.Source = img;
            SavedPath = null;
            StartAutoClose();
        }

        void StartAutoClose()
        {
            autoClose?.Stop();
            var s = Settings.Current;
            if (!s.QaAutoClose) return;
            autoClose = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(10, s.QaAutoCloseInterval)) };
            autoClose.Tick += (o, e) =>
            {
                autoClose.Stop();
                if (IsMouseOver) { StartAutoClose(); return; }
                if (s.QaAutoCloseAction == "saveClose" && SavedPath == null && !IsVideo)
                {
                    try { SavedPath = CaptureController.SaveToFolder(ImageSrc); } catch { }
                }
                CloseCard();
            };
            autoClose.Start();
        }

        public void CloseCard()
        {
            autoClose?.Stop();
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(150));
            fade.Completed += (s, e) => { try { Close(); } catch { } };
            BeginAnimation(OpacityProperty, fade);
        }

        void Copy()
        {
            if (IsVideo) return;
            if (Imaging.CopyToClipboard(ImageSrc, SavedPath)) HUD.Toast("Copiado al portapapeles", "copy");
        }

        void Open()
        {
            try { Process.Start(new ProcessStartInfo(filePath) { UseShellExecute = true }); } catch { }
        }

        void Save()
        {
            try
            {
                bool ask = Settings.Current.QaSaveAsk || (Keyboard.Modifiers & ModifierKeys.Alt) != 0;
                if (IsVideo)
                {
                    string dest;
                    if (ask)
                    {
                        var dlg = new Microsoft.Win32.SaveFileDialog { FileName = Path.GetFileName(filePath), InitialDirectory = Settings.Current.SaveFolder, Filter = "Video|*" + Path.GetExtension(filePath) };
                        if (dlg.ShowDialog() != true) return;
                        dest = dlg.FileName;
                    }
                    else dest = FileNames.Unique(Settings.Current.SaveFolder, Path.GetFileNameWithoutExtension(filePath), Path.GetExtension(filePath));
                    if (!string.Equals(Path.GetFullPath(dest), Path.GetFullPath(filePath), StringComparison.OrdinalIgnoreCase)) File.Copy(filePath, dest, true);
                    HUD.Toast("Guardado", "save", Path.GetFileName(dest));
                }
                else
                {
                    string p = ask ? CaptureController.SaveAs(ImageSrc) : CaptureController.SaveToFolder(ImageSrc);
                    if (p == null) return;
                    SavedPath = p;
                    HUD.Toast("Guardado", "save", Path.GetFileName(p));
                }
                CloseCard();
            }
            catch (Exception ex) { HUD.Toast("No se pudo guardar", "close", ex.Message); }
        }

        void Pin()
        {
            PinWindow.Show(ImageSrc, ImgScale, Editor, null);
            CloseCard();
        }

        void Edit()
        {
            if (IsVideo) { VideoEditorWindow.Open(filePath); CloseCard(); return; }
            if (Editor != null && Editor.IsParked) Editor.Reopen();
            else EditorWindow.Open(ImageSrc, ImgScale, true);
            Editor = null;
            CloseCard();
        }

        void Delete()
        {
            if (Editor != null) { try { Editor.Discard(); } catch { } }
            CloseCard();
        }

        void StartDrag()
        {
            dragging = true;
            try
            {
                string path = IsVideo ? filePath : (SavedPath ?? Imaging.TempPng(ImageSrc));
                var data = new DataObject();
                data.SetFileDropList(new StringCollection { path });
                if (!IsVideo) data.SetImage(ImageSrc);
                var result = DragDrop.DoDragDrop(this, data, DragDropEffects.Copy | DragDropEffects.Move);
                if (result != DragDropEffects.None && Settings.Current.QaCloseAfterDrag) CloseCard();
            }
            catch { }
        }
    }
}
