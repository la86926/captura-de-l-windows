using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CapturaDeL
{
    /// <summary>Cursores dibujados con trazos negros gruesos y borde blanco (como las marcas de recorte).</summary>
    public static class MarkCursors
    {
        static readonly Dictionary<string, Cursor> cache = new Dictionary<string, Cursor>();

        static Cursor Make(string key, Point hot, params (Point a, Point b)[] segs)
        {
            if (cache.TryGetValue(key, out var c)) return c;
            try
            {
                const int S = 32;
                const double k = 32.0 / 24.0;           // se dibuja en 24×24 y se lleva a 32×32
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.PushTransform(new ScaleTransform(k, k));
                    foreach (var (w, br) in new[] { (6.5, (Brush)Brushes.White), (3.5, (Brush)Brushes.Black) })
                    {
                        var pen = new Pen(br, w) { StartLineCap = PenLineCap.Square, EndLineCap = PenLineCap.Square };
                        foreach (var (a, b) in segs) dc.DrawLine(pen, a, b);
                    }
                    dc.Pop();
                }
                var bmp = new RenderTargetBitmap(S, S, 96, 96, PixelFormats.Pbgra32);
                bmp.Render(dv);
                var bgra = new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0);
                var px = new byte[S * S * 4];
                bgra.CopyPixels(px, S * 4, 0);
                var ms = new System.IO.MemoryStream();
                var wr = new System.IO.BinaryWriter(ms);
                wr.Write((short)0); wr.Write((short)2); wr.Write((short)1);
                wr.Write((byte)S); wr.Write((byte)S); wr.Write((byte)0); wr.Write((byte)0);
                wr.Write((short)Math.Round(hot.X * k)); wr.Write((short)Math.Round(hot.Y * k));
                int dataLen = 40 + S * S * 4 + S * 4;
                wr.Write(dataLen); wr.Write(22);
                wr.Write(40); wr.Write(S); wr.Write(S * 2); wr.Write((short)1); wr.Write((short)32);
                wr.Write(0); wr.Write(0); wr.Write(0); wr.Write(0); wr.Write(0); wr.Write(0);
                for (int row = S - 1; row >= 0; row--) wr.Write(px, row * S * 4, S * 4);
                wr.Write(new byte[S * 4]);
                wr.Flush();
                ms.Position = 0;
                c = new Cursor(ms);
            }
            catch { c = Cursors.Cross; }
            cache[key] = c;
            return c;
        }

        /// <summary>Recortar: en las esquinas la «L» de esa esquina; en los lados, la rayita de ese lado. h: "lt", "r", "b"…</summary>
        public static Cursor Crop(string h)
        {
            bool left = h.Contains('l'), top = h.Contains('t');
            if (h.Length == 2)
            {
                double cx = left ? 7 : 17, cy = top ? 7 : 17, ex = left ? 19 : 5, ey = top ? 19 : 5;
                return Make("c" + h, new Point(cx, cy), (new Point(cx, cy), new Point(ex, cy)), (new Point(cx, cy), new Point(cx, ey)));
            }
            if (h == "l" || h == "r") return Make("v", new Point(12, 12), (new Point(12, 4), new Point(12, 20)));
            return Make("h", new Point(12, 12), (new Point(4, 12), new Point(20, 12)));
        }

        /// <summary>Línea de tiempo del video: en el borde de una barra, un corchete «[» o «]» (se recorta el tiempo).</summary>
        public static Cursor Trim(bool left)
        {
            double x = left ? 9 : 15, inward = left ? 5 : -5;
            return Make(left ? "tl" : "tr", new Point(x, 12),
                (new Point(x, 4), new Point(x, 20)),
                (new Point(x, 4), new Point(x + inward, 4)),
                (new Point(x, 20), new Point(x + inward, 20)),
                (new Point(x - inward * 1.2, 12), new Point(x - inward * 0.4, 12)));
        }
    }
}
