using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Security.Cryptography;

namespace CapturaDeL
{
    /// <summary>Reconocimiento de texto con el OCR integrado de Windows.</summary>
    public static class Ocr
    {
        public static async Task<string> Recognize(BitmapSource img)
        {
            var src = Imaging.ToBgra(img);
            // El OCR de Windows reconoce mejor el texto pequeño ampliado.
            if (src.PixelWidth < 1400 && src.PixelHeight < 1400) src = Imaging.Resize(src, src.PixelWidth * 2, src.PixelHeight * 2);
            int w = src.PixelWidth, h = src.PixelHeight;
            if (w > OcrEngine.MaxImageDimension || h > OcrEngine.MaxImageDimension)
            {
                double f = Math.Min((double)OcrEngine.MaxImageDimension / w, (double)OcrEngine.MaxImageDimension / h);
                src = Imaging.Resize(src, Math.Max(1, (int)(w * f)), Math.Max(1, (int)(h * f)));
                w = src.PixelWidth; h = src.PixelHeight;
            }
            var px = Imaging.Pixels(src);
            var buffer = CryptographicBuffer.CreateFromByteArray(px);
            var sb = SoftwareBitmap.CreateCopyFromBuffer(buffer, BitmapPixelFormat.Bgra8, w, h, BitmapAlphaMode.Premultiplied);
            var engine = OcrEngine.TryCreateFromUserProfileLanguages();
            if (engine == null)
            {
                var lang = OcrEngine.AvailableRecognizerLanguages.FirstOrDefault();
                if (lang != null) engine = OcrEngine.TryCreateFromLanguage(lang);
            }
            if (engine == null) return null;
            var result = await engine.RecognizeAsync(sb);
            var outText = new StringBuilder();
            foreach (var line in result.Lines) outText.AppendLine(line.Text);
            return outText.ToString().Trim();
        }

        public static async void RecognizeAndCopy(BitmapSource img)
        {
            try
            {
                string text = await Recognize(img);
                if (text == null) { HUD.Toast("El OCR de Windows no está disponible", "close", "Instala un idioma con reconocimiento de texto en Configuración › Idioma."); return; }
                if (string.IsNullOrWhiteSpace(text)) { HUD.Toast("No se encontró texto", "ocr"); return; }
                for (int i = 0; i < 5; i++)
                {
                    try { Clipboard.SetText(text); break; } catch { await Task.Delay(60); }
                }
                string preview = text.Replace("\r", "").Replace("\n", " ");
                if (preview.Length > 60) preview = preview.Substring(0, 60) + "…";
                HUD.Toast("Texto copiado", "ocr", preview);
            }
            catch (Exception ex) { HUD.Toast("No se pudo leer el texto", "close", ex.Message); }
        }
    }
}
