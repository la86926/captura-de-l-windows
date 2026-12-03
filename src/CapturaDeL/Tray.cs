using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SD = System.Drawing;
using WF = System.Windows.Forms;

namespace CapturaDeL
{
    /// <summary>Ícono en la bandeja (junto al reloj) con el menú de Captura de L.</summary>
    public sealed class Tray : IDisposable
    {
        public static Tray Shared;
        readonly WF.NotifyIcon icon;
        readonly SD.Icon normalIcon, recIcon;

        public Tray()
        {
            try { normalIcon = new SD.Icon(AppInfo.IcoPath, 32, 32); } catch { normalIcon = SD.SystemIcons.Application; }
            recIcon = MakeRecordingIcon();
            icon = new WF.NotifyIcon { Icon = normalIcon, Text = "Captura de L", Visible = Settings.Current.ShowTrayIcon };
            menu = new WF.ContextMenuStrip { ShowImageMargin = true, Font = new SD.Font("Segoe UI", 9.5f), Renderer = new WF.ToolStripProfessionalRenderer(new SoftColors()) };
            menu.Opening += (s, e) => { e.Cancel = false; Fill(); };
            icon.ContextMenuStrip = menu;
            icon.MouseUp += (s, e) =>
            {
                if (e.Button != WF.MouseButtons.Left) return;
                if (RecordingController.Shared.IsRecording) { RecordingController.Shared.Stop(); return; }
                // Clic izquierdo: el mismo menú (necesita la app al frente para cerrarse al hacer clic fuera).
                var mi = typeof(WF.NotifyIcon).GetMethod("ShowContextMenu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (mi != null) mi.Invoke(icon, null); else menu.Show(WF.Cursor.Position);
            };
            RecordingController.Shared.StateChanged += on => Application.Current.Dispatcher.Invoke(() =>
            {
                icon.Icon = on ? recIcon : normalIcon;
                icon.Text = on ? "Captura de L — grabando (clic para detener)" : "Captura de L";
            });
        }

        public void UpdateVisibility() => icon.Visible = Settings.Current.ShowTrayIcon;

        static SD.Icon MakeRecordingIcon()
        {
            using var bmp = new SD.Bitmap(32, 32);
            using (var g = SD.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SD.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(SD.Color.Transparent);
                using var b = new SD.SolidBrush(SD.Color.FromArgb(255, 59, 48));
                g.FillEllipse(b, 5, 5, 22, 22);
                using var w = new SD.SolidBrush(SD.Color.White);
                g.FillRectangle(w, 12, 12, 8, 8);
            }
            return SD.Icon.FromHandle(bmp.GetHicon());
        }

        static SD.Image MenuIcon(string name)
        {
            try
            {
                var el = Icons.Make(name, 16, Theme.Brush(0x3A3A3C), 1.9);
                el.Measure(new Size(16, 16));
                el.Arrange(new Rect(0, 0, 16, 16));
                var src = Imaging.Render(el, 16, 16);
                return Imaging.ToGdi(src);
            }
            catch { return null; }
        }

        readonly WF.ContextMenuStrip menu;

        /// <summary>Arma el menú cada vez que se abre (así muestra los atajos y estados actuales).</summary>
        void Fill()
        {
            menu.Items.Clear();
            var head = new WF.ToolStripMenuItem($"Captura de L  v{AppInfo.Version}") { Enabled = false };
            try { if (AppInfo.IconImage is BitmapSource bs) head.Image = Imaging.ToGdi(Imaging.Resize(bs, 16, 16)); } catch { }
            menu.Items.Add(head);
            menu.Items.Add(new WF.ToolStripSeparator());
            void Add(HotkeyAction a)
            {
                var sc = HotkeyInfo.Get(a);
                var it = new WF.ToolStripMenuItem(HotkeyInfo.Title(a), MenuIcon(HotkeyInfo.Icon(a)), (s, e) => Later(() => CaptureController.Perform(a)))
                {
                    ShortcutKeyDisplayString = sc != null && HotkeyInfo.IsSafe(sc) ? sc.Display : "",
                };
                if (a == HotkeyAction.DesktopIcons) it.Text = DesktopIcons.Visible ? "Ocultar íconos del escritorio" : "Mostrar íconos del escritorio";
                if ((a == HotkeyAction.RecordVideo || a == HotkeyAction.RecordGif) && RecordingController.Shared.IsRecording) it.Text = "Detener la grabación";
                menu.Items.Add(it);
            }
            // La captura larga automática va primero, a la mano.
            foreach (var a in new[] { HotkeyAction.ScrollAuto, HotkeyAction.Area, HotkeyAction.Window, HotkeyAction.Fullscreen, HotkeyAction.Previous, HotkeyAction.Timer, HotkeyAction.Scrolling, HotkeyAction.Ocr }) Add(a);
            menu.Items.Add(new WF.ToolStripSeparator());
            Add(HotkeyAction.RecordVideo);
            Add(HotkeyAction.RecordGif);
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add(new WF.ToolStripMenuItem("Abrir imagen para anotar…", MenuIcon("openImage"), (s, e) => Later(OpenImage)));
            menu.Items.Add(new WF.ToolStripMenuItem("Fijar imagen copiada", MenuIcon("pin"), (s, e) => Later(PinClipboard)));
            var pins = new WF.ToolStripMenuItem("Capturas fijadas", MenuIcon("lock"));
            pins.DropDownItems.Add("Desbloquear todas", null, (s, e) => Later(PinWindow.UnlockAll));
            pins.DropDownItems.Add("Cerrar todas", null, (s, e) => Later(PinWindow.CloseAll));
            pins.Enabled = PinWindow.All.Count > 0;
            menu.Items.Add(pins);
            Add(HotkeyAction.History);
            Add(HotkeyAction.ShowDesktop);
            Add(HotkeyAction.DesktopIcons);
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add(new WF.ToolStripMenuItem("Ajustes…", MenuIcon("gear"), (s, e) => Later(() => PreferencesWindow.ShowPane())));
            menu.Items.Add(new WF.ToolStripMenuItem("Acerca de Captura de L", MenuIcon("info"), (s, e) => Later(() => PreferencesWindow.ShowPane(PrefPane.About))));
            menu.Items.Add(new WF.ToolStripMenuItem("Salir", MenuIcon("power"), (s, e) => Later(App.Quit)));
        }

        /// <summary>Para las pruebas: cuántas opciones tiene el menú.</summary>
        public int MenuItemCount { get { Fill(); return menu.Items.Count; } }

        static void Later(Action a)
        {
            // Deja que el menú se cierre antes de capturar.
            CaptureController.Later(160, a);
        }

        static void OpenImage()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.tif;*.tiff" };
            // Si es una imagen guardada con Captura de L, vuelven sus anotaciones editables.
            if (dlg.ShowDialog() == true) ProjectStore.Open(dlg.FileName);
        }

        static void PinClipboard()
        {
            var img = Imaging.ImageFromClipboard();
            if (img == null) { HUD.Toast("No hay ninguna imagen copiada", "clipboard"); return; }
            PinWindow.Show(img, ScreenCapture.CursorMonitor().Scale, null, null);
        }

        public void Dispose()
        {
            icon.Visible = false;
            icon.Dispose();
        }

        sealed class SoftColors : WF.ProfessionalColorTable
        {
            public override SD.Color MenuItemSelected => SD.Color.FromArgb(233, 234, 251);
            public override SD.Color MenuItemBorder => SD.Color.FromArgb(233, 234, 251);
            public override SD.Color MenuBorder => SD.Color.FromArgb(220, 220, 226);
            public override SD.Color ToolStripDropDownBackground => SD.Color.White;
            public override SD.Color ImageMarginGradientBegin => SD.Color.White;
            public override SD.Color ImageMarginGradientMiddle => SD.Color.White;
            public override SD.Color ImageMarginGradientEnd => SD.Color.White;
            public override SD.Color SeparatorDark => SD.Color.FromArgb(229, 229, 234);
            public override SD.Color SeparatorLight => SD.Color.White;
        }
    }
}
