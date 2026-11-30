using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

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
            root.Children.Add(new Border { Background = Theme.Brush(0x111114), Child = player, Margin = new Thickness(16, 16, 16, 0), CornerRadius = new CornerRadius(10) });
            Content = root;

            player.MediaOpened += (s, e) =>
            {
                duration = player.NaturalDuration.HasTimeSpan ? player.NaturalDuration.TimeSpan.TotalSeconds : FFmpeg.Duration(path);
                position.Maximum = Math.Max(0.1, duration);
                startS.Maximum = Math.Max(0.1, duration);
                endS.Maximum = Math.Max(0.1, duration);
                endS.Value = duration;
                UpdateTimes();
            };
            player.MediaEnded += (s, e) => { player.Pause(); playing = false; player.Position = TimeSpan.FromSeconds(startS.Value); UpdatePlayIcon(); };
            player.Source = new Uri(path);
            player.Play(); player.Pause();
            tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            tick.Tick += (s, e) =>
            {
                if (!playing) return;
                syncing = true;
                position.Value = player.Position.TotalSeconds;
                syncing = false;
                if (player.Position.TotalSeconds >= endS.Value) { player.Pause(); playing = false; UpdatePlayIcon(); }
                UpdateTimes();
            };
            tick.Start();
            KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Space) { TogglePlay(); e.Handled = true; } };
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

        void UpdatePlayIcon() => playBtn.Content = Icons.Make(playing ? "pause" : "play", 18);

        static string Fmt(double s) => $"{(int)(s / 60):00}:{s % 60:00.0}";
        void UpdateTimes()
        {
            if (times == null || startS == null || endS == null) return;
            times.Text = $"{Fmt(player.Position.TotalSeconds)}  ·  recorte {Fmt(startS.Value)} – {Fmt(endS.Value)}";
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
            if (fmt == "gif")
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
