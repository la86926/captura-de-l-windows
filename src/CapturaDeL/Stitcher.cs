using System;
using System.Collections.Generic;

namespace CapturaDeL
{
    /// <summary>
    /// Une capturas sucesivas de un área que se desplaza en una sola imagen larga.
    /// Cada fotograma se ubica respecto del último que se ubicó con certeza (hacia abajo o hacia arriba).
    /// Si no se puede ubicar, se descarta (nunca se pega la pantalla entera de nuevo).
    /// La imagen final termina donde está la vista ahora: si retrocedes al final, se recorta ahí.
    /// Trabaja con píxeles BGRA (4 bytes por píxel).
    /// </summary>
    public sealed class Stitcher
    {
        byte[] first; int W, H;
        uint[] prevSig = Array.Empty<uint>(), firstSig = Array.Empty<uint>();
        int lo, hi;
        bool fixedFound;
        readonly List<(int y, byte[] rows, int count)> slices = new List<(int, byte[], int)>();
        int contentHeight;
        int contentTop;          // < 0 si se subió por encima del inicio
        int offset;
        byte[] footer; int footerRows;
        public int Still { get; private set; }
        public int Misses { get; private set; }
        public int MaxHeight = 40000;

        int Region => hi - lo;
        int Bottom => Math.Max(Math.Min(Region, contentHeight), Math.Min(contentHeight, offset + Region));

        /// <summary>Alto de la imagen final (cabecera + contenido + pie).</summary>
        public int Height => first == null ? 0 : lo + (Bottom - contentTop) + (H - hi);
        public int Width => W;

        static byte[] Rows(byte[] px, int w, int y0, int count)
        {
            var o = new byte[w * 4 * count];
            Buffer.BlockCopy(px, y0 * w * 4, o, 0, o.Length);
            return o;
        }

        public int Add(byte[] px, int w, int h)
        {
            var sig = Signatures(px, w, h);
            if (first == null)
            {
                first = px; W = w; H = h;
                prevSig = sig; firstSig = sig;
                lo = 0; hi = h;
                contentHeight = h;
                contentTop = 0;
                slices.Clear();
                slices.Add((0, Rows(px, w, 0, h), h));
                return Height;
            }
            if (w != W || h != H || sig.Length != prevSig.Length) return Height;
            if (Same(sig, prevSig)) { Still++; return Height; }
            Still = 0;

            // Primer movimiento: cabecera y pie fijos (filas que no cambian respecto del primer fotograma).
            if (!fixedFound)
            {
                int top = 0;
                while (top < H / 3 && sig[top] == firstSig[top]) top++;
                int bot = 0;
                while (bot < H / 3 && sig[H - 1 - bot] == firstSig[H - 1 - bot]) bot++;
                if (H - top - bot < 40) { top = 0; bot = 0; }
                lo = top; hi = H - bot;
                fixedFound = true;
                slices.Clear();
                slices.Add((0, Rows(first, W, lo, hi - lo), hi - lo));
                contentHeight = hi - lo;
                contentTop = 0;
                offset = 0;
                prevSig = firstSig;
            }

            int M = Region;
            if (M <= 24) return Height;
            // Desplazamiento: nuevo[r] == anterior[r + dy]  (dy > 0: bajaste; dy < 0: subiste).
            int bestDy = 0; double bestScore = -1;
            int limit = M - 16;
            for (int d = 0; d <= limit; d++)
            {
                for (int k = 0; k < (d == 0 ? 1 : 2); k++)
                {
                    int dy = k == 0 ? d : -d;
                    int match = 0, total = 0;
                    for (int r = lo; r < hi; r += 2)
                    {
                        int q = r + dy;
                        if (q < lo || q >= hi) continue;
                        uint a = sig[r], b = prevSig[q];
                        if (a != 0 || b != 0)
                        {
                            total++;
                            if (a == b) match++;
                        }
                    }
                    if (total >= 10)
                    {
                        double score = (double)match / total;
                        if (score > bestScore + 0.0001) { bestScore = score; bestDy = dy; }
                    }
                }
                if (bestScore >= 0.995) break;
            }

            if (bestScore < 0.82) { Misses++; return Height; }   // no se pudo ubicar: se descarta
            Misses = 0;
            if (bestDy == 0) return Height;

            offset += bestDy;
            int viewBottom = offset + M;
            if (viewBottom > contentHeight)
            {
                int n = Math.Min(M, viewBottom - contentHeight);
                if (contentHeight - contentTop + n <= MaxHeight)
                {
                    slices.Add((contentHeight, Rows(px, W, hi - n, n), n));
                    contentHeight += n;
                }
            }
            if (offset < contentTop)
            {
                // Hacia arriba: lo nuevo aparece arriba y se agrega antes de lo que ya había.
                int n = Math.Min(M, contentTop - offset);
                if (contentHeight - contentTop + n <= MaxHeight)
                {
                    slices.Add((contentTop - n, Rows(px, W, lo, n), n));
                    contentTop -= n;
                }
            }
            if (hi < H) { footer = Rows(px, W, hi, H - hi); footerRows = H - hi; }
            prevSig = sig;
            return Height;
        }

        static bool Same(uint[] a, uint[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>Imagen final en BGRA.</summary>
        public byte[] Compose(out int width, out int height)
        {
            width = W; height = 0;
            if (first == null) return null;
            int B = Bottom;
            int foot = H - hi;
            int span = B - contentTop;
            height = lo + span + foot;
            var o = new byte[W * 4 * height];
            int stride = W * 4;
            if (lo > 0) Buffer.BlockCopy(first, 0, o, 0, lo * stride);
            foreach (var (y, rows, count) in slices)
            {
                if (y >= B) continue;
                int n = Math.Min(count, B - y);
                Buffer.BlockCopy(rows, 0, o, (lo + y - contentTop) * stride, n * stride);
            }
            if (foot > 0)
            {
                if (footer != null && footerRows == foot) Buffer.BlockCopy(footer, 0, o, (lo + span) * stride, foot * stride);
                else Buffer.BlockCopy(first, hi * stride, o, (lo + span) * stride, foot * stride);
            }
            return o;
        }

        /// <summary>Firma por fila (0 = fila uniforme, que no se usa para comparar).</summary>
        public static uint[] Signatures(byte[] px, int w, int h)
        {
            var o = new uint[h];
            int cols = Math.Min(w, 256);
            for (int y = 0; y < h; y++)
            {
                uint hash = 2166136261;
                int mn = 255, mx = 0;
                int row = y * w * 4;
                for (int c = 0; c < cols; c++)
                {
                    int x = cols == w ? c : (int)((long)c * w / cols);
                    int i = row + x * 4;
                    int lum = ((px[i + 2] + px[i + 1] * 2 + px[i]) / 4) >> 3;
                    if (lum < mn) mn = lum;
                    if (lum > mx) mx = lum;
                    hash = (hash ^ (uint)lum) * 16777619;
                }
                o[y] = mx - mn <= 1 ? 0 : (hash | 1);
            }
            return o;
        }
    }
}
