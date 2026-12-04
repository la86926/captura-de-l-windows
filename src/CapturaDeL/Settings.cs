using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CapturaDeL
{
    /// <summary>Atajo: tecla virtual de Windows + modificadores (MOD_*).</summary>
    public class Shortcut
    {
        public uint Vk { get; set; }
        public uint Mods { get; set; }
        public Shortcut() { }
        public Shortcut(uint vk, uint mods) { Vk = vk; Mods = mods; }

        [JsonIgnore]
        public string Display
        {
            get
            {
                string s = "";
                if ((Mods & Native.MOD_CONTROL) != 0) s += "Ctrl+";
                if ((Mods & Native.MOD_ALT) != 0) s += "Alt+";
                if ((Mods & Native.MOD_SHIFT) != 0) s += "Mayús+";
                if ((Mods & Native.MOD_WIN) != 0) s += "Win+";
                return s + KeyNames.Name(Vk);
            }
        }

        public bool SameAs(Shortcut o) => o != null && o.Vk == Vk && o.Mods == Mods;
    }

    public static class KeyNames
    {
        public static string Name(uint vk)
        {
            if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
            if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
            if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
            if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60);
            switch (vk)
            {
                case 0x20: return "Espacio";
                case 0x0D: return "Enter";
                case 0x09: return "Tab";
                case 0x08: return "Retroceso";
                case 0x2E: return "Supr";
                case 0x1B: return "Esc";
                case 0x2C: return "Impr Pant";
                case 0x25: return "←";
                case 0x27: return "→";
                case 0x26: return "↑";
                case 0x28: return "↓";
                case 0x24: return "Inicio";
                case 0x23: return "Fin";
                case 0x21: return "RePág";
                case 0x22: return "AvPág";
                case 0x2D: return "Insert";
            }
            uint ch = Native.MapVirtualKey(vk, 2) & 0x7FFF;
            if (ch > 32) return ((char)ch).ToString().ToUpperInvariant();
            return "#" + vk;
        }
    }

    /// <summary>Todos los ajustes de la app. Se guardan en %APPDATA%\Captura de L\ajustes.json.</summary>
    public class AppSettings
    {
        // General
        public string SaveFolder { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        public string ImageFormat { get; set; } = "png";
        public string FilePrefix { get; set; } = "Captura de L";
        public bool PlaySound { get; set; } = true;
        public bool HideIconsWhileCapturing { get; set; } = false;
        public bool ShowTrayIcon { get; set; } = true;
        public bool StartWithWindows { get; set; } = true;
        public bool ShowTips { get; set; } = true;
        public int HistoryLimit { get; set; } = 100;

        // Después de capturar (capturas)
        public bool AfterShowOverlay { get; set; } = true;
        public bool AfterCopy { get; set; } = true;
        public bool AfterSave { get; set; } = true;
        public bool AfterAnnotate { get; set; } = true;
        public bool AfterPin { get; set; } = false;

        // Después de grabar
        public bool RecAfterOverlay { get; set; } = true;
        public bool RecAfterCopy { get; set; } = false;
        public bool RecAfterSave { get; set; } = true;
        public bool RecAfterEditor { get; set; } = true;

        // Capturas
        public bool ShowCursor { get; set; } = false;
        public bool FreezeScreen { get; set; } = true;
        public bool ShowMagnifier { get; set; } = true;
        public bool ShowCrosshair { get; set; } = true;
        public bool WindowShadow { get; set; } = true;
        public bool AdjustSelection { get; set; } = true;
        public int TimerSeconds { get; set; } = 5;

        // Acceso rápido
        public bool QaRight { get; set; } = false;
        public bool QaActiveScreen { get; set; } = true;
        public int QaSize { get; set; } = 1;              // 0 pequeño, 1 mediano, 2 grande
        public bool QaAutoClose { get; set; } = false;
        public string QaAutoCloseAction { get; set; } = "saveClose";
        public int QaAutoCloseInterval { get; set; } = 120;
        public bool QaCloseAfterDrag { get; set; } = true;
        public bool QaSaveAsk { get; set; } = false;

        // Anotar
        public bool InvertArrow { get; set; } = false;
        public bool SmoothDrawing { get; set; } = true;
        public bool RememberBackgroundTool { get; set; } = true;
        public bool ObjectShadow { get; set; } = true;
        public bool AutoExpandCanvas { get; set; } = false;
        public bool EditorOnTop { get; set; } = false;
        public bool ShowColorNames { get; set; } = true;
        public bool EditorSidebar { get; set; } = true;
        public bool EditorLayers { get; set; } = false;
        public List<string> CustomColors { get; set; } = new List<string>();
        public bool SmartGuides { get; set; } = true;
        public List<FavoriteData> Favorites { get; set; } = new List<FavoriteData>();
        /// <summary>Orden de las herramientas en la barra de arriba (se cambia arrastrándolas).</summary>
        public List<string> ToolOrder { get; set; }
        public Dictionary<string, JsonElement> EditorLast { get; set; } = new Dictionary<string, JsonElement>();

        // Grabación
        public int RecordFps { get; set; } = 30;
        public bool RecordSystemAudio { get; set; } = false;
        public bool RecordMic { get; set; } = false;
        public bool RecordClicks { get; set; } = true;
        public bool RecordKeys { get; set; } = false;
        public bool RecordWebcam { get; set; } = false;
        public bool RecordCountdown { get; set; } = true;
        /// <summary>Anotaciones del video: cómo entran y salen (None, Fade, Rise) y cuánto tarda (s).</summary>
        public string VideoMarkAnim { get; set; } = "Fade";
        /// <summary>Efecto de entrada y de salida de las anotaciones del video (por separado).</summary>
        public string VideoMarkAnimIn { get; set; } = "Fade";
        public string VideoMarkAnimOut { get; set; } = "Fade";
        public double VideoMarkFade { get; set; } = 0.4;
        /// <summary>Salida de las anotaciones del video (en el zoom: lo que tarda en alejarse).</summary>
        public double VideoMarkFadeOut { get; set; } = -1;
        /// <summary>Imán de la línea de tiempo del video: los trozos quedan pegados.</summary>
        public bool VideoMagnet { get; set; } = true;
        public int GifFps { get; set; } = 15;
        public int GifMaxWidth { get; set; } = 1000;

        // Atajos
        public Dictionary<string, Shortcut> Hotkeys { get; set; } = new Dictionary<string, Shortcut>();
        public List<string> HotkeysCleared { get; set; } = new List<string>();
        public Dictionary<string, EditorKey> EditorKeys { get; set; } = new Dictionary<string, EditorKey>();
        public List<string> EditorKeysCleared { get; set; } = new List<string>();
        public Shortcut LocalPin { get; set; } = null;

        // Fondos de pantalla del usuario
        public List<string> UserWallpapers { get; set; } = new List<string>();

        public bool Onboarded { get; set; } = false;
        public string LastArea { get; set; } = "";
    }

    public static class Settings
    {
        public static AppSettings Current { get; private set; } = new AppSettings();
        public static event Action Changed;

        public static string Folder
        {
            get
            {
                string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Captura de L");
                Directory.CreateDirectory(p);
                return p;
            }
        }

        static string FilePath => Path.Combine(Folder, "ajustes.json");

        static readonly JsonSerializerOptions Opts = new JsonSerializerOptions { WriteIndented = true };

        public static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Opts);
                    if (s != null) Current = s;
                }
            }
            catch { Current = new AppSettings(); }
            if (string.IsNullOrWhiteSpace(Current.SaveFolder) || !Directory.Exists(Current.SaveFolder))
                Current.SaveFolder = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        }

        public static void Save()
        {
            try
            {
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(Current, Opts));
                File.Copy(tmp, FilePath, true);
                File.Delete(tmp);
            }
            catch { }
            Changed?.Invoke();
        }

        /// <summary>Solo para las pruebas: usar otra carpeta de ajustes.</summary>
        public static void ResetForTests() { Current = new AppSettings(); }
    }
}
