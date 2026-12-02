using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CapturaDeL
{
    /// <summary>Sellos: marcas que se ponen con un clic (✓, ✗, ?, !, ★, ⚠, ♥, bandera) del color elegido, y emojis.</summary>
    public static class Stamps
    {
        /// <summary>Marcas que toman el color elegido (los mismos nombres que en Mac).</summary>
        public static readonly string[] Symbols = { "checkmark", "xmark", "questionmark", "exclamationmark",
                                                    "star.fill", "exclamationmark.triangle.fill", "heart.fill", "flag.fill" };
        /// <summary>Emojis (con sus propios colores; dibujos de Twemoji).</summary>
        public static readonly string[] Emojis = { "✅", "❌", "⚠️", "👍", "👎", "😀", "🤔", "🔥", "💡", "⭐", "🎉", "❤️" };
        static readonly Dictionary<string, string> EmojiFiles = new Dictionary<string, string>
        {
            ["✅"] = "2705", ["❌"] = "274c", ["⚠️"] = "26a0", ["👍"] = "1f44d", ["👎"] = "1f44e", ["😀"] = "1f600",
            ["🤔"] = "1f914", ["🔥"] = "1f525", ["💡"] = "1f4a1", ["⭐"] = "2b50", ["🎉"] = "1f389", ["❤️"] = "2764",
        };
        static readonly Dictionary<string, string> SymbolIcons = new Dictionary<string, string>
        {
            ["checkmark"] = "stCheck", ["xmark"] = "stX", ["questionmark"] = "stQuestion", ["exclamationmark"] = "stExclaim",
            ["star.fill"] = "stStar", ["exclamationmark.triangle.fill"] = "stWarning", ["heart.fill"] = "heartFill", ["flag.fill"] = "stFlag",
        };

        public static IEnumerable<string> All => Symbols.Concat(Emojis);
        public static bool IsSymbol(string g) => Symbols.Contains(g);

        /// <summary>Lado del cuadro del sello (en la imagen).</summary>
        public static double Side(Annotation a) => Math.Max(8, a.FontSize * 1.15);

        public static Rect Bounds(Annotation a)
        {
            double s = Side(a);
            return new Rect(a.Start.X - s / 2, a.Start.Y - s / 2, s, s);
        }

        static readonly Dictionary<string, BitmapImage> images = new Dictionary<string, BitmapImage>();

        static BitmapImage Emoji(string g)
        {
            if (!EmojiFiles.TryGetValue(g, out var code)) return null;
            if (images.TryGetValue(code, out var img)) return img;
            try
            {
                string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Emoji", code + ".png");
                img = new BitmapImage();
                img.BeginInit();
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.UriSource = new Uri(path);
                img.EndInit();
                img.Freeze();
            }
            catch { img = null; }
            images[code] = img;
            return img;
        }

        /// <summary>Dibuja un sello dentro de un cuadro (el del elemento o el de un botón).</summary>
        public static void Draw(DrawingContext dc, string g, Rect box, Color color)
        {
            if (SymbolIcons.TryGetValue(g, out var icon))
            {
                // El ícono de 24×24 escalado al cuadro, con trazos gruesos.
                double k = Math.Min(box.Width, box.Height) / 24;
                dc.PushTransform(new MatrixTransform(k, 0, 0, k, box.X + (box.Width - 24 * k) / 2, box.Y + (box.Height - 24 * k) / 2));
                var brush = new SolidColorBrush(color);
                var pen = new Pen(brush, 2.9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                foreach (var (geo, filled) in Icons.Parts(icon))
                    if (filled) dc.DrawGeometry(brush, null, geo); else dc.DrawGeometry(null, pen, geo);
                dc.Pop();
                return;
            }
            var img = Emoji(g);
            if (img != null) dc.DrawImage(img, box);
        }

        public static void Draw(DrawingContext dc, Annotation a) => Draw(dc, a.Text, Bounds(a), a.Color);

        /// <summary>Imagen pequeña de un sello para los botones.</summary>
        public static ImageSource Preview(string g, Color color, double size = 18)
        {
            var dg = new DrawingGroup();
            using (var dc = dg.Open())
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, size, size));
                Draw(dc, g, new Rect(0, 0, size, size), color);
            }
            dg.Freeze();
            var di = new DrawingImage(dg);
            di.Freeze();
            return di;
        }
    }
}
