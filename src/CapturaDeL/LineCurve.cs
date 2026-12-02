using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace CapturaDeL
{
    /// <summary>
    /// Línea con puntos verdes: jalando el punto del medio se vuelve una parábola; con más puntos,
    /// una curva suave que pasa por todos (como un polinomio). Los puntos se guardan en Points, en orden.
    /// </summary>
    public static class LineCurve
    {
        public static bool IsBentLine(this Annotation a) => a.Tool == Tool.Line && a.Points.Count > 0;

        static Point Lerp(Point a, Point b, double t) => new Point(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        static double Dist(Point a, Point b) => (b - a).Length;

        /// <summary>Tramos cúbicos de la curva: el tramo k va del nodo k al k + 1.</summary>
        public static List<Point[]> Segments(Annotation a)
        {
            var n = new List<Point> { a.Start };
            n.AddRange(a.Points);
            n.Add(a.End);
            var segs = new List<Point[]>();
            if (n.Count < 3)
            {
                segs.Add(new[] { a.Start, Lerp(a.Start, a.End, 1.0 / 3), Lerp(a.Start, a.End, 2.0 / 3), a.End });
                return segs;
            }
            if (a.Points.Count == 1)
            {
                // Una parábola que pasa por el punto verde (Bézier cuadrática partida en dos).
                var p = a.Points[0];
                var q = new Point(2 * p.X - (a.Start.X + a.End.X) / 2, 2 * p.Y - (a.Start.Y + a.End.Y) / 2);
                var c1 = Lerp(a.Start, q, 2.0 / 3); var c2 = Lerp(a.End, q, 2.0 / 3);
                return Split(a.Start, c1, c2, a.End);
            }
            // Catmull-Rom centrípeta: pasa por todos los puntos, sin lazos ni picos.
            for (int i = 0; i < n.Count - 1; i++)
            {
                Point p1 = n[i], p2 = n[i + 1];
                Point p0 = i > 0 ? n[i - 1] : new Point(2 * p1.X - p2.X, 2 * p1.Y - p2.Y);
                Point p3 = i + 2 < n.Count ? n[i + 2] : new Point(2 * p2.X - p1.X, 2 * p2.Y - p1.Y);
                double d1 = Math.Sqrt(Math.Max(Dist(p0, p1), 0.0001));
                double d2 = Math.Sqrt(Math.Max(Dist(p1, p2), 0.0001));
                double d3 = Math.Sqrt(Math.Max(Dist(p2, p3), 0.0001));
                double k1 = 2 * d1 * d1 + 3 * d1 * d2 + d2 * d2, k2 = 2 * d3 * d3 + 3 * d3 * d2 + d2 * d2;
                var b1 = new Point((d1 * d1 * p2.X - d2 * d2 * p0.X + k1 * p1.X) / (3 * d1 * (d1 + d2)),
                                   (d1 * d1 * p2.Y - d2 * d2 * p0.Y + k1 * p1.Y) / (3 * d1 * (d1 + d2)));
                var b2 = new Point((d3 * d3 * p1.X - d2 * d2 * p3.X + k2 * p2.X) / (3 * d3 * (d3 + d2)),
                                   (d3 * d3 * p1.Y - d2 * d2 * p3.Y + k2 * p2.Y) / (3 * d3 * (d3 + d2)));
                segs.Add(new[] { p1, b1, b2, p2 });
            }
            return segs;
        }

        static List<Point[]> Split(Point p0, Point p1, Point p2, Point p3)
        {
            Point a = Lerp(p0, p1, 0.5), b = Lerp(p1, p2, 0.5), c = Lerp(p2, p3, 0.5);
            Point d = Lerp(a, b, 0.5), e = Lerp(b, c, 0.5), mm = Lerp(d, e, 0.5);
            return new List<Point[]> { new[] { p0, a, d, mm }, new[] { mm, e, c, p3 } };
        }

        public static Point Cubic(Point[] s, double t)
        {
            double u = 1 - t, a = u * u * u, b = 3 * u * u * t, c = 3 * u * t * t, d = t * t * t;
            return new Point(a * s[0].X + b * s[1].X + c * s[2].X + d * s[3].X, a * s[0].Y + b * s[1].Y + c * s[2].Y + d * s[3].Y);
        }

        /// <summary>La curva para dibujarla.</summary>
        public static Geometry Path(Annotation a)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(a.Start, false, false);
                foreach (var s in Segments(a)) c.BezierTo(s[1], s[2], s[3], true, true);
            }
            g.Freeze();
            return g;
        }

        /// <summary>La curva en pedacitos rectos (para tocarla con el mouse y medirla).</summary>
        public static List<Point> Samples(Annotation a, int steps = 16)
        {
            var pts = new List<Point> { a.Start };
            foreach (var s in Segments(a)) for (int k = 1; k <= steps; k++) pts.Add(Cubic(s, (double)k / steps));
            return pts;
        }

        /// <summary>Donde aparecen los puntitos «+» para agregar otro punto verde (el medio de cada tramo).</summary>
        public static List<Point> Ghosts(Annotation a) => Segments(a).Select(s => Cubic(s, 0.5)).ToList();

        /// <summary>Al mover un extremo, los puntos verdes se acomodan para que la curva conserve su forma.</summary>
        public static List<Point> Remap(Annotation o, Point start, Point end)
        {
            var d0 = o.End - o.Start; var d1 = end - start;
            double l2 = d0.X * d0.X + d0.Y * d0.Y;
            if (o.Points.Count == 0 || l2 < 0.0001) return o.Points.ToList();
            return o.Points.Select(q =>
            {
                var v = q - o.Start;
                double u = (v.X * d0.X + v.Y * d0.Y) / l2;     // a lo largo de la recta
                double w = (d0.X * v.Y - d0.Y * v.X) / l2;     // hacia un costado
                return new Point(start.X + u * d1.X - w * d1.Y, start.Y + u * d1.Y + w * d1.X);
            }).ToList();
        }

        /// <summary>Dónde quedaría ese punto si la línea fuera recta ahí.</summary>
        public static Point StraightSpot(Annotation a, Point q)
        {
            var d = a.End - a.Start;
            double l2 = d.X * d.X + d.Y * d.Y;
            if (l2 < 0.0001) return a.Start;
            double t = Math.Min(1, Math.Max(0, ((q.X - a.Start.X) * d.X + (q.Y - a.Start.Y) * d.Y) / l2));
            return new Point(a.Start.X + t * d.X, a.Start.Y + t * d.Y);
        }
    }
}
