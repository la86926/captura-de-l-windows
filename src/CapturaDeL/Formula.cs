using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Xml.Linq;
using Jint;

namespace CapturaDeL
{
    /// <summary>
    /// Fórmulas en LaTeX: MathJax (dentro de la app, sin internet) las convierte en trazos que se dibujan
    /// como cualquier figura, del color elegido y nítidas a cualquier tamaño.
    /// </summary>
    public static class Formula
    {
        public class Shape
        {
            public Geometry Geometry;   // unidades de MathJax (1000 = 1 em), y hacia abajo
            public Rect Box;            // viewBox
            public string Error;
        }

        static readonly ConcurrentDictionary<string, Shape> cache = new ConcurrentDictionary<string, Shape>();
        static readonly object engineLock = new object();
        static Engine engine;
        static bool loadFailed;
        public static string LastError;
        static readonly ConcurrentDictionary<string, bool> pending = new ConcurrentDictionary<string, bool>();

        /// <summary>Se avisa cuando una fórmula terminó de prepararse (para volver a dibujar).</summary>
        public static event Action Ready;

        static string Key(string tex) => (tex ?? "").Trim();

        /// <summary>La forma ya lista, o null (y se prepara en segundo plano).</summary>
        public static Shape Get(string tex)
        {
            string k = Key(tex);
            if (k.Length == 0) return null;
            if (cache.TryGetValue(k, out var s)) return s;
            if (pending.TryAdd(k, true))
            {
                Task.Run(() =>
                {
                    try { Convert(k); } catch { }
                    pending.TryRemove(k, out _);
                    var app = Application.Current;
                    app?.Dispatcher.BeginInvoke(new Action(() => Ready?.Invoke()));
                });
            }
            return null;
        }

        /// <summary>La forma, esperando a que esté lista (para exportar y para las pruebas).</summary>
        public static Shape GetNow(string tex)
        {
            string k = Key(tex);
            if (k.Length == 0) return null;
            if (cache.TryGetValue(k, out var s)) return s;
            return Convert(k);
        }

        /// <summary>Prepara el motor en segundo plano (la primera vez tarda un poco).</summary>
        public static void Warm() => Task.Run(() => { lock (engineLock) { EnsureEngine(); } });

        static bool EnsureEngine()
        {
            if (engine != null) return true;
            if (loadFailed) return false;
            try
            {
                string path = Path.Combine(AppContext.BaseDirectory, "Assets", "mathjax-tex-svg.js");
                var js = File.ReadAllText(path);
                var e = new Engine(o => o.LimitRecursion(4000));
                e.Execute(js);
                engine = e;
                return true;
            }
            catch (Exception ex)
            {
                loadFailed = true;
                LastError = ex.Message;
                AppInfo.Log("Fórmulas: no se pudo cargar MathJax: " + ex.Message);
                return false;
            }
        }

        static Shape Convert(string k)
        {
            string svg;
            lock (engineLock)
            {
                if (cache.TryGetValue(k, out var done)) return done;
                if (!EnsureEngine()) return null;
                svg = engine.Invoke("texToSvg", k).AsString();
            }
            Shape s = null;
            var app = Application.Current;
            Func<Shape> build = () => svg.StartsWith("ERROR:") ? new Shape { Geometry = Geometry.Empty, Box = Rect.Empty, Error = svg.Substring(6) } : SvgShape.Parse(svg);
            // Las geometrías se crean en el hilo de la ventana (WPF).
            if (app != null && !app.Dispatcher.CheckAccess()) s = app.Dispatcher.Invoke(build);
            else s = build();
            if (cache.Count > 300) cache.Clear();
            cache[k] = s;
            return s;
        }

        public static Size Size(Annotation a)
        {
            var s = Get(a.Text);
            if (s == null || s.Error != null || s.Box.IsEmpty || s.Box.Width <= 0) return new Size(Math.Max(20, a.FontSize * 2), Math.Max(10, a.FontSize * 1.2));
            double k = a.FontSize / 1000;
            return new Size(s.Box.Width * k, s.Box.Height * k);
        }

        public static void Draw(DrawingContext dc, Annotation a)
        {
            if (string.IsNullOrWhiteSpace(a.Text)) return;      // recién creada y sin escribir: no se dibuja nada
            var s = Get(a.Text);
            if (s == null || s.Error != null || s.Box.IsEmpty)
            {
                // Todavía sin fórmula lista: un recuadro punteado suave donde irá.
                var r = new Rect(a.Start, Size(a));
                var pen = new Pen(new SolidColorBrush(Color.FromArgb(128, a.Color.R, a.Color.G, a.Color.B)), Math.Max(1, a.FontSize * 0.03))
                { DashStyle = new DashStyle(new double[] { 4, 3 }, 0) };
                dc.DrawRectangle(null, pen, r);
                return;
            }
            double k = a.FontSize / 1000;
            var m = new Matrix(k, 0, 0, k, a.Start.X - s.Box.X * k, a.Start.Y - s.Box.Y * k);
            dc.PushTransform(new MatrixTransform(m));
            dc.DrawGeometry(new SolidColorBrush(a.Color), null, s.Geometry);
            dc.Pop();
        }
    }

    /// <summary>Lee el SVG de MathJax: grupos con transformaciones, trazos, rectángulos (rayas de fracción) y textos.</summary>
    public static class SvgShape
    {
        public static Formula.Shape Parse(string svg)
        {
            var doc = XDocument.Parse(svg);
            var root = doc.Root;
            var group = new GeometryGroup { FillRule = FillRule.Nonzero };
            var shape = new Formula.Shape { Box = Rect.Empty };
            var vb = Numbers((string)root.Attribute("viewBox") ?? "");
            if (vb.Count == 4) shape.Box = new Rect(vb[0], vb[1], vb[2], vb[3]);
            Walk(root, Matrix.Identity, group, shape);
            group.Freeze();
            shape.Geometry = group;
            return shape;
        }

        static void Walk(XElement el, Matrix parent, GeometryGroup group, Formula.Shape shape)
        {
            foreach (var c in el.Elements())
            {
                var m = parent;
                var tr = (string)c.Attribute("transform");
                if (tr != null) m = Matrix.Multiply(Transform(tr), parent);
                switch (c.Name.LocalName)
                {
                    case "g":
                        var err = (string)c.Attribute("data-mjx-error");
                        if (err != null) shape.Error = err;
                        Walk(c, m, group, shape);
                        break;
                    case "path":
                        var d = (string)c.Attribute("d");
                        if (!string.IsNullOrEmpty(d))
                        {
                            var g = Geometry.Parse("F1 " + d).Clone();
                            g.Transform = new MatrixTransform(m);
                            group.Children.Add(g);
                        }
                        break;
                    case "rect":
                        if (c.Attribute("data-background") != null) break;
                        double N(string n) => double.TryParse((string)c.Attribute(n) ?? "0", NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
                        var rg = new RectangleGeometry(new Rect(N("x"), N("y"), Math.Max(0, N("width")), Math.Max(0, N("height")))) { Transform = new MatrixTransform(m) };
                        group.Children.Add(rg);
                        break;
                    case "text":
                        // Letras que MathJax no tiene (p. ej. tildes dentro de \text{}): una letra con serifa.
                        var fs = (string)c.Attribute("font-size") ?? "1000";
                        double size = double.TryParse(fs.Replace("px", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var z) ? z : 1000;
                        var ft = new FormattedText(c.Value, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                            new Typeface("Times New Roman"), Math.Max(1, size), Brushes.Black, 1.0);
                        var tg = ft.BuildGeometry(new Point(0, -ft.Baseline)).Clone();
                        tg.Transform = new MatrixTransform(m);
                        group.Children.Add(tg);
                        break;
                    default:
                        Walk(c, m, group, shape);
                        break;
                }
            }
        }

        static readonly Regex NumberRe = new Regex(@"[+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?", RegexOptions.Compiled);
        static readonly Regex TransformRe = new Regex(@"(translate|scale|matrix|rotate)\s*\(([^)]*)\)", RegexOptions.Compiled);

        public static List<double> Numbers(string s) =>
            NumberRe.Matches(s).Cast<Match>().Select(x => double.Parse(x.Value, NumberStyles.Float, CultureInfo.InvariantCulture)).ToList();

        /// <summary>translate(…), scale(…), matrix(…), rotate(…): la de más a la derecha se aplica primero.</summary>
        static Matrix Transform(string s)
        {
            var list = new List<Matrix>();
            foreach (Match mt in TransformRe.Matches(s))
            {
                var v = Numbers(mt.Groups[2].Value);
                var m = Matrix.Identity;
                switch (mt.Groups[1].Value)
                {
                    case "translate": m.Translate(v.Count > 0 ? v[0] : 0, v.Count > 1 ? v[1] : 0); break;
                    case "scale": m.Scale(v.Count > 0 ? v[0] : 1, v.Count > 1 ? v[1] : (v.Count > 0 ? v[0] : 1)); break;
                    case "matrix": if (v.Count == 6) m = new Matrix(v[0], v[1], v[2], v[3], v[4], v[5]); break;
                    case "rotate": m.Rotate(v.Count > 0 ? v[0] : 0); break;
                }
                list.Add(m);
            }
            var r = Matrix.Identity;
            for (int i = list.Count - 1; i >= 0; i--) r = Matrix.Multiply(r, list[i]);
            return r;
        }
    }
}
