using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Interop;

namespace CapturaDeL
{
    public enum HotkeyAction { Area, Window, Fullscreen, Previous, Timer, Scrolling, Ocr, RecordVideo, RecordGif, History, ShowDesktop, DesktopIcons, ScrollAuto }

    public static class HotkeyInfo
    {
        public static string Title(HotkeyAction a) => a switch
        {
            HotkeyAction.ScrollAuto => "Captura larga automática",
            HotkeyAction.Area => "Capturar área",
            HotkeyAction.Window => "Capturar ventana",
            HotkeyAction.Fullscreen => "Capturar pantalla completa",
            HotkeyAction.Previous => "Capturar área anterior",
            HotkeyAction.Timer => "Captura con temporizador",
            HotkeyAction.Scrolling => "Captura con desplazamiento",
            HotkeyAction.Ocr => "Capturar texto (OCR)",
            HotkeyAction.RecordVideo => "Grabar pantalla",
            HotkeyAction.RecordGif => "Grabar GIF",
            HotkeyAction.History => "Historial de capturas",
            HotkeyAction.ShowDesktop => "Mostrar el escritorio",
            HotkeyAction.DesktopIcons => "Ocultar íconos del escritorio",
            _ => a.ToString(),
        };

        public static string Icon(HotkeyAction a) => a switch
        {
            HotkeyAction.Area => "area",
            HotkeyAction.Window => "window",
            HotkeyAction.Fullscreen => "display",
            HotkeyAction.Previous => "undo",
            HotkeyAction.Timer => "timer",
            HotkeyAction.Scrolling => "scroll",
            HotkeyAction.ScrollAuto => "longDown",
            HotkeyAction.Ocr => "ocr",
            HotkeyAction.RecordVideo => "video",
            HotkeyAction.RecordGif => "gif",
            HotkeyAction.History => "history",
            HotkeyAction.ShowDesktop => "showDesktop",
            HotkeyAction.DesktopIcons => "eyeSlash",
            _ => "more",
        };

        /// <summary>
        /// Atajos por defecto: Alt+Mayús+número. No chocan con la escritura ni con los atajos
        /// habituales de Word, Excel o los navegadores (y nunca usan la tecla P).
        /// </summary>
        public static Shortcut Default(HotkeyAction a)
        {
            uint m = Native.MOD_ALT | Native.MOD_SHIFT;
            return a switch
            {
                HotkeyAction.Area => new Shortcut('4', m),
                HotkeyAction.Fullscreen => new Shortcut('3', m),
                HotkeyAction.RecordVideo => new Shortcut('5', m),
                HotkeyAction.RecordGif => new Shortcut('6', m),
                HotkeyAction.Window => new Shortcut('7', m),
                HotkeyAction.Scrolling => new Shortcut('8', m),
                HotkeyAction.ScrollAuto => new Shortcut('L', m),
                HotkeyAction.Ocr => new Shortcut('9', m),
                HotkeyAction.Timer => new Shortcut('2', m),
                HotkeyAction.History => new Shortcut('0', m),
                _ => null,
            };
        }

        public static Shortcut Get(HotkeyAction a)
        {
            var s = Settings.Current;
            string k = a.ToString();
            if (s.HotkeysCleared.Contains(k)) return null;
            if (s.Hotkeys.TryGetValue(k, out var sc) && sc != null) return sc;
            return Default(a);
        }

        public static void Set(HotkeyAction a, Shortcut sc)
        {
            var s = Settings.Current;
            string k = a.ToString();
            s.Hotkeys.Remove(k);
            s.HotkeysCleared.Remove(k);
            if (sc == null) s.HotkeysCleared.Add(k);
            else s.Hotkeys[k] = sc;
            Settings.Save();
        }

        public static void Reset(HotkeyAction a)
        {
            var s = Settings.Current;
            s.Hotkeys.Remove(a.ToString());
            s.HotkeysCleared.Remove(a.ToString());
            Settings.Save();
        }

        /// <summary>Un atajo de todo Windows necesita Ctrl, Alt o Win; la tecla P nunca se usa.</summary>
        public static bool IsSafe(Shortcut s)
            => s != null && s.Vk != 'P' && (s.Mods & (Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_WIN)) != 0;
    }

    /// <summary>Atajos globales con RegisterHotKey.</summary>
    public sealed class HotkeyManager
    {
        public static readonly HotkeyManager Shared = new HotkeyManager();
        public event Action<HotkeyAction> Fired;
        public HashSet<HotkeyAction> Failed { get; } = new HashSet<HotkeyAction>();

        HwndSource source;
        readonly Dictionary<int, HotkeyAction> ids = new Dictionary<int, HotkeyAction>();
        readonly Dictionary<int, Action> temp = new Dictionary<int, Action>();
        int nextTemp = 900;

        void Ensure()
        {
            if (source != null) return;
            var p = new HwndSourceParameters("CapturaDeLHotkeys") { Width = 0, Height = 0, WindowStyle = 0, ParentWindow = new IntPtr(-3) };
            source = new HwndSource(p);
            source.AddHook(Hook);
        }

        IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (ids.TryGetValue(id, out var a)) { handled = true; Fired?.Invoke(a); }
                else if (temp.TryGetValue(id, out var f)) { handled = true; f(); }
            }
            return IntPtr.Zero;
        }

        public void RegisterAll()
        {
            Ensure();
            UnregisterAll();
            Failed.Clear();
            foreach (HotkeyAction a in Enum.GetValues(typeof(HotkeyAction)))
            {
                var sc = HotkeyInfo.Get(a);
                if (sc == null || !HotkeyInfo.IsSafe(sc)) continue;
                int id = 1 + (int)a;
                if (Native.RegisterHotKey(source.Handle, id, sc.Mods | Native.MOD_NOREPEAT, sc.Vk)) ids[id] = a;
                else Failed.Add(a);
            }
        }

        public void UnregisterAll()
        {
            if (source == null) return;
            foreach (var id in ids.Keys.ToList()) Native.UnregisterHotKey(source.Handle, id);
            ids.Clear();
        }

        /// <summary>Teclas temporales (por ejemplo Enter mientras dura la captura con desplazamiento).</summary>
        public void RegisterTemporary(uint vk, uint mods, Action action)
        {
            Ensure();
            int id = nextTemp++;
            if (Native.RegisterHotKey(source.Handle, id, mods | Native.MOD_NOREPEAT, vk)) temp[id] = action;
        }

        public void UnregisterTemporary()
        {
            if (source == null) return;
            foreach (var id in temp.Keys.ToList()) Native.UnregisterHotKey(source.Handle, id);
            temp.Clear();
        }

        /// <summary>¿Otra app ya usa este atajo? (se prueba un instante y se suelta).</summary>
        public bool IsTakenByOtherApp(Shortcut sc)
        {
            Ensure();
            const int probe = 999;
            if (Native.RegisterHotKey(source.Handle, probe, sc.Mods | Native.MOD_NOREPEAT, sc.Vk))
            {
                Native.UnregisterHotKey(source.Handle, probe);
                return false;
            }
            return true;
        }
    }
}
