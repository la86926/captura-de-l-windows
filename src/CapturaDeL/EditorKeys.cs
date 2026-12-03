using System;
using System.Linq;
using System.Windows.Input;

namespace CapturaDeL
{
    /// <summary>Tecla sola para una herramienta del editor (código de tecla virtual + texto que se muestra).</summary>
    public class EditorKey
    {
        public uint Vk { get; set; }
        public string Label { get; set; }
        public EditorKey() { }
        public EditorKey(uint vk, string label) { Vk = vk; Label = label; }
    }

    public enum EditorKeyAction
    {
        IncreaseSize, DecreaseSize, Background, Favorites, Move, Crop, Draw, Highlighter, Line, Text, Arrow,
        Counter, Ellipse, Polygon, Star, Redaction, Spotlight, Magnifier, Rect, Stamp, Formula, TextGrab, Eyedropper,
    }

    /// <summary>Atajos de una sola tecla dentro de la ventana de anotaciones.</summary>
    public static class EditorKeys
    {
        public static string Title(EditorKeyAction a) => a switch
        {
            EditorKeyAction.IncreaseSize => "Aumentar el tamaño de la herramienta",
            EditorKeyAction.DecreaseSize => "Reducir el tamaño de la herramienta",
            EditorKeyAction.Background => "Herramienta de fondo",
            EditorKeyAction.Favorites => "Favoritos",
            EditorKeyAction.Move => "Mover (seleccionar)",
            EditorKeyAction.Crop => "Recortar y redimensionar",
            EditorKeyAction.Draw => "Dibujar (lápiz)",
            EditorKeyAction.Highlighter => "Resaltador",
            EditorKeyAction.Line => "Línea",
            EditorKeyAction.Text => "Texto",
            EditorKeyAction.Arrow => "Flecha",
            EditorKeyAction.Counter => "Números",
            EditorKeyAction.Ellipse => "Elipse",
            EditorKeyAction.Polygon => "Polígono",
            EditorKeyAction.Star => "Estrella",
            EditorKeyAction.Redaction => "Ocultar (pixelar)",
            EditorKeyAction.Spotlight => "Foco",
            EditorKeyAction.Magnifier => "Lupa",
            EditorKeyAction.Rect => "Rectángulo",
            EditorKeyAction.Stamp => "Sellos",
            EditorKeyAction.Formula => "Fórmula (LaTeX)",
            EditorKeyAction.TextGrab => "Copiar texto de la captura",
            EditorKeyAction.Eyedropper => "Cuentagotas",
            _ => a.ToString(),
        };

        public static string Icon(EditorKeyAction a) => a switch
        {
            EditorKeyAction.IncreaseSize => "plus",
            EditorKeyAction.DecreaseSize => "minus",
            EditorKeyAction.Background => "background",
            EditorKeyAction.Favorites => "heart",
            EditorKeyAction.Crop => "crop",
            EditorKeyAction.Eyedropper => "eyedropper",
            _ => ToolOf(a).HasValue ? ToolInfo.Icon(ToolOf(a).Value) : "more",
        };

        public static Tool? ToolOf(EditorKeyAction a) => a switch
        {
            EditorKeyAction.Move => Tool.Select,
            EditorKeyAction.Draw => Tool.Pencil,
            EditorKeyAction.Highlighter => Tool.Highlighter,
            EditorKeyAction.Line => Tool.Line,
            EditorKeyAction.Text => Tool.Text,
            EditorKeyAction.Arrow => Tool.Arrow,
            EditorKeyAction.Counter => Tool.Counter,
            EditorKeyAction.Ellipse => Tool.Ellipse,
            EditorKeyAction.Polygon => Tool.Polygon,
            EditorKeyAction.Star => Tool.Star,
            EditorKeyAction.Redaction => Tool.Pixelate,
            EditorKeyAction.Spotlight => Tool.Spotlight,
            EditorKeyAction.Magnifier => Tool.Magnifier,
            EditorKeyAction.Rect => Tool.Rect,
            EditorKeyAction.Stamp => Tool.Stamp,
            EditorKeyAction.Formula => Tool.Formula,
            EditorKeyAction.TextGrab => Tool.TextGrab,
            EditorKeyAction.Eyedropper => Tool.Eyedropper,
            _ => null,
        };

        public static EditorKeyAction? ForTool(Tool t)
        {
            foreach (EditorKeyAction a in Enum.GetValues(typeof(EditorKeyAction)))
                if (ToolOf(a) == t) return a;
            return null;
        }

        /// <summary>Tecla de un carácter en la distribución del teclado actual (por ejemplo ¿ en español).</summary>
        static EditorKey FromChar(char c, uint fallbackVk, string fallbackLabel)
        {
            short r = Native.VkKeyScan(c);
            if (r != -1 && (r & 0xFF) != 0xFF) return new EditorKey((uint)(r & 0xFF), c.ToString());
            return new EditorKey(fallbackVk, fallbackLabel);
        }

        public static EditorKey Default(EditorKeyAction a) => a switch
        {
            EditorKeyAction.IncreaseSize => FromChar('¿', 0xBB, "+"),
            EditorKeyAction.DecreaseSize => FromChar('\'', 0xBD, "-"),
            EditorKeyAction.Background => new EditorKey('B', "B"),
            EditorKeyAction.Favorites => new EditorKey('F', "F"),
            EditorKeyAction.Move => new EditorKey('V', "V"),
            EditorKeyAction.Crop => new EditorKey('K', "K"),
            EditorKeyAction.Draw => new EditorKey('D', "D"),
            EditorKeyAction.Highlighter => new EditorKey('M', "M"),
            EditorKeyAction.Line => new EditorKey('L', "L"),
            EditorKeyAction.Text => new EditorKey('T', "T"),
            EditorKeyAction.Arrow => new EditorKey('A', "A"),
            EditorKeyAction.Counter => new EditorKey('C', "C"),
            EditorKeyAction.Ellipse => new EditorKey('E', "E"),
            EditorKeyAction.Polygon => new EditorKey('G', "G"),
            EditorKeyAction.Star => new EditorKey('J', "J"),
            EditorKeyAction.Redaction => new EditorKey('O', "O"),
            EditorKeyAction.Spotlight => new EditorKey('H', "H"),
            EditorKeyAction.Magnifier => new EditorKey('Z', "Z"),
            EditorKeyAction.Rect => new EditorKey('R', "R"),
            EditorKeyAction.Stamp => new EditorKey('S', "S"),
            EditorKeyAction.Formula => new EditorKey('X', "X"),
            EditorKeyAction.TextGrab => new EditorKey('I', "I"),
            EditorKeyAction.Eyedropper => new EditorKey('U', "U"),   // la P no se usa
            _ => null,
        };

        public static EditorKey Get(EditorKeyAction a)
        {
            var s = Settings.Current;
            string k = a.ToString();
            if (s.EditorKeysCleared.Contains(k)) return null;
            if (s.EditorKeys.TryGetValue(k, out var v) && v != null) return v;
            var d = Default(a);
            // Si otra acción ya usa esa tecla (elegida por el usuario), la de fábrica no cuenta.
            if (d != null && s.EditorKeys.Any(kv => kv.Key != k && kv.Value != null && kv.Value.Vk == d.Vk)) return null;
            return d;
        }

        public static void Set(EditorKeyAction a, EditorKey key)
        {
            var s = Settings.Current;
            string k = a.ToString();
            s.EditorKeys.Remove(k);
            s.EditorKeysCleared.Remove(k);
            if (key == null) s.EditorKeysCleared.Add(k);
            else
            {
                // Una tecla, una sola acción.
                foreach (EditorKeyAction o in Enum.GetValues(typeof(EditorKeyAction)))
                {
                    if (o == a) continue;
                    var ok = Get(o);
                    if (ok != null && ok.Vk == key.Vk)
                    {
                        s.EditorKeys.Remove(o.ToString());
                        if (!s.EditorKeysCleared.Contains(o.ToString())) s.EditorKeysCleared.Add(o.ToString());
                    }
                }
                s.EditorKeys[k] = key;
            }
            Settings.Save();
        }

        public static void ResetAll()
        {
            Settings.Current.EditorKeys.Clear();
            Settings.Current.EditorKeysCleared.Clear();
            Settings.Save();
        }

        /// <summary>¿Qué acción corresponde a esta tecla? (sin Ctrl/Alt/Win; la P nunca cuenta).</summary>
        public static EditorKeyAction? ActionFor(Key key, ModifierKeys mods)
        {
            if ((mods & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0) return null;
            uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);
            if (vk == 'P' || vk == 0) return null;
            foreach (EditorKeyAction a in Enum.GetValues(typeof(EditorKeyAction)))
            {
                var k = Get(a);
                if (k != null && k.Vk == vk) return a;
            }
            return null;
        }

        public static string Tip(string title, EditorKeyAction? a)
        {
            if (a == null) return title;
            var k = Get(a.Value);
            return k == null || string.IsNullOrEmpty(k.Label) ? title : $"{title} ({k.Label})";
        }
    }
}
