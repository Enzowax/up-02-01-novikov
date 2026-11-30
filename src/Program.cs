using System.Globalization;
using System.Windows;

namespace TradePractice;

internal static class Program
{
    [STAThread]
    public static void Main()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;
        var app = new Application();
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("Theme.xaml", UriKind.Relative) });
        var window = new ShopWindow(new Store());
#if PRACTICE_TEST
        window.Loaded += (_, _) => PracticeTest.Start(window, app);
#endif
        app.Run(window);
    }
}
