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
    /// <summary>Editor de video: cortar, recortar, mover trozos (con imán), anotar, quitar el audio y exportar a MP4 o GIF.</summary>
    public class VideoEditorWindow : Window
    {
        readonly string path;
        readonly MediaElement player = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Stop, Stretch = Stretch.Uniform };
        readonly TextBlock times;
        readonly DispatcherTimer tick;
        double duration;
        bool playing, mute;
        Button playBtn;
        readonly VideoMarksModel marks = new VideoMarksModel();
        readonly VideoCutModel cut = new VideoCutModel();
        VideoMarksLayer marksLayer;
        VideoTimelineView timeline;
        System.Windows.Shapes.Rectangle dipRect;
        Button speedBtn;
        // Música de fondo: se escucha con su propio reproductor, al compás del video.
        readonly MediaPlayer musicPlayer = new MediaPlayer();
        string musicLoaded;
        bool musicPlaying;
        StackPanel musicVol;
        Slider musicSlider;
        TextBlock musicPct, muteLabel;
        bool syncingMusic;
        StackPanel marksBar;
        TextBox markText;
        TextBlock markTimes, fadeLabel;
        List<Button> kindBtns = new List<Button>();
        Slider fadeSlider, fadeOutSlider;
        Button animInBtn, animOutBtn;
        TextBlock inName, outName, fadeOutLabel;
        bool syncingMarks;
        Button annotateBtn, cutBtn, trimBtn, magnetBtn;
        // Reproducción por trozos: en qué trozo va (-1 = en un hueco negro) y desde cuándo corre el hueco.
        int curSeg = -1, nextSeg = -1;
        double gapT0;
        readonly System.Diagnostics.Stopwatch gapClock = new System.Diagnostics.Stopwatch();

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
            Width = 1000; Height = 720; MinWidth = 820; MinHeight = 480;
            Background = Brushes.White;
            FontFamily = Theme.Font;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var root = new DockPanel();
            var bottom = new StackPanel { Margin = new Thickness(16, 8, 16, 14) };
            DockPanel.SetDock(bottom, Dock.Bottom);

            // Barra de la línea de tiempo: reproducir, tiempo, cortar, recortar, imán y zoom.
            var tbar = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var tl = new StackPanel { Orientation = Orientation.Horizontal };
            playBtn = UI.IconBtn("play", "Reproducir / pausa (Espacio)", TogglePlay, 18);
            tl.Children.Add(playBtn);
            times = UI.Text("", 12, null, Theme.TextSoft);
            times.Margin = new Thickness(8, 0, 0, 0);
            tl.Children.Add(times);
            var tr = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            cutBtn = UI.Btn("Cortar", CutAtPlayhead, "Pill", "scissors");
            UI.Tip(cutBtn, "Cortar en el cabezal (Ctrl+T)");
            magnetBtn = UI.Btn("Imán", () => { cut.Magnet = !cut.Magnet; SyncTools(); }, "Pill", "magnet");
            magnetBtn.Margin = new Thickness(6, 0, 0, 0);
            var freezeBtn = UI.Btn("Congelar", FreezeAtPlayhead, "Pill", "snowflake");
            freezeBtn.Margin = new Thickness(6, 0, 0, 0);
            var transBtn = UI.Btn("Transición", AddTransition, "Pill", "transition");
            transBtn.Margin = new Thickness(6, 0, 0, 0);
            // Velocidad del tramo elegido (×0.5 … ×4).
            speedBtn = UI.Btn("Velocidad ×1  ▾", () => { }, "Pill");
            speedBtn.Margin = new Thickness(6, 0, 0, 0);
            speedBtn.Click += (s, e) =>
            {
                var menu = new ContextMenu();
                var cur = cut.Segments.FirstOrDefault(x => x.Id == cut.Selected)?.Speed ?? 1;
                foreach (var v in VideoCutModel.Speeds)
                {
                    var sv = v;
                    var mi = new MenuItem { Header = "×" + VideoCutModel.SpeedText(sv), IsCheckable = true, IsChecked = Math.Abs(sv - cur) < 0.001 };
                    mi.Click += (s2, e2) => { cut.SetSpeed(sv); Refresh(); };
                    menu.Items.Add(mi);
                }
                menu.PlacementTarget = speedBtn;
                menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                menu.IsOpen = true;
            };
            magnetBtn.Margin = new Thickness(6, 0, 0, 0);
            // Música de fondo: se elige un archivo de audio; su volumen se cambia aquí y en la pista se mueve y recorta.
            var musicBtn = UI.Btn("Música", ImportMusic, "Pill", "music");
            musicBtn.Margin = new Thickness(6, 0, 0, 0);
            musicVol = new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed, Margin = new Thickness(6, 0, 0, 0) };
            musicSlider = UI.Slider(0, 1, 0.8, v => SetMusicVolume(v), 80);
            musicPct = UI.Text("80%", 11.5, null, Theme.TextSoft);
            musicPct.Width = 34; musicPct.Margin = new Thickness(4, 0, 0, 0);
            musicVol.Children.Add(musicSlider);
            musicVol.Children.Add(musicPct);
            musicVol.Children.Add(UI.IconBtn("close", "", () => { cut.MusicSelected = true; cut.DeleteSelected(); Refresh(); }, 13));
            tr.Children.Add(cutBtn); tr.Children.Add(freezeBtn); tr.Children.Add(transBtn); tr.Children.Add(speedBtn); tr.Children.Add(musicBtn); tr.Children.Add(musicVol); tr.Children.Add(magnetBtn);
            tr.Children.Add(new Border { Width = 1, Height = 20, Background = Theme.Line, Margin = new Thickness(10, 4, 6, 4) });
            tr.Children.Add(UI.IconBtn("zoomout", "", () => timeline.ZoomStep(1 / 1.6), 16));
            tr.Children.Add(UI.IconBtn("magnifier", "", () => timeline.ZoomStep(1.6), 16));
            tr.Children.Add(UI.IconBtn("widen", "", () => timeline.Fit(), 16));
            DockPanel.SetDock(tr, Dock.Right);
            tbar.Children.Add(tr);
            tbar.Children.Add(tl);
            bottom.Children.Add(tbar);

            timeline = new VideoTimelineView(cut, marks) { Margin = new Thickness(-8, 0, -8, 0) };
            timeline.Seek = Seek;
            bottom.Children.Add(timeline);

            marksBar = BuildMarksBar();
            // Las herramientas de anotar siempre a mano («Anotar» siempre activo).
            marks.Editing = true;
            marksBar.Margin = new Thickness(0, 10, 0, 0);
            bottom.Children.Add(marksBar);

            var actions = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            var left = new StackPanel { Orientation = Orientation.Horizontal };
            var sw = UI.Switch(false, on => { mute = on; player.IsMuted = on; });
            left.Children.Add(sw);
            var ml = UI.Text("Sin audio", 12.5); ml.Margin = new Thickness(6, 0, 0, 0);
            muteLabel = ml;
            left.Children.Add(ml);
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
            var stage = new Grid { ClipToBounds = true };
            stage.Children.Add(player);
            // Negro de las transiciones (fundido), encima del video y debajo de las anotaciones.
            dipRect = new System.Windows.Shapes.Rectangle { Fill = Brushes.Black, Opacity = 0, IsHitTestVisible = false };
            stage.Children.Add(dipRect);
            stage.Children.Add(marksLayer);
            stage.SizeChanged += (s, e) => UpdateZoom();
            root.Children.Add(new Border { Background = Theme.Brush(0x111114), Child = stage, Margin = new Thickness(16, 16, 16, 0), CornerRadius = new CornerRadius(10) });
            marks.Changed += Refresh;
            cut.Committed += () => { marks.Duration = cut.Total; Seek(Math.Min(marks.Current, cut.Total)); SyncTools(); };
            Content = root;

            player.MediaOpened += (s, e) =>
            {
                if (player.NaturalVideoWidth > 0) marks.VideoSize = new Size(player.NaturalVideoWidth, player.NaturalVideoHeight);
                InitMedia(player.NaturalDuration.HasTimeSpan ? player.NaturalDuration.TimeSpan.TotalSeconds : FFmpeg.Duration(path), Size.Empty);
            };
            // La duración y el tamaño también se leen del archivo (por si el reproductor tarda o no abre).
            System.Threading.Tasks.Task.Run(() => (FFmpeg.Duration(path), VideoCutModel.ProbeSize(path)))
                .ContinueWith(t => Dispatcher.BeginInvoke(new Action(() => { if (t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion) InitMedia(t.Result.Item1, t.Result.Item2); })));
            player.MediaEnded += (s, e) => { if (playing) Advance(); };
            player.Source = new Uri(path);
            player.Play(); player.Pause();
            tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
            tick.Tick += (s, e) => PlayTick();
            tick.Start();
            PreviewKeyDown += OnKeys;
            SourceInitialized += (s, e) =>
            {
                // Rueda horizontal del mouse (la del pulgar del MX Master): zoom de la línea de tiempo.
                var src = System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(this).Handle);
                src?.AddHook(WndProc);
            };
            Closed += (s, e) => { tick.Stop(); player.Close(); musicPlayer.Close(); };
            player.Volume = 1;
            SyncTools();
        }

        /// <summary>Al abrir: un solo trozo con todo el video, y sus miniaturas.</summary>
        void InitMedia(double d, Size size)
        {
            if (!size.IsEmpty && size.Width > 0 && marks.VideoSize == new Size(1920, 1080)) marks.VideoSize = size;
            if (cut.Segments.Count > 0 || d <= 0 || double.IsNaN(d)) return;
            duration = Math.Max(0.1, d);
            cut.Reset(duration);
            marks.Duration = duration;
            curSeg = 0;
            Refresh();
            _ = cut.LoadThumbs(path, duration, () => Dispatcher.BeginInvoke(new Action(() => timeline.InvalidateVisual())));
        }

        IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_MOUSEHWHEEL = 0x020E;
            if (msg == WM_MOUSEHWHEEL && timeline != null && timeline.IsVisible)
            {
                int delta = (short)((long)wParam >> 16 & 0xFFFF);
                long lp = (long)lParam;
                var screen = new Point((short)(lp & 0xFFFF), (short)(lp >> 16 & 0xFFFF));
                var p = timeline.PointFromScreen(screen);
                if (p.X >= 0 && p.Y >= 0 && p.X <= timeline.ActualWidth && p.Y <= timeline.ActualHeight)
                {
                    timeline.HorizontalWheel(delta, p);
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        /// <summary>Teclas del editor de video (solo aquí): Ctrl+W cierra, Ctrl+T corta, Esc apaga la herramienta (nunca cierra).</summary>
        void OnKeys(object sender, KeyEventArgs e)
        {
            bool typing = Keyboard.FocusedElement is TextBox;
            var mods = Keyboard.Modifiers;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (mods == ModifierKeys.Control)
            {
                if (key == Key.W) { Close(); e.Handled = true; return; }
                if (key == Key.T) { CutAtPlayhead(); e.Handled = true; return; }
                if (key == Key.C && !typing) { CopySelection(); e.Handled = true; return; }
                if (key == Key.V && !typing) { Paste(); e.Handled = true; return; }
                if (key == Key.Z && !typing) { cut.Undo(); e.Handled = true; return; }
                return;
            }
            if (key == Key.Escape)
            {
                if (typing) marksLayer.Focus();
                Escape();
                e.Handled = true;
                return;
            }
            if (typing || mods != ModifierKeys.None) return;
            if (key == Key.Space) { TogglePlay(); e.Handled = true; }
            else if (key == Key.Delete || key == Key.Back) { if (marks.Selected != null) marks.DeleteSelected(); else cut.DeleteSelected(); Refresh(); e.Handled = true; }
        }

        /// <summary>Congela el cuadro que está en el cabezal por 3 s (para anotar sobre él); se alarga o acorta jalando sus bordes.</summary>
        void FreezeAtPlayhead()
        {
            double t = marks.Current;
            var src = cut.SourceTime(t) ?? cut.SourceTime(Math.Max(0, t - 0.05));
            if (src == null) { System.Media.SystemSounds.Beep.Play(); return; }
            cut.Freeze(t, src.Value);
            timeline.Flash(t);
            Refresh();
        }

        /// <summary>Transición suave en la unión de tramos más cercana al cabezal.</summary>
        void AddTransition()
        {
            if (!cut.AddTransition(marks.Current)) HUD.Toast("Primero corta el video (Ctrl+T) para tener dos tramos", "scissors", null, 2);
            Refresh();
        }

        /// <summary>Ctrl+T o las tijeras: corta el video justo en el cabezal.</summary>
        void CutAtPlayhead()
        {
            double t = marks.Current;
            if (cut.Cut(t)) timeline.Flash(t); else System.Media.SystemSounds.Beep.Play();
            Refresh();
        }

        // Lo copiado con Ctrl+C: un trozo del video o una anotación.
        VideoSegment clipSeg;
        VideoMark clipMark;

        /// <summary>Ctrl+C: copia la anotación o el trozo elegido.</summary>
        void CopySelection()
        {
            var m = marks.SelectedMark;
            var s = cut.Segments.FirstOrDefault(x => x.Id == cut.Selected);
            if (m != null) { clipMark = m.Copy(); clipSeg = null; }
            else if (s != null) { clipSeg = s.Copy(); clipMark = null; }
            else { System.Media.SystemSounds.Beep.Play(); return; }
            HUD.Toast("Copiado", "copy", null, 1.0);
        }

        /// <summary>Ctrl+V: pega lo copiado en el cabezal (un trozo se mete ahí y lo que sigue se corre).</summary>
        void Paste()
        {
            double t = marks.Current;
            if (clipMark != null)
            {
                var m = clipMark.Copy();
                double len = m.To - m.From;
                m.Id = Guid.NewGuid();
                m.From = t;
                m.To = Math.Min(Math.Max(t + 0.2, marks.Duration), t + len);
                marks.Add(m);
                marks.Selected = m.Id;
            }
            else if (clipSeg != null) { cut.Insert(clipSeg, t); timeline.Flash(t); }
            else { System.Media.SystemSounds.Beep.Play(); return; }
            Refresh();
        }

        /// <summary>Esc: apaga la herramienta (de anotar y de la línea de tiempo) y quita la selección.</summary>
        void Escape()
        {
            marks.Kind = null;
            cut.Tool = TimelineTool.None;
            marks.Selected = null;
            cut.Selected = null;
            cut.SelectedTransition = null;
            cut.MusicSelected = false;
            SyncTools();
            Refresh();
        }

        /// <summary>Cortar o Recortar: otro clic (o Esc) la apaga. Mientras están activas no se anota.</summary>
        void ToggleTool(TimelineTool k)
        {
            cut.Tool = cut.Tool == k ? TimelineTool.None : k;
            if (cut.Tool != TimelineTool.None) marks.Kind = null;
            SyncTools();
            Refresh();
        }

        void SyncTools()
        {
            void On(Button b, bool on) { if (b == null) return; if (on) b.Background = Theme.AccentSoft; else b.ClearValue(BackgroundProperty); }
            On(magnetBtn, cut.Magnet);
            foreach (var kb in kindBtns) kb.Background = marks.Kind != null && (VideoMarkKind)kb.Tag == marks.Kind ? Theme.AccentSoft : Brushes.Transparent;
        }

        void Refresh()
        {
            if (dipRect != null) dipRect.Opacity = cut.Dip(marks.Current);
            if (speedBtn != null)
            {
                var ss = cut.Segments.FirstOrDefault(x => x.Id == cut.Selected);
                speedBtn.Content = "Velocidad ×" + VideoCutModel.SpeedText(ss?.Speed ?? 1) + "  ▾";
                speedBtn.IsEnabled = ss != null && ss.FreezeAt == null;
            }
            if (musicVol != null)
            {
                musicVol.Visibility = cut.Music != null ? Visibility.Visible : Visibility.Collapsed;
                if (cut.Music != null)
                {
                    syncingMusic = true;
                    musicSlider.Value = cut.Music.Volume;
                    syncingMusic = false;
                    musicPct.Text = (int)Math.Round(cut.Music.Volume * 100) + "%";
                }
                if (muteLabel != null) muteLabel.Text = cut.Music == null ? "Sin audio" : "Sin audio del video";
            }
            SyncMusic();
            marksLayer?.InvalidateVisual();
            timeline?.InvalidateMeasure();
            timeline?.InvalidateVisual();
            SyncMarksBar();
            UpdateZoom();
            UpdateTimes();
        }

        /// <summary>Vista previa del zoom: entre sus dos tiempos se ve ampliado de verdad (como saldrá al exportar).</summary>
        void UpdateZoom()
        {
            // La cámara se acerca, se mueve y se aleja suave; mientras se ajusta un zoom se ve su marco.
            // El zoom siempre se ve al pasar por él (elegido o no). Solo con la herramienta Zoom en pausa,
            // o mientras se jala su marco, se ve el marco para ajustarlo.
            // Mirando el video (reproduciendo o moviendo el cabezal) el zoom se ve ampliado; al tocar el video
            // con la herramienta Zoom se ve su marco para ajustarlo.
            bool editingZoom = (marks.Editing && marks.Kind == VideoMarkKind.Zoom && !playing && !marks.PreviewZoom) || marks.AdjustingZoom;
            Guid? skip = null;
            var z = marks.Marks.LastOrDefault(m => m.Kind == VideoMarkKind.Zoom && marks.Visible(m));
            marks.ZoomPreviewing = editingZoom ? null : z?.Id;
            double W = player.ActualWidth, H = player.ActualHeight, vw = marks.VideoSize.Width, vh = marks.VideoSize.Height;
            var zr = editingZoom ? new Rect(0, 0, vw, vh) : marks.Camera(marks.Current, skip);
            if (zr.Width >= vw - 0.5 || W <= 0 || H <= 0 || vw <= 0 || vh <= 0) { player.RenderTransform = Transform.Identity; player.Clip = null; return; }
            double k = Math.Min(W / vw, H / vh);
            var vr = new Rect((W - vw * k) / 2, (H - vh * k) / 2, vw * k, vh * k);
            double sc = vw / Math.Max(1, zr.Width);
            var m2 = Matrix.Identity;
            m2.Translate(-(vr.X + zr.X * k), -(vr.Y + zr.Y * k));
            m2.Scale(sc, sc);
            m2.Translate(vr.X, vr.Y);
            player.RenderTransform = new MatrixTransform(m2);
            player.Clip = new RectangleGeometry(new Rect(vr.X + zr.X * k, vr.Y + zr.Y * k, zr.Width * k, zr.Height * k));
        }

        // ---------- Música de fondo ----------

        /// <summary>Elige un archivo de audio (de la PC) como música de fondo; si ya había, la cambia.</summary>
        void ImportMusic()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Elige la música de fondo",
                Filter = "Audio|*.mp3;*.m4a;*.aac;*.wav;*.wma;*.ogg;*.flac;*.opus|Todos los archivos|*.*",
            };
            if (dlg.ShowDialog(this) != true) return;
            _ = LoadMusic(dlg.FileName);
        }

        async System.Threading.Tasks.Task LoadMusic(string file)
        {
            double d = await System.Threading.Tasks.Task.Run(() => FFmpeg.Duration(file));
            bool hasAudio = await System.Threading.Tasks.Task.Run(() => VideoCutModel.HasAudio(file));
            if (!hasAudio || double.IsNaN(d) || d < 0.3) { HUD.Toast("Ese archivo no tiene audio", "close"); return; }
            var old = cut.Music;
            cut.Snapshot();
            var m = new VideoMusic { Path = file, Duration = d, SrcEnd = Math.Min(d, Math.Max(0.5, cut.Total)) };
            if (old != null) { m.Volume = old.Volume; m.Position = old.Position; m.SrcEnd = Math.Min(d, Math.Max(0.5, cut.Total - old.Position)); }
            cut.Music = m;
            cut.MusicSelected = true; cut.Selected = null; cut.SelectedTransition = null; marks.Selected = null;
            cut.Commit();
            Refresh();
            if (cut.MusicPeaksPath != file)
            {
                var peaks = await System.Threading.Tasks.Task.Run(() => VideoCutModel.ReadPeaks(file));
                cut.MusicPeaks = peaks; cut.MusicPeaksPath = file;
                timeline.InvalidateVisual();
            }
        }

        void SetMusicVolume(double v)
        {
            if (syncingMusic || cut.Music == null) return;
            cut.Music.Volume = Math.Max(0, Math.Min(1, v));
            Refresh();
        }

        /// <summary>La música suena (o calla) al compás de lo que se ve, con su volumen y sus fundidos.</summary>
        void SyncMusic()
        {
            var m = cut.Music;
            if (m == null)
            {
                if (musicLoaded != null) { musicPlayer.Stop(); musicPlayer.Close(); musicLoaded = null; musicPlaying = false; }
                return;
            }
            if (musicLoaded != m.Path) { musicPlayer.Open(new Uri(m.Path)); musicLoaded = m.Path; musicPlaying = false; }
            double t = marks.Current;
            bool inside = t >= m.Position && t < m.VisibleEnd(cut.Total);
            if (playing && inside)
            {
                double want = m.SrcStart + (t - m.Position);
                musicPlayer.Volume = m.VolumeAt(t, cut.Total);
                if (!musicPlaying || Math.Abs(musicPlayer.Position.TotalSeconds - want) > 0.3)
                    musicPlayer.Position = TimeSpan.FromSeconds(want);
                if (!musicPlaying) { musicPlayer.Play(); musicPlaying = true; }
            }
            else if (musicPlaying) { musicPlayer.Pause(); musicPlaying = false; }
        }

        // ---------- Reproducción por trozos ----------

        /// <summary>Ir al segundo t de la línea de tiempo (en un hueco se ve negro).</summary>
        void Seek(double t)
        {
            t = Math.Max(0, Math.Min(cut.Total, t));
            marks.Current = t;
            int i = cut.SegmentAt(t);
            if (i >= 0) EnterSegment(i, t);
            else
            {
                curSeg = -1;
                nextSeg = cut.Segments.FindIndex(x => x.Position >= t);
                player.Opacity = 0;
                if (nextSeg >= 0) player.Position = TimeSpan.FromSeconds(cut.Segments[nextSeg].SrcStart);
                player.Pause();
                gapT0 = t; gapClock.Restart();
            }
            Refresh();
        }

        /// <summary>Entra a un trozo en el segundo t: con su velocidad, o quieto si es una imagen congelada.</summary>
        void EnterSegment(int i, double t)
        {
            var sg = cut.Segments[i];
            curSeg = i; nextSeg = -1;
            player.Opacity = 1;
            if (sg.FreezeAt is double fz)
            {
                player.Pause();
                player.Position = TimeSpan.FromSeconds(fz);
                gapT0 = t; gapClock.Restart();
            }
            else
            {
                player.SpeedRatio = sg.Speed;
                player.Position = TimeSpan.FromSeconds(sg.SrcStart + (t - sg.Position) * sg.Speed);
                if (playing) player.Play();
            }
        }

        /// <summary>Terminó un trozo: sigue el siguiente (o un hueco negro, o el final).</summary>
        void Advance()
        {
            var cur = curSeg >= 0 && curSeg < cut.Segments.Count ? cut.Segments[curSeg] : null;
            double end = cur?.End ?? marks.Current;
            int j = cut.Segments.FindIndex(x => x.Position >= end - 0.001 && (cur == null || x.Id != cur.Id));
            if (j < 0) { player.Pause(); playing = false; marks.Current = cut.Total; UpdatePlayIcon(); Refresh(); return; }
            var nx = cut.Segments[j];
            if (nx.Position > end + 0.02)
            {
                curSeg = -1; nextSeg = j;
                player.Pause(); player.Opacity = 0;
                player.Position = TimeSpan.FromSeconds(nx.SrcStart);
                gapT0 = end; gapClock.Restart();
            }
            else EnterSegment(j, nx.Position);
        }

        void PlayTick()
        {
            if (!playing) return;
            if (curSeg >= 0 && curSeg < cut.Segments.Count)
            {
                var sg = cut.Segments[curSeg];
                if (sg.FreezeAt != null)
                {
                    marks.Current = Math.Min(sg.End, gapT0 + gapClock.Elapsed.TotalSeconds);
                    if (marks.Current >= sg.End - 0.001) Advance();
                }
                else
                {
                    double src = player.Position.TotalSeconds;
                    marks.Current = Math.Min(sg.End, sg.Position + Math.Max(0, src - sg.SrcStart) / sg.Speed);
                    if (src >= sg.SrcEnd - 0.03 * sg.Speed) Advance();
                }
            }
            else
            {
                marks.Current = gapT0 + gapClock.Elapsed.TotalSeconds;
                if (nextSeg >= 0 && nextSeg < cut.Segments.Count && marks.Current >= cut.Segments[nextSeg].Position)
                    EnterSegment(nextSeg, cut.Segments[nextSeg].Position);
                else if (nextSeg < 0 && marks.Current >= cut.Total) { playing = false; marks.Current = cut.Total; UpdatePlayIcon(); }
            }
            timeline.Follow();
            Refresh();
        }

        void TogglePlay()
        {
            marks.PreviewZoom = true;
            if (playing) { player.Pause(); playing = false; gapClock.Stop(); SyncMusic(); }
            else
            {
                if (marks.Current >= cut.Total - 0.05) Seek(0);
                playing = true;
                bool still = curSeg < 0 || (curSeg < cut.Segments.Count && cut.Segments[curSeg].FreezeAt != null);
                if (!still) player.Play(); else { gapT0 = marks.Current; gapClock.Restart(); }
            }
            UpdatePlayIcon();
        }

        void UpdatePlayIcon()
        {
            playBtn.Content = Icons.Make(playing ? "pause" : "play", 18);
            marks.Playing = playing;
        }

        static string Fmt(double s) => $"{(int)(s / 60)}:{(s % 60).ToString("00.0", CultureInfo.InvariantCulture)}";
        void UpdateTimes()
        {
            if (times == null) return;
            times.Text = $"{Fmt(marks.Current)} / {Fmt(cut.Total)}";
        }

        // ---------- Anotar ----------

        void ToggleAnnotate()
        {
            marks.Editing = !marks.Editing;
            marksBar.Visibility = marks.Editing ? Visibility.Visible : Visibility.Collapsed;
            if (marks.Editing) { cut.Tool = TimelineTool.None; if (playing) TogglePlay(); marksLayer.Focus(); }
            else marks.Kind = null;
            SyncTools();
            Refresh();
        }

        StackPanel BuildMarksBar()
        {
            var sp = new StackPanel();
            var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            var kinds = new List<(VideoMarkKind k, string icon)> { (VideoMarkKind.Arrow, "arrow"), (VideoMarkKind.Rect, "rect"), (VideoMarkKind.Text, "text"), (VideoMarkKind.Zoom, "magnifier") };
            foreach (var (k, icon) in kinds)
            {
                var b = new Button { Width = 32, Height = 28, Margin = new Thickness(0, 0, 4, 0), Cursor = Cursors.Hand, Style = Theme.Style("IconBtn"), Content = Icons.Make(icon, 15), Tag = k };
                // Otro clic en la misma herramienta la apaga (Esc también).
                b.Click += (s, e) => { marks.Kind = marks.Kind == k ? (VideoMarkKind?)null : k; SyncTools(); Refresh(); };
                b.Background = Brushes.Transparent;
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
            // Entrada y salida, cada una con su efecto y su tiempo (de la marca elegida, y de las que se hagan después).
            // En el zoom: cuánto tarda en acercarse y en alejarse (en medio la imagen queda fija con zoom).
            var animRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            inName = UI.Text("Entrada", 12, FontWeights.Medium, Theme.TextSoft); inName.Margin = new Thickness(0, 0, 6, 0); inName.VerticalAlignment = VerticalAlignment.Center;
            animRow.Children.Add(inName);
            animInBtn = EffectPicker(true);
            animRow.Children.Add(animInBtn);
            fadeSlider = UI.Slider(0.1, 3, marks.FadeSeconds, v =>
            {
                if (syncingMarks) return;
                marks.FadeSeconds = v;
                var m = marks.SelectedMark;
                if (m != null) m.Fade = v;
                Refresh();
            }, 110);
            animRow.Children.Add(fadeSlider);
            fadeLabel = UI.Text("", 11.5, null, Theme.TextSoft); fadeLabel.Margin = new Thickness(6, 0, 0, 0);
            animRow.Children.Add(fadeLabel);
            outName = UI.Text("Salida", 12, FontWeights.Medium, Theme.TextSoft); outName.Margin = new Thickness(16, 0, 6, 0); outName.VerticalAlignment = VerticalAlignment.Center;
            animRow.Children.Add(outName);
            animOutBtn = EffectPicker(false);
            animRow.Children.Add(animOutBtn);
            fadeOutSlider = UI.Slider(0.1, 3, marks.FadeOutSeconds, v =>
            {
                if (syncingMarks) return;
                marks.FadeOutSeconds = v;
                var m = marks.SelectedMark;
                if (m != null) m.FadeOut = v;
                Refresh();
            }, 110);
            animRow.Children.Add(fadeOutSlider);
            fadeOutLabel = UI.Text("", 11.5, null, Theme.TextSoft); fadeOutLabel.Margin = new Thickness(6, 0, 0, 0);
            animRow.Children.Add(fadeOutLabel);
            sp.Children.Add(animRow);
            return sp;
        }

        /// <summary>Botón con el efecto elegido; al hacer clic se despliegan todos los efectos.</summary>
        Button EffectPicker(bool isIn)
        {
            var b = UI.Btn("Desvanecer", () => { }, "Pill");
            b.Margin = new Thickness(0, 0, 6, 0);
            b.MinWidth = 140;
            b.Click += (s, e) =>
            {
                var menu = new ContextMenu();
                var cur = isIn ? (marks.SelectedMark?.AnimIn ?? marks.AnimIn) : (marks.SelectedMark?.AnimOut ?? marks.AnimOut);
                foreach (var a in VideoMarkAnims.All)
                {
                    var an = a;
                    var mi = new MenuItem { Header = an.Title(), IsCheckable = true, IsChecked = an == cur };
                    mi.Click += (s2, e2) =>
                    {
                        var m = marks.SelectedMark;
                        if (isIn) { marks.AnimIn = an; if (m != null) m.AnimIn = an; }
                        else { marks.AnimOut = an; if (m != null) m.AnimOut = an; }
                        marks.Notify();
                    };
                    menu.Items.Add(mi);
                }
                menu.PlacementTarget = b;
                menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                menu.IsOpen = true;
            };
            return b;
        }

        void SyncMarksBar()
        {
            if (markText == null) return;
            var m = marks.SelectedMark;
            markText.Visibility = m != null && m.Kind == VideoMarkKind.Text ? Visibility.Visible : Visibility.Collapsed;
            if (m != null && m.Kind == VideoMarkKind.Text && markText.Text != m.Text) markText.Text = m.Text;
            markTimes.Text = m == null ? "" : $"{m.From.ToString("0.0", CultureInfo.InvariantCulture)} s – {m.To.ToString("0.0", CultureInfo.InvariantCulture)} s";
            var aIn = m?.AnimIn ?? marks.AnimIn; var aOut = m?.AnimOut ?? marks.AnimOut;
            if (fadeSlider != null)
            {
                double fv = m?.Fade ?? marks.FadeSeconds, fo = m?.FadeOut ?? marks.FadeOutSeconds;
                bool isZoom = (m?.Kind ?? marks.Kind) == VideoMarkKind.Zoom;
                syncingMarks = true; fadeSlider.Value = fv; fadeOutSlider.Value = fo; syncingMarks = false;
                fadeSlider.IsEnabled = isZoom || aIn != VideoMarkAnim.None;
                fadeOutSlider.IsEnabled = isZoom || aOut != VideoMarkAnim.None;
                animInBtn.Visibility = animOutBtn.Visibility = isZoom ? Visibility.Collapsed : Visibility.Visible;
                animInBtn.Content = aIn.Title() + "  ▾";
                animOutBtn.Content = aOut.Title() + "  ▾";
                fadeLabel.Text = fv.ToString("0.0", CultureInfo.InvariantCulture) + " s";
                fadeOutLabel.Text = fo.ToString("0.0", CultureInfo.InvariantCulture) + " s";
                inName.Text = isZoom ? "Acercar" : "Entrada";
                outName.Text = isZoom ? "Alejar" : "Salida";
            }
        }

        /// <summary>Más herramientas: el editor de imágenes sobre el fotograma actual; lo dibujado entra al video como una marca.</summary>
        async void OpenOverlayEditor(VideoMark existing)
        {
            if (playing) TogglePlay();
            double t = existing?.From ?? marks.Current;
            var tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Captura de L", "fotograma-" + Guid.NewGuid().ToString("N") + ".png");
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(tmp));
            // El fotograma del video original que se ve en ese segundo (en un hueco, el del trozo siguiente).
            int si = cut.SegmentAt(t);
            if (si < 0) si = cut.Segments.FindIndex(x => x.Position >= t);
            if (si < 0) si = cut.Segments.Count - 1;
            double src = si >= 0 ? cut.Segments[si].SrcStart + Math.Max(0, Math.Min(cut.Segments[si].Length - 0.01, t - cut.Segments[si].Position)) : t;
            var r = await FFmpeg.RunAsync($"-hide_banner -y -ss {src.ToString("0.###", CultureInfo.InvariantCulture)} -i \"{path}\" -frames:v 1 \"{tmp}\"");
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
                    marks.Add(new VideoMark { Kind = VideoMarkKind.Layer, Color = marks.Color, From = t, To = Math.Min(marks.Duration, t + 3), AnimIn = marks.AnimIn, AnimOut = marks.AnimOut, Fade = marks.FadeSeconds, FadeOut = marks.FadeOutSeconds,
                        Layer = overlay, LayerBox = box, LayerAnnotations = drawn });
                }
                Activate();
            });
        }

        async void Export(string fmt, bool copy)
        {
            if (playing) TogglePlay();
            double total = cut.Total;
            string ci(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            string name = FileNames.Next(fmt == "gif" ? "GIF de L" : "Grabación de L");
            string dir = copy ? System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Captura de L") : Settings.Current.SaveFolder;
            Directory.CreateDirectory(dir);
            string outPath = FileNames.Unique(dir, name, "." + fmt);
            string tmpDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Captura de L");
            Directory.CreateDirectory(tmpDir);
            HUD.Toast("Exportando…", "video", null, 1.4);
            string result = null;
            // Con cortes: primero un MP4 con los trozos en su lugar (los huecos en negro).
            string src = path;
            string cutFile = null;
            if (!cut.IsOriginal)
            {
                cutFile = (marks.Marks.Count == 0 && fmt == "mp4") ? outPath : System.IO.Path.Combine(tmpDir, "cortes-" + Guid.NewGuid().ToString("N") + ".mp4");
                src = await cut.Build(path, cutFile, marks.VideoSize, mute);
                if (src == null) { HUD.Toast("No se pudo exportar", "close"); return; }
            }
            if (marks.Marks.Count > 0)
            {
                // Con anotaciones: un MP4 con ellas; el GIF sale de ese MP4.
                string mp4 = fmt == "gif" ? System.IO.Path.Combine(tmpDir, "marcas-" + Guid.NewGuid().ToString("N") + ".mp4") : outPath;
                result = await marks.Export(src, mp4, 0, total, mute && cut.Music == null);   // con música, el audio se queda (es la música)
                if (result != null && fmt == "gif")
                {
                    result = await System.Threading.Tasks.Task.Run(() => FFmpeg.Gif(mp4, outPath, Math.Max(5, Settings.Current.GifFps), Math.Max(200, Settings.Current.GifMaxWidth)));
                    try { File.Delete(mp4); } catch { }
                }
            }
            else if (fmt == "gif")
                result = await System.Threading.Tasks.Task.Run(() => FFmpeg.Gif(src, outPath, Math.Max(5, Settings.Current.GifFps), Math.Max(200, Settings.Current.GifMaxWidth)));
            else if (cutFile == outPath)
                result = src;
            else
            {
                string audio = mute ? "-an" : "-c:a aac -b:a 160k";
                var r = await FFmpeg.RunAsync($"-hide_banner -y -i \"{src}\" -t {ci(total)} {FFmpeg.EncoderArgs()} {audio} \"{outPath}\"");
                result = r.code == 0 && File.Exists(outPath) ? outPath : null;
            }
            if (cutFile != null && cutFile != outPath) { try { File.Delete(cutFile); } catch { } }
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
