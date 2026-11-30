using System;
using System.Collections.Specialized;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SD = System.Drawing;
using SDI = System.Drawing.Imaging;

namespace CapturaDeL
{
    /// <summary>Utilidades de imagen (conversión, recorte, pixelado, desenfoque, portapapeles, archivos).</summary>
    public static class Imaging
    {
        public static BitmapSource FromGdi(SD.Bitmap bmp)
        {
            var rect = new SD.Rectangle(0, 0, bmp.Width, bmp.Height);
            var data = bmp.LockBits(rect, SDI.ImageLockMode.ReadOnly, SDI.PixelFormat.Format32bppArgb);
            try
            {
                var src = BitmapSource.Create(bmp.Width, bmp.Height, 96, 96, PixelFormats.Bgra32, null, data.Scan0, data.Stride * bmp.Height, data.Stride);
                src.Freeze();
                return src;
            }
            finally { bmp.UnlockBits(data); }
        }

        public static SD.Bitmap ToGdi(BitmapSource src)
        {
            var s = ToBgra(src);
            int w = s.PixelWidth, h = s.PixelHeight, stride = w * 4;
            var px = new byte[stride * h];
            s.CopyPixels(px, stride, 0);
            var bmp = new SD.Bitmap(w, h, SDI.PixelFormat.Format32bppArgb);
            var data = bmp.LockBits(new SD.Rectangle(0, 0, w, h), SDI.ImageLockMode.WriteOnly, SDI.PixelFormat.Format32bppArgb);
            for (int y = 0; y < h; y++) Marshal.Copy(px, y * stride, data.Scan0 + y * data.Stride, stride);
            bmp.UnlockBits(data);
            return bmp;
        }

        public static BitmapSource ToBgra(BitmapSource src)
        {
            if (src.Format == PixelFormats.Bgra32 && Math.Abs(src.DpiX - 96) < 0.01) return src;
            var conv = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
            int w = conv.PixelWidth, h = conv.PixelHeight;
            var px = new byte[w * h * 4];
            conv.CopyPixels(px, w * 4, 0);
            return FromPixels(px, w, h);
        }

        public static byte[] Pixels(BitmapSource src)
        {
            var s = ToBgra(src);
            var px = new byte[s.PixelWidth * s.PixelHeight * 4];
            s.CopyPixels(px, s.PixelWidth * 4, 0);
            return px;
        }

        public static BitmapSource FromPixels(byte[] px, int w, int h)
        {
            var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
            b.Freeze();
            return b;
        }

        public static BitmapSource Crop(BitmapSource src, Int32Rect r)
        {
            r = Clamp(r, src.PixelWidth, src.PixelHeight);
            if (r.Width <= 0 || r.Height <= 0) return src;
            var c = new CroppedBitmap(src, r);
            c.Freeze();
            return ToBgra(c);
        }

        public static Int32Rect Clamp(Int32Rect r, int w, int h)
        {
            int x0 = Math.Max(0, r.X), y0 = Math.Max(0, r.Y);
            int x1 = Math.Min(w, r.X + r.Width), y1 = Math.Min(h, r.Y + r.Height);
            return new Int32Rect(x0, y0, Math.Max(0, x1 - x0), Math.Max(0, y1 - y0));
        }

        public static BitmapSource Scale(BitmapSource src, double sx, double sy)
        {
            var t = new TransformedBitmap(src, new ScaleTransform(sx, sy));
            t.Freeze();
            return ToBgra(t);
        }

        public static BitmapSource Resize(BitmapSource src, int w, int h)
        {
            var dv = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.HighQuality);
            using (var dc = dv.RenderOpen()) dc.DrawImage(src, new Rect(0, 0, w, h));
            return Render(dv, w, h);
        }

        public static BitmapSource Transform(BitmapSource src, Transform t)
        {
            var tb = new TransformedBitmap(src, t);
            tb.Freeze();
            return ToBgra(tb);
        }

        public static BitmapSource Render(Visual v, int w, int h)
        {
            var rtb = new RenderTargetBitmap(Math.Max(1, w), Math.Max(1, h), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(v);
            rtb.Freeze();
            return ToBgra(rtb);
        }

        // ---------- Ocultar: pixelar y desenfocar ----------

        public static BitmapSource Pixelate(BitmapSource src, Int32Rect r, int block)
        {
            r = Clamp(r, src.PixelWidth, src.PixelHeight);
            var piece = Pixels(Crop(src, r));
            int w = r.Width, h = r.Height;
            block = Math.Max(2, block);
            for (int by = 0; by < h; by += block)
                for (int bx = 0; bx < w; bx += block)
                {
                    int ex = Math.Min(w, bx + block), ey = Math.Min(h, by + block);
                    long sb = 0, sg = 0, sr = 0, sa = 0; int n = 0;
                    for (int y = by; y < ey; y++)
                        for (int x = bx; x < ex; x++)
                        {
                            int i = (y * w + x) * 4;
                            sb += piece[i]; sg += piece[i + 1]; sr += piece[i + 2]; sa += piece[i + 3]; n++;
                        }
                    if (n == 0) continue;
                    byte b = (byte)(sb / n), g = (byte)(sg / n), rr = (byte)(sr / n), a = (byte)(sa / n);
                    for (int y = by; y < ey; y++)
                        for (int x = bx; x < ex; x++)
                        {
                            int i = (y * w + x) * 4;
                            piece[i] = b; piece[i + 1] = g; piece[i + 2] = rr; piece[i + 3] = a;
                        }
                }
            return FromPixels(piece, w, h);
        }

        /// <summary>Desenfoque (tres pasadas de caja ≈ gaussiano).</summary>
        public static BitmapSource Blur(BitmapSource src, int radius)
        {
            var s = ToBgra(src);
            int w = s.PixelWidth, h = s.PixelHeight;
            var a = Pixels(s);
            var b = new byte[a.Length];
            radius = Math.Max(1, radius);
            for (int pass = 0; pass < 3; pass++)
            {
                BoxH(a, b, w, h, radius);
                BoxV(b, a, w, h, radius);
            }
            return FromPixels(a, w, h);
        }

        static void BoxH(byte[] src, byte[] dst, int w, int h, int r)
        {
            int win = r * 2 + 1;
            for (int y = 0; y < h; y++)
            {
                int row = y * w * 4;
                for (int c = 0; c < 4; c++)
                {
                    int sum = 0;
                    for (int k = -r; k <= r; k++) sum += src[row + Math.Min(w - 1, Math.Max(0, k)) * 4 + c];
                    for (int x = 0; x < w; x++)
                    {
                        dst[row + x * 4 + c] = (byte)(sum / win);
                        int add = Math.Min(w - 1, x + r + 1), sub = Math.Max(0, x - r);
                        sum += src[row + add * 4 + c] - src[row + sub * 4 + c];
                    }
                }
            }
        }

        static void BoxV(byte[] src, byte[] dst, int w, int h, int r)
        {
            int win = r * 2 + 1;
            for (int x = 0; x < w; x++)
                for (int c = 0; c < 4; c++)
                {
                    int sum = 0;
                    for (int k = -r; k <= r; k++) sum += src[(Math.Min(h - 1, Math.Max(0, k)) * w + x) * 4 + c];
                    for (int y = 0; y < h; y++)
                    {
                        dst[(y * w + x) * 4 + c] = (byte)(sum / win);
                        int add = Math.Min(h - 1, y + r + 1), sub = Math.Max(0, y - r);
                        sum += src[(add * w + x) * 4 + c] - src[(sub * w + x) * 4 + c];
                    }
                }
        }

        /// <summary>Desenfoca una imagen grande rápido: la reduce, desenfoca y la vuelve a ampliar.</summary>
        public static BitmapSource FastBlur(BitmapSource src, double radiusPx)
        {
            double f = Math.Min(1.0, 160.0 / Math.Max(src.PixelWidth, src.PixelHeight));
            var small = f < 1 ? Scale(src, f, f) : src;
            var blurred = Blur(small, Math.Max(1, (int)(radiusPx * f)));
            return f < 1 ? Resize(blurred, src.PixelWidth, src.PixelHeight) : blurred;
        }

        public static Color AverageEdgeColor(BitmapSource src)
        {
            var px = Pixels(src);
            int w = src.PixelWidth, h = src.PixelHeight;
            long r = 0, g = 0, b = 0; int n = 0;
            void Add(int x, int y) { int i = (y * w + x) * 4; b += px[i]; g += px[i + 1]; r += px[i + 2]; n++; }
            for (int x = 0; x < w; x += Math.Max(1, w / 200)) { Add(x, 0); Add(x, h - 1); }
            for (int y = 0; y < h; y += Math.Max(1, h / 200)) { Add(0, y); Add(w - 1, y); }
            if (n == 0) return Colors.White;
            return Color.FromRgb((byte)(r / n), (byte)(g / n), (byte)(b / n));
        }

        /// <summary>¿La imagen es casi toda negra o vacía? (para las pruebas).</summary>
        public static bool IsBlank(BitmapSource src)
        {
            var px = Pixels(src);
            long varSum = 0; int first = px.Length > 2 ? px[0] + px[1] + px[2] : 0; int n = 0;
            for (int i = 0; i < px.Length; i += 4 * 97)
            {
                int v = px[i] + px[i + 1] + px[i + 2];
                varSum += Math.Abs(v - first); n++;
            }
            return n == 0 || varSum / Math.Max(1, n) < 2;
        }

        // ---------- Archivos ----------

        public static byte[] EncodePng(BitmapSource src)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(src));
            using var ms = new MemoryStream();
            enc.Save(ms);
            return ms.ToArray();
        }

        public static void Save(BitmapSource src, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            BitmapEncoder enc;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".jpg" || ext == ".jpeg")
            {
                // JPG sin transparencia: fondo blanco.
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, src.PixelWidth, src.PixelHeight));
                    dc.DrawImage(src, new Rect(0, 0, src.PixelWidth, src.PixelHeight));
                }
                src = Render(dv, src.PixelWidth, src.PixelHeight);
                enc = new JpegBitmapEncoder { QualityLevel = 92 };
            }
            else enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(src));
            using var fs = File.Create(path);
            enc.Save(fs);
        }

        public static BitmapSource Load(string path)
        {
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bi.UriSource = new Uri(path);
                bi.EndInit();
                bi.Freeze();
                return ToBgra(bi);
            }
            catch { return null; }
        }

        public static BitmapSource LoadThumb(string path, int width)
        {
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.DecodePixelWidth = width;
                bi.UriSource = new Uri(path);
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
            catch { return null; }
        }

        public static string TempPng(BitmapSource src, string name = null)
        {
            string dir = Path.Combine(Path.GetTempPath(), "Captura de L");
            Directory.CreateDirectory(dir);
            string p = Path.Combine(dir, (name ?? FileNames.Next()) + ".png");
            File.WriteAllBytes(p, EncodePng(src));
            return p;
        }

        // ---------- Portapapeles ----------

        public static bool CopyToClipboard(BitmapSource src, string filePath = null)
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                try
                {
                    var data = new DataObject();
                    data.SetImage(src);
                    var png = new MemoryStream(EncodePng(src));
                    data.SetData("PNG", png, false);
                    if (filePath != null)
                    {
                        var files = new StringCollection { filePath };
                        data.SetFileDropList(files);
                    }
                    Clipboard.SetDataObject(data, true);
                    return true;
                }
                catch (COMException) { Thread.Sleep(60); }
                catch (Exception) { Thread.Sleep(60); }
            }
            return false;
        }

        public static BitmapSource ImageFromClipboard()
        {
            try
            {
                var d = Clipboard.GetDataObject();
                if (d == null) return null;
                if (d.GetDataPresent("PNG") && d.GetData("PNG") is MemoryStream ms)
                {
                    var dec = new PngBitmapDecoder(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    return ToBgra(dec.Frames[0]);
                }
                if (Clipboard.ContainsImage()) return ToBgra(Clipboard.GetImage());
                if (Clipboard.ContainsFileDropList())
                {
                    foreach (var f in Clipboard.GetFileDropList())
                    {
                        var img = Load(f);
                        if (img != null) return img;
                    }
                }
            }
            catch { }
            return null;
        }
    }

    public static class FileNames
    {
        public static string Next(string prefix = null)
        {
            prefix ??= Settings.Current.FilePrefix;
            if (string.IsNullOrWhiteSpace(prefix)) prefix = "Captura de L";
            var now = DateTime.Now;
            return $"{prefix} {now:yyyy-MM-dd} a las {now:HH.mm.ss}";
        }

        /// <summary>Ruta libre en una carpeta (agrega (2), (3)… si ya existe).</summary>
        public static string Unique(string folder, string name, string ext)
        {
            string p = Path.Combine(folder, name + ext);
            int i = 2;
            while (File.Exists(p)) p = Path.Combine(folder, $"{name} ({i++}){ext}");
            return p;
        }
    }
}
