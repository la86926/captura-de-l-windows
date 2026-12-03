using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CapturaDeL
{
    /// <summary>PDF sencillo de una imagen larga: páginas del ancho de la imagen y proporción A4 (la última, del alto que quede).</summary>
    public static class PdfWriter
    {
        public static int WriteImagePages(string path, BitmapSource img, double scale)
        {
            int W = img.PixelWidth, H = img.PixelHeight;
            int pagePx = Math.Max(1, (int)Math.Round(W * 1.4142));
            double k = 0.75 / Math.Max(1, scale);                 // píxeles → puntos (como una pantalla de 96 ppp)
            var src = new FormatConvertedBitmap(img, PixelFormats.Bgr24, null, 0);
            var pages = new List<(byte[] jpg, int w, int h)>();
            for (int y = 0; y < H; y += pagePx)
            {
                int h = Math.Min(pagePx, H - y);
                var enc = new JpegBitmapEncoder { QualityLevel = 92 };
                enc.Frames.Add(BitmapFrame.Create(new CroppedBitmap(src, new Int32Rect(0, y, W, h))));
                using var ms = new MemoryStream();
                enc.Save(ms);
                pages.Add((ms.ToArray(), W, h));
            }
            if (pages.Count == 0) return 0;

            using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
            var offsets = new List<long>();
            void Raw(string s) { var b = Encoding.ASCII.GetBytes(s); fs.Write(b, 0, b.Length); }
            string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            Raw("%PDF-1.4\n");
            int n = pages.Count;
            // 1: catálogo, 2: páginas; luego por página: página, contenido, imagen.
            offsets.Add(fs.Position); Raw("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
            var kids = new StringBuilder();
            for (int i = 0; i < n; i++) kids.Append($"{3 + i * 3} 0 R ");
            offsets.Add(fs.Position); Raw($"2 0 obj\n<< /Type /Pages /Kids [ {kids}] /Count {n} >>\nendobj\n");
            for (int i = 0; i < n; i++)
            {
                var (jpg, w, h) = pages[i];
                double pw = w * k, ph = h * k;
                int pageObj = 3 + i * 3, contObj = pageObj + 1, imgObj = pageObj + 2;
                offsets.Add(fs.Position);
                Raw($"{pageObj} 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {N(pw)} {N(ph)}] /Resources << /XObject << /Im0 {imgObj} 0 R >> >> /Contents {contObj} 0 R >>\nendobj\n");
                string content = $"q {N(pw)} 0 0 {N(ph)} 0 0 cm /Im0 Do Q\n";
                offsets.Add(fs.Position);
                Raw($"{contObj} 0 obj\n<< /Length {content.Length} >>\nstream\n{content}endstream\nendobj\n");
                offsets.Add(fs.Position);
                Raw($"{imgObj} 0 obj\n<< /Type /XObject /Subtype /Image /Width {w} /Height {h} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {jpg.Length} >>\nstream\n");
                fs.Write(jpg, 0, jpg.Length);
                Raw("\nendstream\nendobj\n");
            }
            long xref = fs.Position;
            Raw($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
            foreach (var o in offsets) Raw($"{o:0000000000} 00000 n \n");
            Raw($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
            return n;
        }
    }
}
