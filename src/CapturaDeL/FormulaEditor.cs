using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace CapturaDeL
{
    /// <summary>
    /// Cuadrito para escribir una fórmula en LaTeX. Se ve en la captura mientras se escribe;
    /// si algo está incompleto, queda la última versión buena y abajo se avisa qué falta.
    /// </summary>
    public class FormulaEditor : Window
    {
        static FormulaEditor current;
        readonly EditorModel m;
        readonly EditorCanvas canvas;
        readonly Guid id;
        readonly TextBox box;
        readonly TextBlock error;
        bool closing;

        static readonly (string label, string insert)[] Snippets =
        {
            ("a/b", "\\frac{}{}"), ("√", "\\sqrt{}"), ("xⁿ", "^{}"), ("xₙ", "_{}"), ("π", "\\pi "),
            ("≤", "\\le "), ("≥", "\\ge "), ("≠", "\\ne "), ("±", "\\pm "), ("·", "\\cdot "),
            ("∞", "\\infty "), ("→", "\\to "), ("lím", "\\lim_{x \\to a} "), ("∫", "\\int "), ("Σ", "\\sum "),
        };

        public static void Show(Window owner, EditorModel m, EditorCanvas canvas, Guid id, Rect anchorPx)
        {
            current?.Finish();
            var w = new FormulaEditor(owner, m, canvas, id);
            current = w;
            w.Place(anchorPx);
            w.Show();
            w.Activate();
            w.box.Focus();
            w.box.CaretIndex = w.box.Text.Length;
        }

        public static void CloseCurrent() => current?.Finish();

        FormulaEditor(Window owner, EditorModel model, EditorCanvas c, Guid annotationId)
        {
            m = model; canvas = c; id = annotationId;
            Owner = owner;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            Opacity = 0;

            var sp = new StackPanel { Width = 262 };
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var ic = Icons.Make("formula", 15, Theme.Accent);
            head.Children.Add(ic);
            var title = UI.Text("Fórmula", 12, FontWeights.SemiBold);
            title.Margin = new Thickness(6, 0, 0, 0);
            title.VerticalAlignment = VerticalAlignment.Center;
            var x = new Button { Style = Theme.Style("IconBtn"), Width = 22, Height = 22, Content = Icons.Make("close", 10, Theme.TextSoft, 2), Cursor = Cursors.Hand };
            x.Click += (s, e) => Finish();
            DockPanel.SetDock(x, Dock.Right);
            head.Children.Add(x);
            head.Children.Add(title);
            sp.Children.Add(head);

            var a = m.Annotations.Find(q => q.Id == id);
            box = new TextBox
            {
                Text = a?.Text ?? "",
                FontFamily = Theme.FontMono,
                FontSize = 13,
                Padding = new Thickness(6, 5, 6, 5),
                TextWrapping = TextWrapping.Wrap,
                MaxHeight = 90,
                BorderBrush = Theme.Brush(0x000000, 40),
            };
            box.TextChanged += (s, e) => Update();
            box.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None) { e.Handled = true; Finish(); }
                else if (e.Key == Key.Escape) { e.Handled = true; Finish(); }
            };
            sp.Children.Add(box);

            var grid = new WrapPanel { Margin = new Thickness(0, 10, 0, 0), Width = 262 };
            foreach (var (label, insert) in Snippets)
            {
                var b = new Button
                {
                    Content = UI.Text(label, 12, FontWeights.SemiBold), Width = 46, Height = 26, Margin = new Thickness(0, 0, 6, 6),
                    Cursor = Cursors.Hand, Style = Theme.Style("IconBtn"), Background = Theme.Brush(0x000000, 15),
                };
                string ins = insert;
                b.Click += (s, e) =>
                {
                    int at = box.CaretIndex;
                    box.Text = box.Text.Insert(at, ins);
                    // El cursor queda dentro de la primera llave vacía (para escribir ahí).
                    int brace = ins.IndexOf("{}", StringComparison.Ordinal);
                    box.CaretIndex = at + (brace >= 0 ? brace + 1 : ins.Length);
                    box.Focus();
                };
                QuickPalette.Soft(b);
                grid.Children.Add(b);
            }
            sp.Children.Add(grid);

            error = UI.Text("", 11, FontWeights.Normal, Theme.Brush(0xE5484D));
            error.TextWrapping = TextWrapping.Wrap;
            error.Visibility = Visibility.Collapsed;
            sp.Children.Add(error);

            var done = UI.Btn("Listo", Finish, "Primary");
            done.HorizontalAlignment = HorizontalAlignment.Right;
            done.Margin = new Thickness(0, 8, 0, 0);
            sp.Children.Add(done);

            Content = new Border
            {
                Child = sp,
                Background = Brushes.White,
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(12),
                Margin = new Thickness(14),
                BorderBrush = Theme.Brush(0x000000, 20),
                BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Direction = 270, Opacity = 0.18 },
            };
            Deactivated += (s, e) => { if (!closing) Dispatcher.BeginInvoke(new Action(Finish)); };
            Loaded += (s, e) => BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(150)));
            CapturaDeL.Formula.Ready += OnReady;
            Closed += (s, e) => CapturaDeL.Formula.Ready -= OnReady;
        }

        void OnReady() => Update();

        void Update()
        {
            string err = m.SetFormula(id, box.Text);
            if (err != null && box.Text.Trim().Length > 0)
            {
                error.Text = Spanish(err);
                error.Margin = new Thickness(0, 4, 0, 0);
                error.Visibility = Visibility.Visible;
            }
            else error.Visibility = Visibility.Collapsed;
            canvas.Redraw();
        }

        void Finish()
        {
            if (closing) return;
            closing = true;
            if (current == this) current = null;
            m.RemoveEmptyFormulas();
            canvas.RaiseSelectionChanged();
            try { Close(); } catch { }
            Owner?.Activate();
        }

        void Place(Rect anchorPx)
        {
            double dpi = Win.Scale(Owner);
            var content = (FrameworkElement)Content;
            content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var size = content.DesiredSize;
            var scr = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)anchorPx.X, (int)anchorPx.Y)).WorkingArea;
            double sl = scr.Left / dpi, st = scr.Top / dpi, sr = scr.Right / dpi, sb = scr.Bottom / dpi;
            var a = new Rect(anchorPx.X / dpi, anchorPx.Y / dpi, anchorPx.Width / dpi, anchorPx.Height / dpi);
            double x = a.Right + 10 - 14;
            if (x + size.Width > sr - 8) x = a.Left - size.Width - 10 + 14;
            x = Math.Max(sl + 8 - 14, Math.Min(sr - size.Width + 14 - 8, x));
            double y = a.Top + a.Height / 2 - size.Height / 2;
            y = Math.Max(st + 8 - 14, Math.Min(sb - size.Height + 14 - 8, y));
            Left = x; Top = y;
        }

        /// <summary>Los avisos más comunes de MathJax, en castellano.</summary>
        public static string Spanish(string e)
        {
            string l = e.ToLowerInvariant();
            if (l.Contains("missing close brace")) return "Falta cerrar una llave }";
            if (l.Contains("extra close brace") || l.Contains("extra }")) return "Sobra una llave }";
            if (l.Contains("undefined control sequence")) { var parts = e.Split(' '); return "Comando desconocido: " + parts[parts.Length - 1]; }
            if (l.Contains("missing argument")) return "Falta completar un comando (p. ej. \\frac{}{})";
            if (l.Contains("double exponent")) return "Doble exponente: usa llaves, p. ej. x^{2^3}";
            if (l.Contains("double subscript")) return "Doble subíndice: usa llaves";
            return e;
        }
    }
}
