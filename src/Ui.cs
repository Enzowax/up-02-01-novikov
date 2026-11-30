using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TradePractice;

internal static class Ui
{
    public static Brush Brush(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    public static Brush Theme(string name) => (Brush)Application.Current.FindResource(name);
    public static string ImageRoot => Path.Combine(AppContext.BaseDirectory, "images");

    public static TextBlock Text(string value, double size = 14, bool bold = false) => new()
    {
        Text = value,
        FontSize = size,
        FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center
    };

    public static Button Button(string label, Action action, bool primary = false)
    {
        var button = new Button { Content = label };
        if (primary) button.Style = (Style)Application.Current.FindResource("PrimaryButton");
        button.Click += (_, _) => action();
        return button;
    }

    public static void Label(Control control, string label) => AutomationProperties.SetName(control, label);

    public static Border Box(UIElement content, Thickness padding) => new()
    {
        Child = content,
        BorderBrush = Theme("Line"),
        BorderThickness = new Thickness(1),
        Padding = padding
    };

    public static BitmapSource ReadImage(string path, bool resize = false)
    {
        var picture = new BitmapImage();
        picture.BeginInit();
        picture.UriSource = new Uri(path, UriKind.Absolute);
        picture.CacheOption = BitmapCacheOption.OnLoad;
        picture.EndInit();
        if (!resize) return picture;
        double scale = Math.Min(1, Math.Min(300.0 / picture.PixelWidth, 200.0 / picture.PixelHeight));
        return scale == 1 ? picture : new TransformedBitmap(picture, new ScaleTransform(scale, scale));
    }

    public static BitmapSource Photo(string? name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            try
            {
                return ReadImage(Path.Combine(ImageRoot, name));
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or ArgumentException or FormatException)
            {
                // Файл мог быть перемещён после сохранения пути в БД.
            }
        }
        return ReadImage(Path.Combine(ImageRoot, "picture.png"));
    }

    public static void ConfigureWindow(Window window, string caption)
    {
        window.Style = (Style)Application.Current.FindResource(typeof(Window));
        window.Title = $"{caption} — {Variant.Shop}";
        window.Icon = ReadImage(Path.Combine(ImageRoot, "icon.ico"));
    }
}
