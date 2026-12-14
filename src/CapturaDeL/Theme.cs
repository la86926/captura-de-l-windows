using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace CapturaDeL
{
    /// <summary>Colores y estilos de Captura de L (diseño limpio, blanco y pastel).</summary>
    public static class Theme
    {
        public static Color Hex(uint hex, byte a = 255) => Color.FromArgb(a, (byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);
        public static SolidColorBrush Brush(uint hex, byte a = 255) { var b = new SolidColorBrush(Hex(hex, a)); b.Freeze(); return b; }

        public static readonly Color Indigo = Hex(0x6A6FE6);
        public static readonly Color Lilac = Hex(0xD983E0);
        public static readonly Color Cyan = Hex(0x66E8F8);
        public static readonly SolidColorBrush Accent = Brush(0x6A6FE6);
        public static readonly Color AccentColor = Hex(0x6A6FE6);
        public static readonly SolidColorBrush AccentSoft = Brush(0xE9EAFB);
        public static readonly SolidColorBrush TextMain = Brush(0x1C1C1E);
        public static readonly SolidColorBrush TextSoft = Brush(0x6E6E73);
        public static readonly SolidColorBrush Line = Brush(0xE5E5EA);
        public static readonly SolidColorBrush Panel = Brush(0xF5F5F7);
        public static readonly SolidColorBrush White = Brush(0xFFFFFF);
        public static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily FontRounded = new FontFamily("Segoe UI Variable Display, Arial Rounded MT Bold, Segoe UI");
        public static readonly FontFamily FontMono = new FontFamily("Cascadia Mono, Consolas");

        /// <summary>Paleta del editor.</summary>
        public static readonly uint[] Palette =
        {
            0xFF3B30, 0xFF2D92, 0xAF52DE, 0x6A6FE6, 0x0A84FF, 0x32D2F0,
            0x34C759, 0xFFCC00, 0xFFB38A, 0xFFFFFF, 0x8E8E93, 0x000000,
        };

        public static readonly (string name, uint hex)[] NamedColors =
        {
            ("Negro", 0x000000), ("Rojo", 0xFF2D2D), ("Naranja", 0xFF8A00), ("Amarillo", 0xFFD60A),
            ("Verde", 0x34C759), ("Turquesa", 0x30D5C8), ("Azul", 0x0A84FF), ("Morado", 0x8E5CF6),
            ("Rosa", 0xFF2D78), ("Blanco", 0xFFFFFF),
        };

        public static string ColorName(Color c)
        {
            foreach (var (n, h) in NamedColors) if (Hex(h) == c) return n;
            double best = double.MaxValue; string bn = "";
            foreach (var (n, h) in NamedColors)
            {
                var k = Hex(h);
                double d = Math.Pow(k.R - c.R, 2) + Math.Pow(k.G - c.G, 2) + Math.Pow(k.B - c.B, 2);
                if (d < best) { best = d; bn = n; }
            }
            return bn;
        }

        public static Color Contrast(Color c)
        {
            double lum = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
            return lum > 0.65 ? Colors.Black : Colors.White;
        }

        public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        public static Color FromHexString(string s)
        {
            try { return (Color)ColorConverter.ConvertFromString(s); } catch { return Colors.Red; }
        }

        const string Xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>

  <Style TargetType='ToolTip'>
    <Setter Property='Background' Value='White'/>
    <Setter Property='Foreground' Value='#1C1C1E'/>
    <Setter Property='BorderBrush' Value='#26000000'/>
    <Setter Property='FontSize' Value='12'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ToolTip'>
          <Border Background='White' BorderBrush='#22000000' BorderThickness='1' CornerRadius='6' Padding='8,4' Margin='4'>
            <Border.Effect><DropShadowEffect BlurRadius='8' ShadowDepth='1' Opacity='0.18'/></Border.Effect>
            <ContentPresenter/>
          </Border>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='Pill' TargetType='Button'>
    <Setter Property='Background' Value='#F0F0F4'/>
    <Setter Property='Foreground' Value='#1C1C1E'/>
    <Setter Property='Padding' Value='12,6'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='B' Background='{TemplateBinding Background}' CornerRadius='8' Padding='{TemplateBinding Padding}'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='Opacity' Value='0.85'/></Trigger>
            <Trigger Property='IsPressed' Value='True'><Setter TargetName='B' Property='Opacity' Value='0.7'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter TargetName='B' Property='Opacity' Value='0.4'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='Primary' TargetType='Button' BasedOn='{StaticResource Pill}'>
    <Setter Property='Background' Value='#6A6FE6'/>
    <Setter Property='Foreground' Value='White'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
  </Style>

  <Style x:Key='IconBtn' TargetType='Button'>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Foreground' Value='#3A3A3C'/>
    <Setter Property='Width' Value='32'/>
    <Setter Property='Height' Value='32'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='B' Background='{TemplateBinding Background}' CornerRadius='8'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='Background' Value='#EEEEF3'/></Trigger>
            <Trigger Property='IsPressed' Value='True'><Setter TargetName='B' Property='Background' Value='#E2E2E8'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter TargetName='B' Property='Opacity' Value='0.35'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='ToolBtn' TargetType='ToggleButton'>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Foreground' Value='#3A3A3C'/>
    <Setter Property='Width' Value='34'/>
    <Setter Property='Height' Value='34'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ToggleButton'>
          <Border x:Name='B' Background='{TemplateBinding Background}' CornerRadius='8'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='Background' Value='#EEEEF3'/></Trigger>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='B' Property='Background' Value='#E4E5FB'/>
              <Setter Property='Foreground' Value='#6A6FE6'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='Switch' TargetType='CheckBox'>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <Border x:Name='Track' Width='38' Height='22' CornerRadius='11' Background='#D8D8DE'>
            <Ellipse x:Name='Knob' Width='18' Height='18' Fill='White' HorizontalAlignment='Left' Margin='2,0,0,0'>
              <Ellipse.Effect><DropShadowEffect BlurRadius='3' ShadowDepth='1' Opacity='0.25'/></Ellipse.Effect>
            </Ellipse>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='Track' Property='Background' Value='#6A6FE6'/>
              <Setter TargetName='Knob' Property='HorizontalAlignment' Value='Right'/>
              <Setter TargetName='Knob' Property='Margin' Value='0,0,2,0'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Track' Property='Opacity' Value='0.4'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='Segment' TargetType='RadioButton'>
    <Setter Property='Foreground' Value='#1C1C1E'/>
    <Setter Property='FontSize' Value='12.5'/>
    <Setter Property='Padding' Value='10,4'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='RadioButton'>
          <Border x:Name='B' Background='Transparent' CornerRadius='6' Padding='{TemplateBinding Padding}' Margin='2'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='Background' Value='#E8E8EE'/></Trigger>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='B' Property='Background' Value='White'/>
              <Setter TargetName='B' Property='Effect'>
                <Setter.Value><DropShadowEffect BlurRadius='4' ShadowDepth='1' Opacity='0.15'/></Setter.Value>
              </Setter>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='SliderFill' TargetType='RepeatButton'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='RepeatButton'>
          <Border Height='4' CornerRadius='2' Background='#6A6FE6' VerticalAlignment='Center'/>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='SliderEmpty' TargetType='RepeatButton'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='RepeatButton'>
          <Border Height='4' CornerRadius='2' Background='#E1E1E7' VerticalAlignment='Center'/>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='SliderThumb' TargetType='Thumb'>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Thumb'>
          <Ellipse Width='16' Height='16' Fill='White' Stroke='#22000000' StrokeThickness='1'>
            <Ellipse.Effect><DropShadowEffect BlurRadius='4' ShadowDepth='1' Opacity='0.25'/></Ellipse.Effect>
          </Ellipse>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='Thin' TargetType='Slider'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='IsMoveToPointEnabled' Value='True'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Slider'>
          <Grid Height='22' Background='Transparent'>
            <Track x:Name='PART_Track'>
              <Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource SliderFill}' Command='Slider.DecreaseLarge'/></Track.DecreaseRepeatButton>
              <Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource SliderEmpty}' Command='Slider.IncreaseLarge'/></Track.IncreaseRepeatButton>
              <Track.Thumb><Thumb Style='{StaticResource SliderThumb}'/></Track.Thumb>
            </Track>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='Field' TargetType='TextBox'>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Padding' Value='6,4'/>
    <Setter Property='BorderBrush' Value='#D8D8DE'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='TextBox'>
          <Border Background='White' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='7'>
            <ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}' VerticalAlignment='Center'/>
          </Border>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ContextMenu'>
    <Setter Property='Background' Value='White'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ContextMenu'>
          <Border Background='White' BorderBrush='#22000000' BorderThickness='1' CornerRadius='8' Padding='4' Margin='6'>
            <Border.Effect><DropShadowEffect BlurRadius='12' ShadowDepth='2' Opacity='0.18'/></Border.Effect>
            <ScrollViewer VerticalScrollBarVisibility='Auto' MaxHeight='560'>
              <ItemsPresenter/>
            </ScrollViewer>
          </Border>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='MenuItem'>
    <Setter Property='Foreground' Value='#1C1C1E'/>
    <Setter Property='Padding' Value='8,5'/>
  </Style>

</ResourceDictionary>";

        public static void Install(Application app)
        {
            var dict = (ResourceDictionary)XamlReader.Parse(Xaml);
            app.Resources.MergedDictionaries.Add(dict);
        }

        public static Style Style(string key) => (Style)Application.Current.Resources[key];
    }

    /// <summary>Íconos vectoriales propios (24×24). Prefijos: F: relleno, D: punteado; sin prefijo: trazo.</summary>
    public static class Icons
    {
        static readonly Dictionary<string, string> Map = new Dictionary<string, string>
        {
            ["select"] = "M7,3.5 L7,18.5 L11,14.6 L13.9,20.6 L16.3,19.5 L13.4,13.6 L18.8,13.6 Z",
            ["rect"] = "M6.5,5 H17.5 A2.5,2.5 0 0 1 20,7.5 V16.5 A2.5,2.5 0 0 1 17.5,19 H6.5 A2.5,2.5 0 0 1 4,16.5 V7.5 A2.5,2.5 0 0 1 6.5,5 Z",
            ["filledRect"] = "F:M6.5,5 H17.5 A2.5,2.5 0 0 1 20,7.5 V16.5 A2.5,2.5 0 0 1 17.5,19 H6.5 A2.5,2.5 0 0 1 4,16.5 V7.5 A2.5,2.5 0 0 1 6.5,5 Z",
            ["ellipse"] = "M4,12 A8,7 0 1 0 20,12 A8,7 0 1 0 4,12 Z",
            ["line"] = "M5,19 L19,5",
            ["arrow"] = "M6,18 L17.5,6.5|M10,6 H18 V14",
            ["text"] = "M5.5,5.5 H18.5|M12,5.5 V19.5",
            ["alignLeft"] = "M4,4 V20|M7,7 H18 V11 H7 Z|M7,13 H14 V17 H7 Z",
            ["alignCenterX"] = "M12,4 V20|M6,7 H18 V11 H6 Z|M8,13 H16 V17 H8 Z",
            ["alignRight"] = "M20,4 V20|M6,7 H17 V11 H6 Z|M10,13 H17 V17 H10 Z",
            ["alignTop"] = "M4,4 H20|M7,7 H11 V18 H7 Z|M13,7 H17 V14 H13 Z",
            ["alignCenterY"] = "M4,12 H20|M7,6 H11 V18 H7 Z|M13,8 H17 V16 H13 Z",
            ["alignBottom"] = "M4,20 H20|M7,6 H11 V17 H7 Z|M13,10 H17 V17 H13 Z",
            ["spreadX"] = "M4,4 V20|M20,4 V20|M9,8 H15 V16 H9 Z",
            ["spreadY"] = "M4,4 H20|M4,20 H20|M8,9 H16 V15 H8 Z",
            ["longDown"] = "M7,3.5 H14 L18,7.5 V20.5 H7 Z|M12.5,9 V16.5|M9.8,14 L12.5,16.8 L15.2,14",
            ["pixelate"] = "F:M4,4 H8 V8 H4 Z M12,4 H16 V8 H12 Z M8,8 H12 V12 H8 Z M16,8 H20 V12 H16 Z M4,12 H8 V16 H4 Z M12,12 H16 V16 H12 Z M8,16 H12 V20 H8 Z M16,16 H20 V20 H16 Z",
            ["spotlight"] = "D:M3.5,5 H20.5 V19 H3.5 Z|F:M12,8.5 A3.5,3.5 0 1 1 11.99,8.5 Z",
            ["counter"] = "M12,3.5 A8.5,8.5 0 1 1 11.99,3.5 Z|M10.5,9 L12.8,7.8 V16.5",
            ["pencil"] = "M4.5,19.5 L5.5,15 L15.8,4.7 L19.3,8.2 L9,18.5 Z|M13.8,6.7 L17.3,10.2",
            ["highlighter"] = "M9,14 L15.5,7.5 L19.5,11.5 L13,18 Z|M9,14 L6.5,19.5 H11.5 L13,18",
            ["crop"] = "M7,3 V17 H21|M3,7 H17 V21",
            ["background"] = "M5,5 H19 A1.5,1.5 0 0 1 20.5,6.5 V17.5 A1.5,1.5 0 0 1 19,19 H5 A1.5,1.5 0 0 1 3.5,17.5 V6.5 A1.5,1.5 0 0 1 5,5 Z|M3.5,16 L8.5,11 L12.5,15 L15.5,12 L20.5,16.5|F:M15.5,7.3 A1.6,1.6 0 1 1 15.49,7.3 Z",
            ["layers"] = "M12,4 L20,8 L12,12 L4,8 Z|M4,12 L12,16 L20,12|M4,16 L12,20 L20,16",
            ["undo"] = "M9,6.5 L5,10.5 L9,14.5|M5,10.5 H15 A4.2,4.2 0 0 1 15,19 H11",
            ["redo"] = "M15,6.5 L19,10.5 L15,14.5|M19,10.5 H9 A4.2,4.2 0 0 0 9,19 H13",
            ["copy"] = "M8.5,8 H17.5 A1.5,1.5 0 0 1 19,9.5 V19 A1.5,1.5 0 0 1 17.5,20.5 H8.5 A1.5,1.5 0 0 1 7,19 V9.5 A1.5,1.5 0 0 1 8.5,8 Z|M5,16 V5 A1.5,1.5 0 0 1 6.5,3.5 H15",
            ["save"] = "M12,4 V15|M7.8,10.8 L12,15 L16.2,10.8|M5,17 V20 H19 V17",
            ["pin"] = "M9,3.5 H15 L14,9.5 L17.5,13 H6.5 L10,9.5 Z|M12,13 V20.5",
            ["trash"] = "M4.5,7 H19.5|M9.5,7 V4.5 H14.5 V7|M6.5,7 L7.5,20 H16.5 L17.5,7",
            ["close"] = "M6.5,6.5 L17.5,17.5|M17.5,6.5 L6.5,17.5",
            ["check"] = "M5,12.5 L10,17.5 L19,7",
            ["gear"] = "M12,8.6 A3.4,3.4 0 1 1 11.99,8.6 Z|M12,2.5 V5.3|M12,18.7 V21.5|M2.5,12 H5.3|M18.7,12 H21.5|M5.3,5.3 L7.3,7.3|M16.7,16.7 L18.7,18.7|M5.3,18.7 L7.3,16.7|M16.7,7.3 L18.7,5.3",
            ["camera"] = "M4,8 H8 L9.8,5.3 H14.2 L16,8 H20 V19 H4 Z|M12,10 A3.6,3.6 0 1 1 11.99,10 Z",
            ["video"] = "M3.5,7 H15 V17 H3.5 Z|M15,11 L20.5,8 V16 L15,13",
            ["gif"] = "M4,5.5 H20 V18.5 H4 Z|M4,9 H20|M4,15 H20|M8,5.5 V9|M12,5.5 V9|M16,5.5 V9|M8,15 V18.5|M12,15 V18.5|M16,15 V18.5",
            ["window"] = "M3.5,5 H20.5 V19 H3.5 Z|M3.5,9 H20.5|F:M6,6.2 A0.9,0.9 0 1 1 5.99,6.2 Z M8.6,6.2 A0.9,0.9 0 1 1 8.59,6.2 Z",
            ["display"] = "M3,4.5 H21 V16 H3 Z|M9,20 H15|M12,16 V20",
            ["area"] = "D:M4,4 H20 V20 H4 Z",
            ["timer"] = "M12,5.5 A7.5,7.5 0 1 1 11.99,5.5 Z|M12,9 V13 L14.6,14.6|M10,2.8 H14",
            ["scroll"] = "M7.5,3.5 H16.5 V20.5 H7.5 Z|M12,7 V11|M10,9 L12,7 L14,9|M12,13 V17|M10,15 L12,17 L14,15",
            ["ocr"] = "M4,8 V4 H8|M16,4 H20 V8|M20,16 V20 H16|M8,20 H4 V16|M8,10 H16|M8,14 H13",
            ["history"] = "M4.5,12 A7.5,7.5 0 1 0 6.7,6.7|M4,4.5 V8.5 H8|M12,8 V12 L15,14",
            ["eyeSlash"] = "M3,12 C6,6.5 18,6.5 21,12 C18,17.5 6,17.5 3,12 Z|M12,9.8 A2.2,2.2 0 1 1 11.99,9.8 Z|M4.5,4.5 L19.5,19.5",
            ["eye"] = "M3,12 C6,6.5 18,6.5 21,12 C18,17.5 6,17.5 3,12 Z|M12,9.8 A2.2,2.2 0 1 1 11.99,9.8 Z",
            ["info"] = "M12,3.5 A8.5,8.5 0 1 1 11.99,3.5 Z|M12,11 V16.5|F:M12,7.2 A1.1,1.1 0 1 1 11.99,7.2 Z",
            ["keyboard"] = "M3,6.5 H21 V17.5 H3 Z|M6.5,10 H7.5|M9.5,10 H10.5|M12.5,10 H13.5|M15.5,10 H16.5|M7,14 H17",
            ["folder"] = "M3.5,6 H9 L11,8 H20.5 V19 H3.5 Z",
            ["image"] = "M5,5 H19 A1.5,1.5 0 0 1 20.5,6.5 V17.5 A1.5,1.5 0 0 1 19,19 H5 A1.5,1.5 0 0 1 3.5,17.5 V6.5 A1.5,1.5 0 0 1 5,5 Z|M3.5,16 L8.5,11 L12.5,15 L15.5,12 L20.5,16.5",
            ["mic"] = "M12,3.5 A3,3 0 0 1 15,6.5 V11.5 A3,3 0 0 1 9,11.5 V6.5 A3,3 0 0 1 12,3.5 Z|M6,11 A6,6 0 0 0 18,11|M12,17 V20.5",
            ["webcam"] = "M12,3.5 A6.5,6.5 0 1 1 11.99,3.5 Z|M12,7.8 A2.2,2.2 0 1 1 11.99,7.8 Z|M8,20.5 H16|M12,16.5 V20.5",
            ["play"] = "F:M8,5 L19,12 L8,19 Z",
            ["pause"] = "F:M7,5 H10.5 V19 H7 Z M13.5,5 H17 V19 H13.5 Z",
            ["stop"] = "F:M6.5,6.5 H17.5 V17.5 H6.5 Z",
            ["record"] = "F:M12,5.5 A6.5,6.5 0 1 1 11.99,5.5 Z",
            ["rotateLeft"] = "M8,4.5 L4.5,8 L8,11.5|M4.5,8 H13 A6,6 0 0 1 13,20 H9",
            ["rotateRight"] = "M16,4.5 L19.5,8 L16,11.5|M19.5,8 H11 A6,6 0 0 0 11,20 H15",
            ["flipH"] = "M12,3 V21|M9,6 L3.5,18 H9 Z|M15,6 L20.5,18 H15 Z",
            ["flipV"] = "M3,12 H21|M6,9 L18,3.5 V9 Z|M6,15 L18,20.5 V15 Z",
            ["plus"] = "M12,5 V19|M5,12 H19",
            ["minus"] = "M5,12 H19",
            ["drag"] = "F:M9,6 A1.4,1.4 0 1 1 8.99,6 Z M15,6 A1.4,1.4 0 1 1 14.99,6 Z M9,12 A1.4,1.4 0 1 1 8.99,12 Z M15,12 A1.4,1.4 0 1 1 14.99,12 Z M9,18 A1.4,1.4 0 1 1 8.99,18 Z M15,18 A1.4,1.4 0 1 1 14.99,18 Z",
            ["more"] = "F:M6,12 A1.6,1.6 0 1 1 5.99,12 Z M12,12 A1.6,1.6 0 1 1 11.99,12 Z M18,12 A1.6,1.6 0 1 1 17.99,12 Z",
            ["chevronDown"] = "M7,10 L12,15 L17,10",
            ["chevronRight"] = "M10,7 L15,12 L10,17",
            ["edit"] = "M4.5,19.5 L5.5,15 L15.8,4.7 L19.3,8.2 L9,18.5 Z",
            ["lock"] = "M6.5,11 H17.5 V20 H6.5 Z|M8.5,11 V8 A3.5,3.5 0 0 1 15.5,8 V11",
            ["unlock"] = "M6.5,11 H17.5 V20 H6.5 Z|M8.5,11 V8 A3.5,3.5 0 0 1 15.3,6.8",
            ["search"] = "M10.5,4.5 A6,6 0 1 1 10.49,4.5 Z|M15,15 L20,20",
            ["arrowStd"] = "F:M4.2,19.1 L4.9,19.8 L15.3,11.9 L16.9,13.5 L20,4 L10.5,7.1 L12.1,8.7 Z",
            ["arrowFancy"] = "F:M4,20 L13.6,12.4 L15.6,15.7 L20,4 L8.3,8.4 L11.6,10.4 Z",
            ["arrowCurved"] = "M5,18 Q6,7 17,7|M13.5,3.8 L17.3,7 L13.8,10.4",
            ["arrowDouble"] = "M7.5,16.5 L16.5,7.5|M5,19 V13 M5,19 H11|M19,5 V11 M19,5 H13",
            ["blurSecure"] = "M6.5,11 H17.5 V20 H6.5 Z|M8.5,11 V8 A3.5,3.5 0 0 1 15.5,8 V11",
            ["blurSmooth"] = "M12,3.5 C12,3.5 6,10.5 6,14.5 A6,6 0 0 0 18,14.5 C18,10.5 12,3.5 12,3.5 Z",
            ["blackout"] = "F:M4,6 H20 V18 H4 Z",
            ["shapeRounded"] = "M7.5,5 H16.5 A3.5,3.5 0 0 1 20,8.5 V15.5 A3.5,3.5 0 0 1 16.5,19 H7.5 A3.5,3.5 0 0 1 4,15.5 V8.5 A3.5,3.5 0 0 1 7.5,5 Z",
            ["shapeRect"] = "M4,6 H20 V18 H4 Z",
            ["shapeEllipse"] = "M4,12 A8,6.5 0 1 0 20,12 A8,6.5 0 1 0 4,12 Z",
            ["clipboard"] = "M8,5 H6 V20.5 H18 V5 H16|M9,3.5 H15 V6.5 H9 Z",
            ["sparkle"] = "F:M12,3 L13.8,10.2 L21,12 L13.8,13.8 L12,21 L10.2,13.8 L3,12 L10.2,10.2 Z",
            ["power"] = "M12,3.5 V11|M7,6.5 A7,7 0 1 0 17,6.5",
            ["openImage"] = "M5,5 H19 A1.5,1.5 0 0 1 20.5,6.5 V17.5 A1.5,1.5 0 0 1 19,19 H5 A1.5,1.5 0 0 1 3.5,17.5 V6.5 A1.5,1.5 0 0 1 5,5 Z|M3.5,16 L8.5,11 L12.5,15 L15.5,12 L20.5,16.5",
            ["fullscreenOut"] = "M4,9 V4 H9|M15,4 H20 V9|M20,15 V20 H15|M9,20 H4 V15",
            ["fit"] = "M4,9 V4 H9|M15,4 H20 V9|M20,15 V20 H15|M9,20 H4 V15",
            ["polygon"] = "M12.00,3.80 L20.56,10.02 L17.29,20.08 L6.71,20.08 L3.44,10.02 Z",
            ["star7"] = "M12.00,3.00 L14.13,8.19 L19.51,6.61 L16.78,11.51 L21.36,14.74 L15.83,15.66 L16.17,21.25 L12.00,17.50 L7.83,21.25 L8.17,15.66 L2.64,14.74 L7.22,11.51 L4.49,6.61 L9.87,8.19 Z",
            ["star7Fill"] = "F:M12.00,3.00 L14.13,8.19 L19.51,6.61 L16.78,11.51 L21.36,14.74 L15.83,15.66 L16.17,21.25 L12.00,17.50 L7.83,21.25 L8.17,15.66 L2.64,14.74 L7.22,11.51 L4.49,6.61 L9.87,8.19 Z",
            ["magnifier"] = "M10.5,4 A6.5,6.5 0 1 1 10.49,4 Z|M15.3,15.3 L20.5,20.5|M10.5,7.8 V13.2|M7.8,10.5 H13.2",
            ["snowflake"] = "M12,3 V21|M4.2,7.5 L19.8,16.5|M4.2,16.5 L19.8,7.5|M9.5,4.5 L12,7 L14.5,4.5|M9.5,19.5 L12,17 L14.5,19.5",
            ["transition"] = "M3,7 L10,12 L3,17|M21,7 L14,12 L21,17",
            ["width"] = "M4,6 H20|M4,12 H20|M4,17.5 H20|M4,18.5 H20",
            ["shadow"] = "M4,4 H15 V15 H4 Z|M8,19 H19 V8",
            ["music"] = "M9,17 V6 L20,4 V15|M9,17 A2.5,2.5 0 1 1 8.99,17.01 Z|M20,15 A2.5,2.5 0 1 1 19.99,15.01 Z",
            ["scissors"] = "M6.5,4 A2.6,2.6 0 1 1 6.49,4 Z|M6.5,14.8 A2.6,2.6 0 1 1 6.49,14.8 Z|M8.6,8.2 L20,17|M8.6,15.8 L20,7",
            ["trimtool"] = "M4,6 H20 V18 H4 Z|M8,4 V20|M16,4 V20",
            ["magnet"] = "M6,4 V12 A6,6 0 0 0 18,12 V4|M6,4 H10 V12 A2,2 0 0 0 14,12 V4 H18|M6,8 H10|M14,8 H18",
            ["zoomout"] = "M10.5,4 A6.5,6.5 0 1 1 10.49,4 Z|M15.3,15.3 L20.5,20.5|M7.8,10.5 H13.2",
            ["widen"] = "M3,12 H21|M3,12 L7,8|M3,12 L7,16|M21,12 L17,8|M21,12 L17,16",
            ["heart"] = "M12,20 C12,20 3.5,14.6 3.5,9 A4.3,4.3 0 0 1 12,7.3 A4.3,4.3 0 0 1 20.5,9 C20.5,14.6 12,20 12,20 Z",
            ["stCheck"] = "M5,12.6 L10,17.4 L19,6.6",
            ["stX"] = "M6.6,6.6 L17.4,17.4 M17.4,6.6 L6.6,17.4",
            ["stQuestion"] = "M8.6,8.9 C8.6,6.6 10.2,5 12.3,5 C14.4,5 16,6.5 16,8.6 C16,10.4 14.9,11.3 13.6,12.1 C12.6,12.7 12.2,13.4 12.2,14.6|F:M10.8,18.2 A1.4,1.4 0 1 0 13.6,18.2 A1.4,1.4 0 1 0 10.8,18.2 Z",
            ["stExclaim"] = "M12,5 L12,13.6|F:M10.5,18 A1.5,1.5 0 1 0 13.5,18 A1.5,1.5 0 1 0 10.5,18 Z",
            ["stStar"] = "F:M12,3.2 L14.6,8.9 L20.8,9.6 L16.2,13.8 L17.5,20 L12,16.9 L6.5,20 L7.8,13.8 L3.2,9.6 L9.4,8.9 Z",
            ["stWarning"] = "F:M12,3.5 C12.6,3.5 13.1,3.8 13.4,4.3 L21.3,18.2 C21.9,19.3 21.1,20.5 19.9,20.5 L4.1,20.5 C2.9,20.5 2.1,19.3 2.7,18.2 L10.6,4.3 C10.9,3.8 11.4,3.5 12,3.5 Z M10.9,8.8 L11.2,14.2 L12.8,14.2 L13.1,8.8 Z M10.8,16.8 A1.2,1.2 0 1 0 13.2,16.8 A1.2,1.2 0 1 0 10.8,16.8 Z",
            ["stFlag"] = "F:M6,3.5 L7.8,3.5 L7.8,5.2 C10,4.1 12.2,5.6 14.4,5.6 C16,5.6 17.4,5 18.5,4.4 L18.5,13 C17.4,13.6 16,14.2 14.4,14.2 C12.2,14.2 10,12.8 7.8,14 L7.8,21 L6,21 Z",
            ["stamp"] = "M12,3 L14.2,4.6 L16.9,4.4 L17.8,7 L20.1,8.4 L19.4,11 L20.1,13.6 L17.8,15 L16.9,17.6 L14.2,17.4 L12,19 L9.8,17.4 L7.1,17.6 L6.2,15 L3.9,13.6 L4.6,11 L3.9,8.4 L6.2,7 L7.1,4.4 L9.8,4.6 Z|M8.6,11.2 L11,13.5 L15.6,8.6",
            ["formula"] = "M14.6,4.4 C12.6,3.9 11.3,4.9 10.9,6.9 L9,17.5 C8.6,19.5 7.3,20.3 5.4,19.8|M7.4,9.8 L13.4,9.8|M14.4,13 L19.6,19.2|M19.6,13 L14.4,19.2",
            ["textGrab"] = "M4,8 V5.5 A1.5,1.5 0 0 1 5.5,4 H8|M16,4 H18.5 A1.5,1.5 0 0 1 20,5.5 V8|M20,16 V18.5 A1.5,1.5 0 0 1 18.5,20 H16|M8,20 H5.5 A1.5,1.5 0 0 1 4,18.5 V16|M8,9 H16|M8,12 H16|M8,15 H13",
            ["eyedropper"] = "M13.5,6.5 L17.5,10.5|M15.6,4.4 C16.4,3.6 17.7,3.6 18.5,4.4 L19.6,5.5 C20.4,6.3 20.4,7.6 19.6,8.4 L17.5,10.5 L13.5,6.5 Z|M14.5,8.5 L6.4,16.6 L5.2,18.8 L7.4,17.6 L15.5,9.5",
            ["splitH"] = "M5.5,6 H18.5 A1.5,1.5 0 0 1 20,7.5 V16.5 A1.5,1.5 0 0 1 18.5,18 H5.5 A1.5,1.5 0 0 1 4,16.5 V7.5 A1.5,1.5 0 0 1 5.5,6 Z|M12,6 V18",
            ["splitV"] = "M5.5,5 H18.5 A1.5,1.5 0 0 1 20,6.5 V17.5 A1.5,1.5 0 0 1 18.5,19 H5.5 A1.5,1.5 0 0 1 4,17.5 V6.5 A1.5,1.5 0 0 1 5.5,5 Z|M4,12 H20",
            ["steps"] = "M6,5.5 C6,13 10,15.5 17.5,15.5|M14.5,12.5 L17.5,15.5 L14.5,18.5",
            ["heartFill"] = "F:M12,20 C12,20 3.5,14.6 3.5,9 A4.3,4.3 0 0 1 12,7.3 A4.3,4.3 0 0 1 20.5,9 C20.5,14.6 12,20 12,20 Z",
            ["lockFill"] = "F:M6.5,11 H17.5 V20 H6.5 Z|M8.5,11 V8 A3.5,3.5 0 0 1 15.5,8 V11",
            ["group"] = "M4,8 H14 V18 H4 Z|M10,4 H20 V14 H16",
            ["ungroup"] = "M4,4 H11 V11 H4 Z|M13,13 H20 V20 H13 Z",
            ["paintbrush"] = "M14.5,4 L20,9.5 L12,17.5 L6.5,12 Z|M6.5,12 C3.5,13 4,17 3.5,20.5 C7,20 11,20.5 12,17.5",
            ["paintPaste"] = "F:M14.5,4 L20,9.5 L12,17.5 L6.5,12 Z|M6.5,12 C3.5,13 4,17 3.5,20.5 C7,20 11,20.5 12,17.5",
            ["size"] = "M14,4 H20 V10|M20,4 L13,11|M10,20 H4 V14|M4,20 L11,13",
            ["fill"] = "F:M12,3.5 A8.5,8.5 0 1 1 11.99,3.5 Z",
            ["fillOff"] = "M12,3.5 A8.5,8.5 0 1 1 11.99,3.5 Z",
            ["sides"] = "M12.00,3.80 L20.56,10.02 L17.29,20.08 L6.71,20.08 L3.44,10.02 Z",
            ["starDepth"] = "M12,3 L14.6,9.2 L21,9.7 L16.1,13.9 L17.6,20.3 L12,16.8 Z|F:M12,3 L9.4,9.2 L3,9.7 L7.9,13.9 L6.4,20.3 L12,16.8 Z",
            ["corner"] = "M5,19 V11 A6,6 0 0 1 11,5 H19",
            ["contrast"] = "M12,3.5 A8.5,8.5 0 1 1 11.99,3.5 Z|F:M12,3.5 A8.5,8.5 0 0 0 12,20.5 Z",
            ["textbox"] = "M4,5 H20 V19 H4 Z|M8,9 H16|M12,9 V16",
            ["detach"] = "M14,4 H20 V10|M20,4 L14,10|M10,20 H4 V14|M4,20 L10,14",
            ["attach"] = "M15,9 H9 V15|M9,9 L20,20|M4,4 L9,9",
            ["showDesktop"] = "M3,4.5 H21 V16 H3 Z|M9,20 H15|M12,16 V20|M3,13 H21",
            ["duplicate"] = "M8.5,8 H17.5 A1.5,1.5 0 0 1 19,9.5 V19 A1.5,1.5 0 0 1 17.5,20.5 H8.5 A1.5,1.5 0 0 1 7,19 V9.5 A1.5,1.5 0 0 1 8.5,8 Z|M5,16 V5 A1.5,1.5 0 0 1 6.5,3.5 H15|M13,11.5 V17|M10.25,14.25 H15.75",
            ["toFront"] = "M4,8 H14 V18 H4 Z|F:M10,4 H20 V14 H10 Z",
            ["toBack"] = "F:M4,8 H14 V18 H4 Z|M10,4 H20 V14 H14",
            ["share"] = "M12,3.5 V14|M8,7.5 L12,3.5 L16,7.5|M7,10.5 H5.5 V20 H18.5 V10.5 H17",
            ["textformat"] = "M4,18 L9,5 L14,18|M5.8,13.5 H12.2|M16,18 V11|M14,11 H19",
            ["grid"] = "M4,4 H10 V10 H4 Z|M14,4 H20 V10 H14 Z|M4,14 H10 V20 H4 Z|M14,14 H20 V20 H14 Z",
        };

        public static bool Has(string name) => Map.ContainsKey(name);

        /// <summary>Geometría del ícono (24×24), para dibujarlo directamente (todas sus partes).</summary>
        public static Geometry Geo(string name)
        {
            if (!Map.TryGetValue(name, out var data)) return null;
            var g = new GeometryGroup();
            foreach (var part in data.Split('|'))
            {
                string d = part;
                if (d.StartsWith("F:") || d.StartsWith("D:")) d = d.Substring(2);
                g.Children.Add(System.Windows.Media.Geometry.Parse(d));
            }
            g.Freeze();
            return g;
        }

        /// <summary>Partes de un ícono: geometría y si va rellena (para dibujarlo a otro tamaño, p. ej. los sellos).</summary>
        public static List<(Geometry geo, bool filled)> Parts(string name)
        {
            var o = new List<(Geometry, bool)>();
            if (!Map.TryGetValue(name, out var data)) return o;
            foreach (var part in data.Split('|'))
            {
                string d = part; bool filled = false;
                if (d.StartsWith("F:")) { filled = true; d = d.Substring(2); }
                else if (d.StartsWith("D:")) d = d.Substring(2);
                var g = Geometry.Parse(d);
                g.Freeze();
                o.Add((g, filled));
            }
            return o;
        }

        /// <summary>Ícono listo para poner en un botón.</summary>
        public static FrameworkElement Make(string name, double size = 18, Brush brush = null, double stroke = 1.8)
        {
            var canvas = new Canvas { Width = 24, Height = 24 };
            if (!Map.TryGetValue(name, out var data)) data = Map["more"];
            foreach (var part in data.Split('|'))
            {
                string d = part; bool filled = false, dashed = false;
                if (d.StartsWith("F:")) { filled = true; d = d.Substring(2); }
                else if (d.StartsWith("D:")) { dashed = true; d = d.Substring(2); }
                var p = new Path { Data = Geometry.Parse(d) };
                if (filled)
                {
                    if (brush != null) p.Fill = brush;
                    else p.SetBinding(Shape.FillProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Control), 1) });
                }
                else
                {
                    if (brush != null) p.Stroke = brush;
                    else p.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Control), 1) });
                    p.StrokeThickness = stroke;
                    p.StrokeStartLineCap = PenLineCap.Round;
                    p.StrokeEndLineCap = PenLineCap.Round;
                    p.StrokeLineJoin = PenLineJoin.Round;
                    if (dashed) p.StrokeDashArray = new DoubleCollection { 2, 1.6 };
                }
                canvas.Children.Add(p);
            }
            return new Viewbox { Width = size, Height = size, Child = canvas, Stretch = Stretch.Uniform };
        }
    }

    /// <summary>Piezas de interfaz reutilizables (tarjetas, interruptores, segmentos, menús).</summary>
    public static class UI
    {
        public static TextBlock Text(string text, double size = 13, FontWeight? weight = null, Brush color = null, bool wrap = false)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = size,
                FontWeight = weight ?? FontWeights.Normal,
                Foreground = color ?? Theme.TextMain,
                FontFamily = Theme.Font,
                TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        public static Button Btn(string text, Action click, string style = "Pill", string icon = null)
        {
            var b = new Button { Style = Theme.Style(style) };
            if (icon != null)
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(Icons.Make(icon, 15));
                sp.Children.Add(new TextBlock { Text = text, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
                b.Content = sp;
            }
            else b.Content = text;
            b.Click += (s, e) => click?.Invoke();
            return b;
        }

        public static Button IconBtn(string icon, string tip, Action click, double size = 18)
        {
            var b = new Button { Style = Theme.Style("IconBtn"), Content = Icons.Make(icon, size) };
            Tip(b, tip);
            b.Click += (s, e) => click?.Invoke();
            return b;
        }

        static readonly System.Text.RegularExpressions.Regex ShortcutAtEnd = new System.Text.RegularExpressions.Regex(@"\(([^()]{1,18})\)\s*$");

        /// <summary>¿El globo termina con un atajo, como «Foco (H)» o «Deshacer (Ctrl+Z)»?</summary>
        public static bool HasShortcut(string tip) => tip != null && ShortcutAtEnd.IsMatch(tip);

        /// <summary>Globo de ayuda. Como en Mac: solo se muestran los de funciones con atajo, salvo con always.</summary>
        public static void Tip(FrameworkElement e, string tip, bool always = false)
        {
            if (string.IsNullOrEmpty(tip)) return;
            if (!Settings.Current.ShowTips) return;
            if (!always && !HasShortcut(tip)) return;
            e.ToolTip = tip;
            ToolTipService.SetInitialShowDelay(e, 80);
            ToolTipService.SetShowDuration(e, 6000);
        }

        public static CheckBox Switch(bool value, Action<bool> changed)
        {
            var c = new CheckBox { Style = Theme.Style("Switch"), IsChecked = value, VerticalAlignment = VerticalAlignment.Center };
            c.Checked += (s, e) => changed?.Invoke(true);
            c.Unchecked += (s, e) => changed?.Invoke(false);
            return c;
        }

        public static Slider Slider(double min, double max, double value, Action<double> changed, double width = 160)
        {
            var s = new Slider { Style = Theme.Style("Thin"), Minimum = min, Maximum = max, Value = value, Width = width, VerticalAlignment = VerticalAlignment.Center };
            s.ValueChanged += (o, e) => changed?.Invoke(e.NewValue);
            return s;
        }

        /// <summary>Selector por segmentos (como los de macOS).</summary>
        public static Border Segmented<T>(IList<(string label, T value)> items, T current, Action<T> changed)
        {
            var group = "seg" + Guid.NewGuid().ToString("N");
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var (label, value) in items)
            {
                var v = value;
                var rb = new RadioButton { Style = Theme.Style("Segment"), Content = label, GroupName = group, IsChecked = Equals(v, current) };
                rb.Checked += (s, e) => changed?.Invoke(v);
                sp.Children.Add(rb);
            }
            return new Border { Background = Theme.Brush(0xEFEFF4), CornerRadius = new CornerRadius(8), Child = sp, HorizontalAlignment = HorizontalAlignment.Left };
        }

        /// <summary>Lista desplegable sencilla (botón + menú).</summary>
        public static Button Dropdown<T>(IList<(string label, T value)> items, T current, Action<T> changed, double minWidth = 140)
        {
            var b = new Button { Style = Theme.Style("Pill"), MinWidth = minWidth, HorizontalContentAlignment = HorizontalAlignment.Stretch };
            var label = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            var grid = new DockPanel { LastChildFill = true };
            var chev = Icons.Make("chevronDown", 12);
            DockPanel.SetDock(chev, Dock.Right);
            chev.Margin = new Thickness(8, 0, 0, 0);
            grid.Children.Add(chev);
            grid.Children.Add(label);
            b.Content = grid;
            void SetLabel(T v)
            {
                var it = items.FirstOrDefault(i => Equals(i.value, v));
                label.Text = it.label ?? v?.ToString() ?? "";
            }
            SetLabel(current);
            b.Click += (s, e) =>
            {
                var m = new ContextMenu { PlacementTarget = b, Placement = PlacementMode.Bottom };
                foreach (var (l, v) in items)
                {
                    var val = v;
                    var mi = new MenuItem { Header = l, IsCheckable = false };
                    if (Equals(val, current)) mi.FontWeight = FontWeights.SemiBold;
                    mi.Click += (o, a) => { current = val; SetLabel(val); changed?.Invoke(val); };
                    m.Items.Add(mi);
                }
                m.IsOpen = true;
            };
            return b;
        }

        /// <summary>Tarjeta blanca con borde suave.</summary>
        public static Border Card(UIElement child, Thickness? padding = null)
        {
            return new Border
            {
                Background = Theme.White,
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = padding ?? new Thickness(14, 6, 14, 6),
                Child = child,
                Margin = new Thickness(0, 0, 0, 14),
            };
        }

        /// <summary>Fila: título a la izquierda, control a la derecha (con línea separadora).</summary>
        public static Grid Row(string title, UIElement control, string detail = null, bool separator = true)
        {
            var g = new Grid { MinHeight = 40 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 7, 12, 7) };
            left.Children.Add(Text(title, 13));
            if (!string.IsNullOrEmpty(detail)) left.Children.Add(Text(detail, 11.5, null, Theme.TextSoft, true));
            g.Children.Add(left);
            if (control is FrameworkElement fe) fe.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(control, 1);
            g.Children.Add(control);
            if (separator)
            {
                var line = new Border { Height = 1, Background = Theme.Line, VerticalAlignment = VerticalAlignment.Bottom };
                Grid.SetColumnSpan(line, 2);
                g.Children.Add(line);
            }
            return g;
        }

        public static StackPanel Stack(params UIElement[] items)
        {
            var sp = new StackPanel();
            foreach (var i in items) if (i != null) sp.Children.Add(i);
            return sp;
        }

        /// <summary>Quita la línea separadora de la última fila de una tarjeta.</summary>
        public static Border CardRows(params Grid[] rows)
        {
            var sp = new StackPanel();
            for (int i = 0; i < rows.Length; i++)
            {
                if (i == rows.Length - 1 && rows[i].Children.Count > 0 && rows[i].Children[rows[i].Children.Count - 1] is Border b && b.Height == 1)
                    rows[i].Children.Remove(b);
                sp.Children.Add(rows[i]);
            }
            return Card(sp);
        }

        public static TextBlock Section(string title)
        {
            var t = Text(title, 12, FontWeights.SemiBold, Theme.TextSoft);
            t.Margin = new Thickness(4, 4, 0, 6);
            return t;
        }

        public static Border Badge(string icon, Color color, double size = 26)
        {
            return new Border
            {
                Width = size,
                Height = size,
                CornerRadius = new CornerRadius(size * 0.27),
                Background = new SolidColorBrush(color),
                Child = Icons.Make(icon, size * 0.6, Brushes.White, 2.1),
            };
        }

        public static DropShadowEffect Shadow(double blur = 14, double opacity = 0.18, double depth = 2)
            => new DropShadowEffect { BlurRadius = blur, Opacity = opacity, ShadowDepth = depth, Direction = 270, Color = Colors.Black };
    }
}
