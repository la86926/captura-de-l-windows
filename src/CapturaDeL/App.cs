using System.Collections.Generic;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace CapturaDeL
{
    public static class AppInfo
    {
        public static string Version
        {
            get
            {
                var v = typeof(AppInfo).Assembly.GetName().Version;
                return v == null ? "1.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
            }
        }

        static ImageSource icon;
        public static ImageSource IconImage
        {
            get
            {
                if (icon != null) return icon;
                try
                {
                    string png = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.png");
                    if (File.Exists(png)) icon = Imaging.Load(png);
                    else icon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/app.ico"));
                }
                catch { }
                return icon;
            }
        }

        public static string IcoPath => Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");

        public static void Log(string text)
        {
            try { File.AppendAllText(Path.Combine(Settings.Folder, "errores.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] v{Version}\n{text}\n\n"); } catch { }
        }
    }

    public static class Program
    {
        static Mutex mutex;
        public static string[] Args = Array.Empty<string>();
        public static List<string> PendingOpen = new List<string>();

        static readonly string[] ImageExts = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".tif", ".tiff", ".heic" };
        public static readonly string[] VideoExts = { ".mp4", ".mov", ".m4v", ".avi", ".mkv", ".webm", ".wmv" };

        /// <summary>Imágenes y videos pasados por «Abrir con» (o arrastrados sobre el programa).</summary>
        public static List<string> FilesToOpen(string[] args)
        {
            return args.Where(a => !a.StartsWith("--") && File.Exists(a)
                && (ImageExts.Contains(Path.GetExtension(a).ToLowerInvariant()) || VideoExts.Contains(Path.GetExtension(a).ToLowerInvariant()))).ToList();
        }

        /// <summary>Los videos se abren en el editor de video; las imágenes para anotar.</summary>
        public static void OpenAny(string f)
        {
            if (VideoExts.Contains(Path.GetExtension(f).ToLowerInvariant())) VideoEditorWindow.Open(f);
            else ProjectStore.Open(f);
        }

        [STAThread]
        public static int Main(string[] args)
        {
            Args = args;
            bool selfTest = args.Contains("--selftest");
            if (!selfTest)
            {
                mutex = new Mutex(true, @"Local\CapturaDeL-Instancia", out bool created);
                if (!created)
                {
                    // Ya está abierta: se le pasan las imágenes a abrir («Abrir con») o se le pide que muestre los Ajustes.
                    var files = FilesToOpen(args);
                    if (files.Count > 0) { try { File.WriteAllLines(Path.Combine(Settings.Folder, "abrir.txt"), files); } catch { } }
                    try { using var ev = EventWaitHandle.OpenExisting(@"Local\CapturaDeL-Mostrar"); ev.Set(); } catch { }
                    return 0;
                }
            }
            var app = new App { SelfTestMode = selfTest };
            PendingOpen = FilesToOpen(args);
            int code = app.Run();
            GC.KeepAlive(mutex);
            return code;
        }
    }

    public class App : Application
    {
        public bool SelfTestMode;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            DispatcherUnhandledException += (s, ex) =>
            {
                AppInfo.Log(ex.Exception.ToString());
                ex.Handled = true;
                if (!SelfTestMode) HUD.Toast("Algo salió mal", "close", ex.Exception.Message);
            };
            AppDomain.CurrentDomain.UnhandledException += (s, ex) => AppInfo.Log(ex.ExceptionObject?.ToString());
            Theme.Install(this);
            Settings.Load();

            if (SelfTestMode)
            {
                string outDir = Program.Args.SkipWhile(a => a != "--selftest").Skip(1).FirstOrDefault() ?? Path.Combine(Path.GetTempPath(), "cdl-selftest");
                SelfTest.Start(outDir);
                return;
            }

            if (!Settings.Current.Onboarded && Settings.Current.StartWithWindows) StartupItem.Set(true);
            HotkeyManager.Shared.Fired += a => CaptureController.Perform(a);
            HotkeyManager.Shared.RegisterAll();
            Tray.Shared = new Tray();
            _ = History.Shared;
            if (HotkeyManager.Shared.Failed.Count > 0)
            {
                var names = string.Join(", ", HotkeyManager.Shared.Failed.Select(HotkeyInfo.Title));
                HUD.Toast("Otra app ya usa un atajo", "close", $"Cámbialo en Ajustes › Atajos: {names}", 5);
            }
            bool opening = Program.PendingOpen.Count > 0;
            if (!Settings.Current.Onboarded && !Program.Args.Contains("--bandeja") && !opening) OnboardingWindow.ShowWindow();
            foreach (var f in Program.PendingOpen) Program.OpenAny(f);
            ListenForSecondInstance();
        }

        void ListenForSecondInstance()
        {
            var ev = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\CapturaDeL-Mostrar");
            var t = new Thread(() =>
            {
                while (true)
                {
                    ev.WaitOne();
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        var pending = Path.Combine(Settings.Folder, "abrir.txt");
                        if (File.Exists(pending))
                        {
                            string[] files = Array.Empty<string>();
                            try { files = File.ReadAllLines(pending); File.Delete(pending); } catch { }
                            foreach (var f in files.Where(File.Exists)) Program.OpenAny(f);
                            if (files.Length > 0) return;
                        }
                        PreferencesWindow.ShowPane();
                    }));
                }
            }) { IsBackground = true };
            t.Start();
        }

        public static void Quit()
        {
            try { HotkeyManager.Shared.UnregisterAll(); } catch { }
            try { if (RecordingController.Shared.IsRecording) RecordingController.Shared.Stop(); } catch { }
            try { Tray.Shared?.Dispose(); } catch { }
            Current.Shutdown();
        }

        /// <summary>Deja que la interfaz se actualice durante un rato (para las pruebas).</summary>
        public static void Pump(int ms)
        {
            var frame = new DispatcherFrame();
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(1, ms)) };
            t.Tick += (s, e) => { t.Stop(); frame.Continue = false; };
            t.Start();
            Dispatcher.PushFrame(frame);
        }
    }
}
