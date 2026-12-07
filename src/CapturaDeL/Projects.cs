using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CapturaDeL
{
    /// <summary>Estilo guardado en Favoritos: los ajustes de la herramienta y, si se guardó desde un elemento, el elemento tal cual.</summary>
    public class FavoriteData
    {
        public string Name { get; set; }
        public string Tool { get; set; }
        public Dictionary<string, JsonElement> Settings { get; set; }
        public AnnotationData Template { get; set; }
        /// <summary>Escala de la captura donde se guardó (para que salga del mismo tamaño en otra).</summary>
        public double Scale { get; set; }
        /// <summary>El texto que tenía, si era un texto.</summary>
        public string Sample { get; set; }
        /// <summary>El elemento del que salió (para que «Agregar a Favoritos» se pueda activar y desactivar).</summary>
        public Guid? Source { get; set; }
    }

    /// <summary>Una anotación como datos (para Favoritos y para las imágenes que se pueden volver a editar).</summary>
    public class AnnotationData
    {
        public string Tool { get; set; }
        public double[] Start { get; set; }
        public double[] End { get; set; }
        public double[] Control { get; set; }
        public List<double[]> Points { get; set; }
        public string Color { get; set; }
        public double Width { get; set; }
        public string Text { get; set; }
        public double FontSize { get; set; }
        public string TextStyle { get; set; }
        public string ArrowStyle { get; set; }
        public string BlurMode { get; set; }
        public double Intensity { get; set; }
        public string SpotShape { get; set; }
        public double Radius { get; set; }
        public string Name { get; set; }
        public int Number { get; set; }
        public string CounterStyle { get; set; }
        public List<TextSpan> Spans { get; set; }
        public string Image { get; set; }
        public double Rotation { get; set; }
        public bool Hidden { get; set; }
        public int Sides { get; set; }
        public double StarRatio { get; set; }
        public bool Filled { get; set; }
        public double? BoxRound { get; set; }
        public string BoxColor { get; set; }
        public double? OutlineSize { get; set; }
        public double Zoom { get; set; }
        public string Group { get; set; }
        public bool Locked { get; set; }
        public string Font { get; set; }
        public double[] ImageCrop { get; set; }
        public double? Shadow { get; set; }

        static double[] P(Point p) => new[] { p.X, p.Y };
        static Point Pt(double[] a) => a != null && a.Length == 2 ? new Point(a[0], a[1]) : new Point();

        public static AnnotationData From(Annotation a) => new AnnotationData
        {
            Tool = a.Tool.ToString(), Start = P(a.Start), End = P(a.End), Control = a.Control.HasValue ? P(a.Control.Value) : null,
            Points = a.Points.Select(P).ToList(), Color = Theme.ToHex(a.Color), Width = a.Width, Text = a.Text, FontSize = a.FontSize,
            TextStyle = a.TextStyle.ToString(), ArrowStyle = a.ArrowStyle.ToString(), BlurMode = a.BlurMode.ToString(), Intensity = a.Intensity,
            SpotShape = a.SpotShape.ToString(), Radius = a.Radius, Name = a.Name, Number = a.Number, CounterStyle = a.CounterStyle.ToString(),
            Spans = a.Spans.Select(s => s.Clone()).ToList(), Image = a.Image != null ? Convert.ToBase64String(Imaging.EncodePng(a.Image)) : null,
            Rotation = a.Rotation, Hidden = a.Hidden, Sides = a.Sides, StarRatio = a.StarRatio, Filled = a.Filled, BoxRound = a.BoxRound,
            BoxColor = a.BoxColor.HasValue ? Theme.ToHex(a.BoxColor.Value) : null, OutlineSize = a.OutlineSize, Zoom = a.Zoom,
            Group = a.GroupId?.ToString(), Locked = a.Locked, Font = a.FontName, Shadow = a.Shadow,
            ImageCrop = a.ImageCrop.HasValue ? new[] { a.ImageCrop.Value.X, a.ImageCrop.Value.Y, a.ImageCrop.Value.Width, a.ImageCrop.Value.Height } : null,
        };

        public Annotation ToAnnotation()
        {
            if (!Enum.TryParse(Tool, out CapturaDeL.Tool t)) return null;
            var a = new Annotation
            {
                Tool = t, Start = Pt(Start), End = Pt(End), Control = Control != null ? Pt(Control) : (Point?)null,
                Points = (Points ?? new List<double[]>()).Select(Pt).ToList(), Color = Theme.FromHexString(Color ?? "#FF2D2D"),
                Width = Width, Text = Text ?? "", FontSize = FontSize, Intensity = Intensity, Radius = Radius, Name = Name, Number = Number,
                Spans = Spans ?? new List<TextSpan>(), Rotation = Rotation, Hidden = Hidden, Sides = Sides <= 0 ? 5 : Sides,
                StarRatio = StarRatio <= 0 ? 0.5 : StarRatio, Filled = Filled, BoxRound = BoxRound,
                BoxColor = string.IsNullOrEmpty(BoxColor) ? (System.Windows.Media.Color?)null : Theme.FromHexString(BoxColor), OutlineSize = OutlineSize,
                Zoom = Zoom <= 0 ? 2.5 : Zoom, GroupId = Guid.TryParse(Group, out var g) ? g : (Guid?)null, Locked = Locked,
                FontName = string.IsNullOrEmpty(Font) ? null : Font, Shadow = Shadow ?? 1,
                ImageCrop = ImageCrop != null && ImageCrop.Length == 4 ? new Rect(ImageCrop[0], ImageCrop[1], ImageCrop[2], ImageCrop[3]) : (Rect?)null,
            };
            if (Enum.TryParse(TextStyle, out CapturaDeL.TextStyle ts)) a.TextStyle = ts;
            if (Enum.TryParse(ArrowStyle, out CapturaDeL.ArrowStyle ars)) a.ArrowStyle = ars;
            if (Enum.TryParse(BlurMode, out CapturaDeL.BlurMode bm)) a.BlurMode = bm;
            if (Enum.TryParse(SpotShape, out CapturaDeL.SpotShape ss)) a.SpotShape = ss;
            if (Enum.TryParse(CounterStyle, out CapturaDeL.CounterStyle cs)) a.CounterStyle = cs;
            if (!string.IsNullOrEmpty(Image))
            {
                try
                {
                    var bi = new BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.StreamSource = new MemoryStream(Convert.FromBase64String(Image));
                    bi.EndInit();
                    bi.Freeze();
                    a.Image = bi;
                }
                catch { }
            }
            return a;
        }
    }

    /// <summary>Imagen guardada con Captura de L que se puede volver a editar.</summary>
    public class ProjectData
    {
        public int V { get; set; } = 1;
        public string Base { get; set; }
        public double Scale { get; set; }
        public Dictionary<string, JsonElement> Settings { get; set; }
        public List<AnnotationData> Annotations { get; set; }
    }

    /// <summary>Al guardar una captura anotada se guarda aparte la imagen sin anotar con sus anotaciones.
    /// Al abrir esa misma imagen con Captura de L (clic derecho › Abrir con), vuelven las anotaciones como
    /// elementos editables. La imagen guardada no cambia: se reconoce por su contenido (huella SHA-256).</summary>
    public static class ProjectStore
    {
        public static string Folder
        {
            get
            {
                var d = Path.Combine(CapturaDeL.Settings.Folder, "Proyectos");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        static string Fingerprint(string file)
        {
            try
            {
                using var sha = SHA256.Create();
                using var fs = File.OpenRead(file);
                return string.Concat(sha.ComputeHash(fs).Select(b => b.ToString("x2")));
            }
            catch { return null; }
        }

        public static void Save(EditorModel m, string file)
        {
            try
            {
                if (m.Annotations.Count == 0 && !m.HasBackground) return;
                var fp = Fingerprint(file);
                if (fp == null) return;
                var p = new ProjectData
                {
                    Base = Convert.ToBase64String(Imaging.EncodePng(m.Image)),
                    Scale = m.Scale,
                    Settings = m.ProjectSettings(),
                    Annotations = m.Annotations.Select(AnnotationData.From).ToList(),
                };
                File.WriteAllText(Path.Combine(Folder, fp + ".capturadel"), JsonSerializer.Serialize(p));
                Prune();
            }
            catch { }
        }

        public static ProjectData Load(string file)
        {
            try
            {
                var fp = Fingerprint(file);
                if (fp == null) return null;
                var path = Path.Combine(Folder, fp + ".capturadel");
                if (!File.Exists(path)) return null;
                return JsonSerializer.Deserialize<ProjectData>(File.ReadAllText(path));
            }
            catch { return null; }
        }

        /// <summary>Se conservan los 300 proyectos más recientes.</summary>
        static void Prune()
        {
            var files = new DirectoryInfo(Folder).GetFiles("*.capturadel").OrderByDescending(f => f.LastWriteTimeUtc).ToList();
            foreach (var f in files.Skip(300)) { try { f.Delete(); } catch { } }
        }

        /// <summary>Abre una imagen en el editor. Si se hizo con la app, vuelven sus anotaciones editables.</summary>
        public static void Open(string file)
        {
            var p = Load(file);
            if (p != null && p.Base != null)
            {
                try
                {
                    var bi = new BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                    bi.StreamSource = new MemoryStream(Convert.FromBase64String(p.Base));
                    bi.EndInit();
                    bi.Freeze();
                    var w = EditorWindow.Open(bi, p.Scale <= 0 ? 1 : p.Scale, false, file);
                    w.M.Restore(p);
                    return;
                }
                catch { }
            }
            var img = Imaging.Load(file);
            if (img == null) { HUD.Toast("No se pudo abrir la imagen", "close", Path.GetFileName(file)); return; }
            double scale = img.DpiX > 100 ? img.DpiX / 96.0 : 1;
            EditorWindow.Open(img, scale, false, file);
        }
    }
}
