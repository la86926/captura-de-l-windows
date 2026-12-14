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
        // Columnas que de verdad se desplazan (sin barras laterales fijas); en la muestra de 256 columnas.
        int bandLo, bandHi = -1;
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
            var sig = Signatures(px, w, h, bandLo, bandHi);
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

            // Primer movimiento: columnas que se desplazan (sin barras laterales fijas), luego cabecera y pie fijos.
            if (!fixedFound)
            {
                var band = MovingBand(first, px, W, H);
                if (band.lo >= 0)
                {
                    bandLo = band.lo; bandHi = band.hi;
                    sig = Signatures(px, w, h, bandLo, bandHi);
                    firstSig = Signatures(first, W, H, bandLo, bandHi);
                    if (Same(sig, firstSig)) { Still++; return Height; }
                }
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
            // Filas que se repiten mucho (las líneas de una tabla u hoja de cálculo, como en Excel) valen poco al comparar:
            // casi todas coinciden con cualquier desplazamiento y confundirían el cálculo.
            var freq = new Dictionary<uint, int>();
            for (int r = lo; r < hi; r++) if (prevSig[r] != 0) { freq.TryGetValue(prevSig[r], out int c); freq[prevSig[r]] = c + 1; }
            int common = Math.Max(3, M / 40);
            var weight = new double[H];
            for (int r = 0; r < H; r++) weight[r] = 1;
            for (int r = lo; r < hi; r++) if (prevSig[r] != 0 && freq[prevSig[r]] > common) weight[r] = 0.15;
            // Desplazamiento: nuevo[r] == anterior[r + dy]  (dy > 0: bajaste; dy < 0: subiste).
            int bestDy = 0; double bestScore = -1;
            int limit = M - 16;
            for (int d = 0; d <= limit; d++)
            {
                for (int k = 0; k < (d == 0 ? 1 : 2); k++)
                {
                    int dy = k == 0 ? d : -d;
                    double match = 0, wtotal = 0; int total = 0;
                    for (int r = lo; r < hi; r += 2)
                    {
                        int q = r + dy;
                        if (q < lo || q >= hi) continue;
                        uint a = sig[r], b = prevSig[q];
                        if (a != 0 || b != 0)
                        {
                            total++;
                            wtotal += weight[q];
                            if (a == b) match += weight[q];
                        }
                    }
                    if (total >= 10 && wtotal > 0)
                    {
                        double score = match / wtotal;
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

        /// <summary>
        /// Columnas (en píxeles) que quedan en la imagen final: la zona que se desplaza más los márgenes lisos
        /// que la rodean; las barras laterales fijas quedan fuera (se repetirían en cada tramo).
        /// </summary>
        (int x0, int x1) KeptColumns()
        {
            if (bandHi <= bandLo || first == null) return (0, W);
            int cols = Math.Min(W, 256);
            int x0 = (int)((long)bandLo * W / cols), x1 = (int)Math.Min(W, (long)bandHi * W / cols + 1);
            bool Uniform(int x)
            {
                int mn = 255, mx = 0;
                for (int y = lo; y < hi; y += 2) { int v = Lum(first, (y * W + x) * 4); if (v < mn) mn = v; if (v > mx) mx = v; if (mx - mn > 6) return false; }
                return true;
            }
            while (x0 > 0 && Uniform(x0 - 1)) x0--;
            while (x1 < W && Uniform(x1)) x1++;
            return (x0, x1);
        }

        /// <summary>Imagen final en BGRA.</summary>
        public byte[] Compose(out int width, out int height)
        {
            var full = ComposeFull(out width, out height);
            if (full == null) return null;
            var (x0, x1) = KeptColumns();
            if (x0 == 0 && x1 == width) return full;
            int nw = x1 - x0;
            var o = new byte[nw * 4 * height];
            for (int y = 0; y < height; y++) Buffer.BlockCopy(full, (y * width + x0) * 4, o, y * nw * 4, nw * 4);
            width = nw;
            return o;
        }

        /// <summary>Vista previa achicada (BGRA) de cómo va quedando la imagen, de `targetWidth` píxeles de ancho.
        /// Se arma fila por fila desde los trozos, sin armar la imagen grande.</summary>
        public byte[] ComposePreview(int targetWidth, out int width, out int height, out bool upward)
        {
            width = 0; height = 0; upward = contentTop < 0;
            if (first == null) return null;
            int B = Bottom, foot = H - hi, span = B - contentTop;
            int fullH = lo + span + foot;
            var (x0, x1) = KeptColumns();
            int srcW = x1 - x0;
            if (srcW <= 0 || fullH <= 0) return null;
            double k = Math.Min(1.0, (double)targetWidth / srcW);
            width = Math.Max(1, (int)(srcW * k));
            height = Math.Max(1, (int)(fullH * k));
            var o = new byte[width * height * 4];
            int stride = W * 4;
            var cols = new int[width];
            for (int x = 0; x < width; x++) cols[x] = Math.Min(W - 1, x0 + (int)(x / k)) * 4;
            for (int y = 0; y < height; y++)
            {
                int sy = Math.Min(fullH - 1, (int)(y / k));
                byte[] src = null; int off = 0;
                if (sy < lo) { src = first; off = sy * stride; }
                else if (sy >= lo + span)
                {
                    int fy = sy - lo - span;
                    if (footer != null && footerRows == foot) { src = footer; off = fy * stride; } else { src = first; off = (hi + fy) * stride; }
                }
                else
                {
                    int cy = sy - lo + contentTop;      // fila dentro del contenido
                    for (int i = slices.Count - 1; i >= 0; i--)
                    {
                        var (sy0, rows, count) = slices[i];
                        if (cy >= sy0 && cy < sy0 + count) { src = rows; off = (cy - sy0) * stride; break; }
                    }
                }
                if (src == null) continue;
                int dst = y * width * 4;
                for (int x = 0; x < width; x++) Buffer.BlockCopy(src, off + cols[x], o, dst + x * 4, 4);
            }
            return o;
        }

        byte[] ComposeFull(out int width, out int height)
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

        static int Lum(byte[] px, int i) => (px[i + 2] + px[i + 1] * 2 + px[i]) / 4;

        /// <summary>
        /// Columnas que cambian entre dos fotogramas (el contenido que se desplaza), en la muestra de 256 columnas.
        /// Se toma el tramo más ancho (con pequeños huecos). (-1, -1) si es casi todo el ancho o no hay tramo claro.
        /// </summary>
        static (int lo, int hi) MovingBand(byte[] a, byte[] b, int w, int h)
        {
            int cols = Math.Min(w, 256);
            var changed = new bool[cols];
            for (int c = 0; c < cols; c++)
            {
                int x = cols == w ? c : (int)((long)c * w / cols);
                for (int y = 0; y < h; y += 3)
                {
                    int i = (y * w + x) * 4;
                    if (Math.Abs(Lum(a, i) - Lum(b, i)) > 6) { changed[c] = true; break; }
                }
            }
            int bestLo = -1, bestHi = -1, gapMax = Math.Max(3, cols / 40);
            var spans = new List<(int lo, int hi)>();
            int c0 = 0;
            while (c0 < cols)
            {
                if (!changed[c0]) { c0++; continue; }
                int c1 = c0, gap = 0, last = c0;
                while (c1 < cols && gap <= gapMax) { if (changed[c1]) { last = c1; gap = 0; } else gap++; c1++; }
                spans.Add((c0, last + 1));
                if (last + 1 - c0 > bestHi - bestLo) { bestLo = c0; bestHi = last + 1; }
                c0 = last + 1;
            }
            if (bestLo < 0) return (-1, -1);
            // En una hoja de cálculo (Excel) las celdas vacías no cambian al bajar de fila en fila: los tramos que sí
            // cambian (números de fila, texto) quedan separados por huecos. Huecos de menos de 1/5 del ancho se unen.
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (var sp in spans)
                {
                    if (sp.hi <= bestLo && bestLo - sp.hi < cols / 5) { bestLo = sp.lo; grew = true; }
                    else if (sp.lo >= bestHi && sp.lo - bestHi < cols / 5) { bestHi = sp.hi; grew = true; }
                }
            }
            // Una franja quieta muy ancha en un borde es contenido vacío (no una barra lateral): se queda.
            if (bestLo >= cols * 0.35) bestLo = 0;
            if (cols - bestHi >= cols * 0.35) bestHi = cols;
            if (bestHi - bestLo < Math.Max(8, cols / 16) || bestHi - bestLo >= cols * 0.95) return (-1, -1);
            return (bestLo, bestHi);
        }

        /// <summary>Firma por fila (0 = fila uniforme, que no se usa para comparar). Solo las columnas lo..hi (de 256) si se indican.</summary>
        public static uint[] Signatures(byte[] px, int w, int h, int lo = 0, int hi = -1)
        {
            var o = new uint[h];
            int cols = Math.Min(w, 256);
            int c0 = hi > lo && lo >= 0 ? lo : 0, c1 = hi > lo && lo >= 0 ? Math.Min(hi, cols) : cols;
            for (int y = 0; y < h; y++)
            {
                uint hash = 2166136261;
                int mn = 255, mx = 0;
                int row = y * w * 4;
                for (int c = c0; c < c1; c++)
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
