using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CapturaDeL
{
    /// <summary>Bienvenida (solo la primera vez).</summary>
    public class OnboardingWindow : Window
    {
        static OnboardingWindow instance;

        public static OnboardingWindow ShowWindow()
        {
            instance ??= new OnboardingWindow();
            instance.Closed += (s, e) => instance = null;
            instance.Show();
            instance.Activate();
            return instance;
        }

        OnboardingWindow()
        {
            Title = "Bienvenido — Captura de L";
            Icon = AppInfo.IconImage;
            Width = 560; SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            Background = Brushes.White;
            FontFamily = Theme.Font;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var sp = new StackPanel { Margin = new Thickness(36, 30, 36, 28) };
            sp.Children.Add(new Image { Source = AppInfo.IconImage, Width = 84, Height = 84, HorizontalAlignment = HorizontalAlignment.Center });
            var t = UI.Text("Captura de L", 24, FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 12, 0, 2);
            sp.Children.Add(t);
            var st = UI.Text("Captura, anota y graba tu pantalla.", 14, null, Theme.TextSoft); st.HorizontalAlignment = HorizontalAlignment.Center; st.Margin = new Thickness(0, 0, 0, 20);
            sp.Children.Add(st);
            var rows = new StackPanel();
            foreach (var a in new[] { HotkeyAction.Area, HotkeyAction.Fullscreen, HotkeyAction.Window, HotkeyAction.Scrolling, HotkeyAction.RecordVideo, HotkeyAction.Ocr })
            {
                var sc = HotkeyInfo.Get(a);
                var g = new DockPanel { Margin = new Thickness(0, 5, 0, 5) };
                var badge = UI.Badge(HotkeyInfo.Icon(a), Theme.Indigo, 26);
                badge.Margin = new Thickness(0, 0, 12, 0);
                g.Children.Add(badge);
                var keys = new Border { Background = Theme.Panel, CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 3, 8, 3), Child = UI.Text(sc?.Display ?? "—", 12.5, FontWeights.SemiBold) };
                DockPanel.SetDock(keys, Dock.Right);
                g.Children.Insert(0, keys);
                g.Children.Add(UI.Text(HotkeyInfo.Title(a), 13.5));
                rows.Children.Add(g);
            }
            sp.Children.Add(UI.Card(rows, new Thickness(16, 10, 16, 10)));
            var note = UI.Text("Captura de L vive en la bandeja, junto al reloj: haz clic en su ícono para ver todas las opciones.", 12.5, null, Theme.TextSoft, true);
            note.Margin = new Thickness(2, 0, 0, 16);
            sp.Children.Add(note);
            var startRow = UI.Row("Abrir al iniciar Windows", UI.Switch(StartupItem.Enabled || Settings.Current.StartWithWindows, v => { Settings.Current.StartWithWindows = v; StartupItem.Set(v); Settings.Save(); }), null, false);
            sp.Children.Add(startRow);
            var go = UI.Btn("Empezar", () => Close(), "Primary");
            go.HorizontalAlignment = HorizontalAlignment.Center;
            go.Padding = new Thickness(28, 8, 28, 8);
            go.Margin = new Thickness(0, 14, 0, 0);
            sp.Children.Add(go);
            Content = sp;
            Closed += (s, e) => { Settings.Current.Onboarded = true; Settings.Save(); };
        }
    }
}
