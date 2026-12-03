using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Input;
using System.Collections.Generic;
using System.Linq;

namespace CapturaDeL
{
    /// <summary>Editor de video sencillo: ver, recortar el inicio y el final, quitar el audio y exportar a MP4 o GIF.</summary>
    public class VideoEditorWindow : Window
    {
        readonly string path;
        readonly MediaElement player = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Stop, Stretch = Stretch.Uniform };
        readonly Slider position, startS, endS;
        readonly TextBlock times;
        readonly DispatcherTimer tick;
        double duration;
        bool playing, mute;
        Button playBtn;
        readonly VideoMarksModel marks = new VideoMarksModel();
        VideoMarksLayer marksLayer;
        VideoMarksTimeline timeline;
        StackPanel marksBar;
        TextBox markText;
        TextBlock markTimes, fadeLabel;
        List<Button> animBtns = new List<Button>();
        Slider fadeSlider;
        bool syncingMarks;
        Button annotateBtn, marksPlayBtn;

        public static void Open(string file)
        {
            if (!File.Exists(file)) return;
            var w = new VideoEditorWindow(file);
            w.Show();
            w.Activate();
        }

        VideoEditorWindow(string file)
        {
            path = file;
            Title = "Editor de video — Captura de L";
            Icon = AppInfo.IconImage;
            Width = 900; Height = 640; MinWidth = 620; MinHeight = 420;
            Background = Brushes.White;
            FontFamily = Theme.Font;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var root = new DockPanel();
            var bottom = new StackPanel { Margin = new Thickness(16, 8, 16, 14) };
            DockPanel.SetDock(bottom, Dock.Bottom);
            marksBar = BuildMarksBar();
            marksBar.Visibility = Visibility.Collapsed;
            bottom.Children.Add(marksBar);

            position = UI.Slider(0, 1, 0, v => { if (!syncing) player.Position = TimeSpan.FromSeconds(v); }, double.NaN);
            position.HorizontalAlignment = HorizontalAlignment.Stretch;
            bottom.Children.Add(position);

            var trimRow = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            trimRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            trimRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            trimRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            trimRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var l1 = UI.Text("Inicio", 12.5, null, Theme.TextSoft); l1.Margin = new Thickness(0, 0, 8, 0);
            trimRow.Children.Add(l1);
            startS = UI.Slider(0, 1, 0, v => { if (endS != null && v > endS.Value - 0.1) startS.Value = Math.Max(0, endS.Value - 0.1); UpdateTimes(); player.Position = TimeSpan.FromSeconds(startS.Value); }, double.NaN);
            startS.HorizontalAlignment = HorizontalAlignment.Stretch;
            Grid.SetColumn(startS, 1); trimRow.Children.Add(startS);
            var l2 = UI.Text("Final", 12.5, null, Theme.TextSoft); l2.Margin = new Thickness(16, 0, 8, 0);
            Grid.SetColumn(l2, 2); trimRow.Children.Add(l2);
            endS = UI.Slider(0, 1, 1, v => { if (v < startS.Value + 0.1) endS.Value = startS.Value + 0.1; UpdateTimes(); }, double.NaN);
            endS.HorizontalAlignment = HorizontalAlignment.Stretch;
            Grid.SetColumn(endS, 3); trimRow.Children.Add(endS);
            // Al recortar se apaga «Anotar»: así no se dibuja nada por accidente.
            startS.PreviewMouseLeftButtonDown += (s, e) => { if (marks != null && marks.Editing) ToggleAnnotate(); };
            endS.PreviewMouseLeftButtonDown += (s, e) => { if (marks != null && marks.Editing) ToggleAnnotate(); };
            bottom.Children.Add(trimRow);

            var actions = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            var left = new StackPanel { Orientation = Orientation.Horizontal };
            playBtn = UI.IconBtn("play", "Reproducir / pausa (Espacio)", TogglePlay, 18);
            left.Children.Add(playBtn);
            times = UI.Text("", 12.5, null, Theme.TextSoft);
            times.Margin = new Thickness(8, 0, 12, 0);
            left.Children.Add(times);
            left.Children.Add(UI.Switch(false, on => { mute = on; player.IsMuted = on; }));
            var ml = UI.Text("Sin audio", 12.5); ml.Margin = new Thickness(6, 0, 0, 0);
            left.Children.Add(ml);
            // Anotar: flechas, rectángulos y textos que aparecen entre dos segundos.
            annotateBtn = UI.Btn("Anotar", ToggleAnnotate, "Pill", "pencil");
            annotateBtn.Margin = new Thickness(14, 0, 0, 0);
            left.Children.Add(annotateBtn);
            actions.Children.Add(left);
            var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            right.Children.Add(UI.Btn("Copiar", () => Export("mp4", true), "Pill", "copy"));
            var gifB = UI.Btn("Guardar GIF", () => Export("gif", false), "Pill", "gif"); gifB.Margin = new Thickness(6, 0, 0, 0);
            right.Children.Add(gifB);
            var mp4B = UI.Btn("Guardar MP4", () => Export("mp4", false), "Primary", "save"); mp4B.Margin = new Thickness(6, 0, 0, 0);
            right.Children.Add(mp4B);
            DockPanel.SetDock(right, Dock.Right);
            actions.Children.Insert(0, right);
            bottom.Children.Add(actions);
            root.Children.Add(bottom);
            marks.TogglePlay = TogglePlay;
            marks.OpenEditor = m => OpenOverlayEditor(m);
            marksLayer = new VideoMarksLayer(marks);
            marksLayer.EditText += () => Dispatcher.BeginInvoke(new Action(() => { markText?.Focus(); markText?.SelectAll(); }));
            var stage = new Grid();
            stage.Children.Add(player);
            stage.Children.Add(marksLayer);
            root.Children.Add(new Border { Background = Theme.Brush(0x111114), Child = stage, Margin = new Thickness(16, 16, 16, 0), CornerRadius = new CornerRadius(10) });
            marks.Changed += () => { marksLayer.InvalidateVisual(); timeline?.InvalidateMeasure(); timeline?.InvalidateVisual(); SyncMarksBar(); };
            Content = root;

            player.MediaOpened += (s, e) =>
            {
                duration = player.NaturalDuration.HasTimeSpan ? player.NaturalDuration.TimeSpan.TotalSeconds : FFmpeg.Duration(path);
                position.Maximum = Math.Max(0.1, duration);
                startS.Maximum = Math.Max(0.1, duration);
                endS.Maximum = Math.Max(0.1, duration);
                endS.Value = duration;
                marks.Duration = Math.Max(0.1, duration);
                if (player.NaturalVideoWidth > 0) marks.VideoSize = new Size(player.NaturalVideoWidth, player.NaturalVideoHeight);
                UpdateTimes();
            };
            player.MediaEnded += (s, e) => { player.Pause(); playing = false; player.Position = TimeSpan.FromSeconds(startS.Value); UpdatePlayIcon(); };
            player.Source = new Uri(path);
            player.Play(); player.Pause();
            tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            tick.Tick += (s, e) =>
            {
                double now = player.Position.TotalSeconds;
                if (Math.Abs(now - marks.Current) > 0.001) { marks.Current = now; marksLayer.InvalidateVisual(); timeline?.InvalidateVisual(); }
                if (!playing) return;
                syncing = true;
                position.Value = player.Position.TotalSeconds;
                syncing = false;
                if (player.Position.TotalSeconds >= endS.Value) { player.Pause(); playing = false; UpdatePlayIcon(); }
                UpdateTimes();
            };
            tick.Start();
            KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Space && !(Keyboard.FocusedElement is TextBox)) { TogglePlay(); e.Handled = true; } };
            Closed += (s, e) => { tick.Stop(); player.Close(); };
        }

        bool syncing;

        void TogglePlay()
        {
            if (playing) { player.Pause(); playing = false; }
            else
            {
                if (player.Position.TotalSeconds >= endS.Value - 0.05 || player.Position.TotalSeconds < startS.Value) player.Position = TimeSpan.FromSeconds(startS.Value);
                player.Play(); playing = true;
            }
            UpdatePlayIcon();
        }

        void UpdatePlayIcon()
        {
            playBtn.Content = Icons.Make(playing ? "pause" : "play", 18);
            if (marksPlayBtn != null) marksPlayBtn.Content = Icons.Make(playing ? "pause" : "play", 16);
            marks.Playing = playing;
        }

        static string Fmt(double s) => $"{(int)(s / 60):00}:{s % 60:00.0}";
        void UpdateTimes()
        {
            if (times == null || startS == null || endS == null) return;
            times.Text = $"{Fmt(player.Position.TotalSeconds)}  ·  recorte {Fmt(startS.Value)} – {Fmt(endS.Value)}";
        }

        // ---------- Anotar ----------

        void ToggleAnnotate()
        {
            marks.Editing = !marks.Editing;
            marksBar.Visibility = marks.Editing ? Visibility.Visible : Visibility.Collapsed;
            annotateBtn.Background = marks.Editing ? Theme.AccentSoft : null;
            if (!marks.Editing) annotateBtn.ClearValue(BackgroundProperty);
            if (marks.Editing) { if (playing) TogglePlay(); marksLayer.Focus(); }
            marksLayer.InvalidateVisual();
        }

        void Seek(double t)
        {
            player.Position = TimeSpan.FromSeconds(t);
            marks.Current = t;
            syncing = true; position.Value = t; syncing = false;
            marksLayer.InvalidateVisual(); timeline?.InvalidateVisual();
            UpdateTimes();
        }

        StackPanel BuildMarksBar()
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            // Reproducir o pausar sin salir de «Anotar»: se anota en tiempo real.
            marksPlayBtn = UI.IconBtn("play", "Reproducir / pausa (Espacio)", TogglePlay, 16);
            marksPlayBtn.Margin = new Thickness(0, 0, 6, 0);
            row.Children.Add(marksPlayBtn);
            row.Children.Add(new Border { Width = 1, Height = 20, Background = Theme.Line, Margin = new Thickness(2, 4, 8, 4) });
            var kinds = new List<(VideoMarkKind k, string icon)> { (VideoMarkKind.Arrow, "arrow"), (VideoMarkKind.Rect, "rect"), (VideoMarkKind.Text, "text"), (VideoMarkKind.Zoom, "magnifier") };
            var kindBtns = new List<Button>();
            foreach (var (k, icon) in kinds)
            {
                var b = new Button { Width = 32, Height = 28, Margin = new Thickness(0, 0, 4, 0), Cursor = Cursors.Hand, Style = Theme.Style("IconBtn"), Content = Icons.Make(icon, 15), Tag = k };
                b.Click += (s, e) => { marks.Kind = k; foreach (var kb in kindBtns) kb.Background = (VideoMarkKind)kb.Tag == marks.Kind ? Theme.AccentSoft : Brushes.Transparent; };
                b.Background = k == marks.Kind ? Theme.AccentSoft : Brushes.Transparent;
                kindBtns.Add(b);
                row.Children.Add(b);
            }
            // Todas las herramientas del editor de imágenes (imágenes, sellos, fórmulas, formas…).
            var more = UI.Btn("Más herramientas", () => OpenOverlayEditor(null), "Pill", "pencil");
            more.Margin = new Thickness(4, 0, 0, 0);
            row.Children.Add(more);
            row.Children.Add(new Border { Width = 1, Height = 20, Background = Theme.Line, Margin = new Thickness(6, 4, 8, 4) });
            foreach (var h in VideoMarksModel.Colors)
            {
                var c = Theme.Hex(h);
                var dot = new Button { Width = 22, Height = 22, Margin = new Thickness(0, 3, 3, 3), Cursor = Cursors.Hand, Style = Theme.Style("IconBtn"),
                    Content = new System.Windows.Shapes.Ellipse { Width = 17, Height = 17, Fill = new SolidColorBrush(c), Stroke = Theme.Brush(0x000000, 50), StrokeThickness = 1 } };
                dot.Click += (s, e) => { marks.Color = c; var m = marks.SelectedMark; if (m != null) { m.Color = c; marks.Notify(); } };
                row.Children.Add(dot);
            }
            row.Children.Add(new Border { Width = 1, Height = 20, Background = Theme.Line, Margin = new Thickness(6, 4, 8, 4) });
            markText = new TextBox { Style = Theme.Style("Field"), Width = 180, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            markText.TextChanged += (s, e) => { var m = marks.SelectedMark; if (m != null && m.Kind == VideoMarkKind.Text && m.Text != markText.Text) { m.Text = markText.Text; marksLayer.InvalidateVisual(); } };
            row.Children.Add(markText);
            markTimes = UI.Text("", 11.5, null, Theme.TextSoft);
            markTimes.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(markTimes);
            var del = UI.IconBtn("trash", "Eliminar (Supr)", () => marks.DeleteSelected(), 15);
            del.Margin = new Thickness(6, 0, 0, 0);
            row.Children.Add(del);
            sp.Children.Add(row);
            // Entrada y salida (de la marca elegida, y de las que se hagan después).
            var animRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            var al = UI.Text("Entrada y salida", 12, FontWeights.Medium, Theme.TextSoft);
            al.VerticalAlignment = VerticalAlignment.Center; al.Margin = new Thickness(0, 0, 10, 0);
            animRow.Children.Add(al);
            foreach (var (an, title) in new[] { (VideoMarkAnim.None, "Sin efecto"), (VideoMarkAnim.Fade, "Desvanecer"), (VideoMarkAnim.Rise, "Subir suave") })
            {
                var ab = UI.Btn(title, () =>
                {
                    marks.Anim = an;
                    var m = marks.SelectedMark;
                    if (m != null) m.Anim = an;
                    marks.Notify();
                }, "Pill");
                ab.Tag = an;
                ab.Margin = new Thickness(0, 0, 4, 0);
                animBtns.Add(ab);
                animRow.Children.Add(ab);
            }
            fadeSlider = UI.Slider(0.1, 1.5, marks.FadeSeconds, v =>
            {
                if (syncingMarks) return;
                marks.FadeSeconds = v;
                var m = marks.SelectedMark;
                if (m != null) m.Fade = v;
                if (fadeLabel != null) fadeLabel.Text = v.ToString("0.0", CultureInfo.InvariantCulture) + " s";
                marksLayer?.InvalidateVisual();
            }, 140);
            fadeSlider.Margin = new Thickness(10, 0, 6, 0);
            fadeSlider.VerticalAlignment = VerticalAlignment.Center;
            animRow.Children.Add(fadeSlider);
            fadeLabel = UI.Text(marks.FadeSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s", 11.5, null, Theme.TextSoft);
            fadeLabel.VerticalAlignment = VerticalAlignment.Center;
            animRow.Children.Add(fadeLabel);
            sp.Children.Add(animRow);
            timeline = new VideoMarksTimeline(marks, Seek);
            sp.Children.Add(timeline);
            return sp;
        }

        void SyncMarksBar()
        {
            if (markText == null) return;
            var m = marks.SelectedMark;
            markText.Visibility = m != null && m.Kind == VideoMarkKind.Text ? Visibility.Visible : Visibility.Collapsed;
            if (m != null && m.Kind == VideoMarkKind.Text && markText.Text != m.Text) markText.Text = m.Text;
            markTimes.Text = m == null ? "" : $"{m.From.ToString("0.0", CultureInfo.InvariantCulture)} s – {m.To.ToString("0.0", CultureInfo.InvariantCulture)} s";
            var an = m?.Anim ?? marks.Anim;
            foreach (var ab in animBtns) ab.Background = (VideoMarkAnim)ab.Tag == an ? Theme.AccentSoft : null;
            foreach (var ab in animBtns) if ((VideoMarkAnim)ab.Tag != an) ab.ClearValue(BackgroundProperty);
            if (fadeSlider != null)
            {
                double fv = m?.Fade ?? marks.FadeSeconds;
                syncingMarks = true; fadeSlider.Value = fv; syncingMarks = false;
                fadeSlider.IsEnabled = an != VideoMarkAnim.None;
                fadeLabel.Text = fv.ToString("0.0", CultureInfo.InvariantCulture) + " s";
            }
        }

        /// <summary>Más herramientas: el editor de imágenes sobre el fotograma actual; lo dibujado entra al video como una marca.</summary>
        async void OpenOverlayEditor(VideoMark existing)
        {
            if (playing) TogglePlay();
            double t = existing?.From ?? marks.Current;
            var tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Captura de L", "fotograma-" + Guid.NewGuid().ToString("N") + ".png");
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(tmp));
            var r = await FFmpeg.RunAsync($"-hide_banner -y -ss {t.ToString("0.###", CultureInfo.InvariantCulture)} -i \"{path}\" -frames:v 1 \"{tmp}\"");
            if (r.code != 0 || !File.Exists(tmp)) { HUD.Toast("No se pudo tomar el fotograma", "close"); return; }
            var frame = Imaging.Load(tmp);
            try { File.Delete(tmp); } catch { }
            if (frame == null) { HUD.Toast("No se pudo tomar el fotograma", "close"); return; }
            // Si ya se había movido, lo dibujado vuelve a su lugar real para editarlo.
            var anns = (existing?.LayerAnnotations ?? new List<Annotation>()).Select(x => x.Clone()).ToList();
            if (existing != null) foreach (var x in anns) x.Move(existing.Start.X, existing.Start.Y);
            EditorWindow.OpenOverlay(frame, anns, em =>
            {
                var drawn = em.Annotations.Where(x => !x.Hidden).ToList();
                if (drawn.Count == 0)
                {
                    if (existing != null) { marks.Selected = existing.Id; marks.DeleteSelected(); }
                    return;
                }
                var overlay = em.RenderOverlay();
                var box = drawn[0].Bounds();
                foreach (var x in drawn) box.Union(x.Bounds());
                box.Inflate(40, 40);
                box.Intersect(new Rect(0, 0, overlay.PixelWidth, overlay.PixelHeight));
                if (existing != null)
                {
                    existing.Layer = overlay; existing.LayerBox = box; existing.LayerAnnotations = drawn; existing.Start = new Point(0, 0); existing.End = new Point(0, 0);
                    marks.Notify();
                }
                else
                {
                    marks.Add(new VideoMark { Kind = VideoMarkKind.Layer, Color = marks.Color, From = t, To = Math.Min(marks.Duration, t + 3), Anim = marks.Anim, Fade = marks.FadeSeconds,
                        Layer = overlay, LayerBox = box, LayerAnnotations = drawn });
                }
                if (!marks.Editing) ToggleAnnotate();
                Activate();
            });
        }

        async void Export(string fmt, bool copy)
        {
            double a = startS.Value, b = endS.Value;
            string ci(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            string name = FileNames.Next(fmt == "gif" ? "GIF de L" : "Grabación de L");
            string dir = copy ? System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Captura de L") : Settings.Current.SaveFolder;
            Directory.CreateDirectory(dir);
            string outPath = FileNames.Unique(dir, name, "." + fmt);
            HUD.Toast("Exportando…", "video", null, 1.4);
            string result;
            if (marks.Marks.Count > 0)
            {
                // Con anotaciones: primero un MP4 con ellas; el GIF sale de ese MP4.
                string mp4 = fmt == "gif" ? System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Captura de L", "marcas-" + Guid.NewGuid().ToString("N") + ".mp4") : outPath;
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(mp4));
                result = await marks.Export(path, mp4, a, b, mute);
                if (result != null && fmt == "gif")
                {
                    result = await System.Threading.Tasks.Task.Run(() => FFmpeg.Gif(mp4, outPath, Math.Max(5, Settings.Current.GifFps), Math.Max(200, Settings.Current.GifMaxWidth)));
                    try { File.Delete(mp4); } catch { }
                }
            }
            else if (fmt == "gif")
                result = await System.Threading.Tasks.Task.Run(() => FFmpeg.Gif(path, outPath, Math.Max(5, Settings.Current.GifFps), Math.Max(200, Settings.Current.GifMaxWidth), a, b));
            else
            {
                string audio = mute ? "-an" : "-c:a aac -b:a 160k";
                var r = await FFmpeg.RunAsync($"-hide_banner -y -ss {ci(a)} -to {ci(b)} -i \"{path}\" {FFmpeg.EncoderArgs()} {audio} \"{outPath}\"");
                result = r.code == 0 && File.Exists(outPath) ? outPath : null;
            }
            if (result == null) { HUD.Toast("No se pudo exportar", "close"); return; }
            if (copy)
            {
                try
                {
                    var data = new DataObject();
                    data.SetFileDropList(new System.Collections.Specialized.StringCollection { result });
                    Clipboard.SetDataObject(data, true);
                    HUD.Toast("Copiado al portapapeles", "copy");
                }
                catch { }
            }
            else
            {
                History.Shared.AddFile(result, fmt == "gif" ? "GIF" : "Video");
                HUD.Toast("Guardado", "save", System.IO.Path.GetFileName(result));
            }
        }
    }
}
