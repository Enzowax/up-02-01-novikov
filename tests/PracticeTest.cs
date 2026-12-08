using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace TradePractice;

internal static class PracticeTest
{
    private static readonly List<string> log = [];
    private static readonly List<string> messages = [];
    private static readonly Store store = new();
    private static Exception? dialogFailure;
    private static string DirectoryPath => Environment.GetEnvironmentVariable("UP0201_TEST_OUTPUT")!;
    public static string? PhotoPath { get; set; }
    public static void Message(string message) => messages.Add(message);

    public static void Start(ShopWindow window, Application app)
    {
        window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            try
            {
                Run(window);
                File.WriteAllLines(Path.Combine(DirectoryPath, "tests.txt"), log);
                app.Shutdown(0);
            }
            catch (Exception ex)
            {
                log.Add(ex.ToString());
                File.WriteAllLines(Path.Combine(DirectoryPath, "tests.txt"), log);
                app.Shutdown(1);
            }
        });
    }

    private static void Run(ShopWindow window)
    {
        var accounts = JsonSerializer.Deserialize<string[][]>(File.ReadAllText(
            Environment.GetEnvironmentVariable("UP0201_TEST_ACCOUNTS")!))!;
        string[] Account(string role) => accounts.First(a => a[0] == role);
        var catalog = store.Products();
        int expected = Variant.Key == "materials" ? 30 : 10;
        Check(catalog.Count == expected, "Imported catalog count");
        Snap(window, "01-login");
        Click(window, "Войти как гость");
        Check(List(window, "Товары").Items.Count == expected, "Guest catalog count");
        AssertRestricted(window);
        Snap(window, "02-guest");
        Pass("G-01");
        Click(window, "Выйти");
        Check(All<PasswordBox>(window).Count() == 1, "Logout");
        Click(window, "Войти");
        Check(messages.Last().Contains("Введите логин"), "Missing credentials");
        Pass("G-02");

        var customer = Account("Авторизированный клиент");
        Credentials(window, customer, "incorrect");
        Click(window, "Войти");
        Check(All<PasswordBox>(window).Any() && messages.Last().Contains("указан неверно"), "Wrong password");
        Login(window, customer);
        AssertRestricted(window);
        Snap(window, "07-customer");
        Pass("C-01");
        Check(List(window, "Товары").Items.Count == expected, "Customer catalog count");
        Click(window, "Выйти");
        Check(All<PasswordBox>(window).Any(), "Return to login");
        Pass("C-02");

        var manager = Account("Менеджер");
        Login(window, manager);
        var search = Field<TextBox>(window, "Поиск по каталогу");
        var filter = Field<ComboBox>(window, Variant.FilterLabel);
        var sort = Field<ComboBox>(window, "Сортировка");
        var first = catalog.First();
        sort.SelectedIndex = 4;
        filter.SelectedItem = Variant.FilterValue(first);
        search.Text = first.Article + " " + first.Manufacturer.Split(' ')[0];
        Check(List(window, "Товары").Items.Count == 1, "Multifield search + filter");
        Check(sort.SelectedIndex == 4, "Sort retained");
        Snap(window, "08-filtered");
        search.Text = "NO_MATCH_123436";
        Check(List(window, "Товары").Items.Count == 0, "No matches");
        search.Clear();
        filter.SelectedIndex = 0;
        var products = List(window, "Товары").Items.Cast<ListBoxItem>().Select(x => (Product)x.Tag).ToArray();
        Check(products.Select(p => p.Price).SequenceEqual(catalog.Select(p => p.Price).OrderByDescending(x => x)), "Price descending");
        Snap(window, "03-manager");
        Pass("M-01");
        Click(window, "Заказы");
        Check(List(window, "Список заказов").Items.Count == 10 && !Buttons(window).Contains("Добавить заказ"), "Read-only orders");
        Snap(window, "04-orders");
        Click(window, "Назад");
        Check(Field<ComboBox>(window, "Сортировка").SelectedIndex == 4, "Back preserves filters");
        Click(window, "Выйти");
        Pass("M-02");

        var adminAccount = Account("Администратор");
        Login(window, adminAccount);
        Snap(window, "09-admin");
        var admin = store.Authenticate(adminAccount[2], adminAccount[3])!;
        var managerSession = store.Authenticate(manager[2], manager[3])!;
        try
        {
            store.DeleteProduct(managerSession, first.Id);
            throw new Exception("Manager bypassed authorization");
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("администратору")) { }

        PhotoPath = Path.Combine(Ui.ImageRoot, "icon.jpg");
        DriveDialog<ProductEditor>(window, "Добавить товар", editor =>
        {
            Set(editor, "Артикул", "UPTEST");
            Set(editor, "Наименование", "Проверочный товар");
            SelectAny(editor, "Категория");
            SelectAny(editor, "Производитель");
            SelectAny(editor, "Поставщик");
            SelectAny(editor, "Единица измерения");
            Set(editor, "Описание", "Проверка EF6");
            Set(editor, "Цена, ₽", "-1");
            Click(editor, "Сохранить");
            Check(messages.Last().Contains("Цена"), "Negative price validated");
            Set(editor, "Цена, ₽", "125,50");
            Set(editor, "Количество на складе", "1");
            Set(editor, "Скидка, %", Variant.Threshold.ToString());
            Click(editor, "Выбрать фото");
            Snap(editor, "10-product-add");
            Click(editor, "Сохранить");
        });
        var added = store.Products().Single(p => p.Article == "UPTEST");
        Check(added.Price == 125.50m && added.Id == catalog.Max(p => p.Id) + 1, "ID and price");
        string oldPhoto = Path.Combine(Ui.ImageRoot, added.Photo!);
        Check(File.Exists(oldPhoto), "Photo file saved");
        var bitmap = Ui.ReadImage(oldPhoto);
        Check(bitmap.PixelWidth <= 300 && bitmap.PixelHeight <= 200, "Photo bounds");
        SelectProduct(window, added.Id);
        Check(CardBackground(List(window, "Товары")) == "#FFFFFFFF", "Threshold equality");
        PhotoPath = Path.Combine(Ui.ImageRoot, "picture.png");
        DriveDialog<ProductEditor>(window, "Редактировать", editor =>
        {
            Check(Field<TextBox>(editor, "ID товара").IsReadOnly, "ID read only");
            Check(Field<TextBox>(editor, "Наименование").Text == added.Name &&
                Field<ComboBox>(editor, "Категория").SelectedValue?.Equals(added.CategoryId) == true &&
                Field<TextBox>(editor, "Описание").Text == added.Description &&
                Field<ComboBox>(editor, "Производитель").SelectedValue?.Equals(added.ManufacturerId) == true &&
                Field<ComboBox>(editor, "Поставщик").SelectedValue?.Equals(added.SupplierId) == true &&
                Field<ComboBox>(editor, "Единица измерения").SelectedValue?.Equals(added.UnitId) == true, "Saved edit values loaded");
            Set(editor, "Скидка, %", (Variant.Threshold + .01m).ToString());
            Click(editor, "Выбрать фото");
            Snap(editor, "05-product-edit");
            Click(editor, "Сохранить");
        });
        SelectProduct(window, added.Id);
        Check(CardBackground(List(window, "Товары")) == "#FF" + Variant.DiscountColor[1..], "Threshold exceeded");
        Check(!File.Exists(oldPhoto) && store.Products().Single(p => p.Id == added.Id).Photo != added.Photo, "Old photo removed");
        DriveDialog<ProductEditor>(window, "Редактировать", editor =>
        {
            Set(editor, "Количество на складе", "0");
            Click(editor, "Сохранить");
        });
        SelectProduct(window, added.Id);
        Check(CardBackground(List(window, "Товары")) == "#FF" + Variant.OutOfStock[1..], "Out of stock precedence");
        Click(window, "Удалить");
        Check(store.Products().All(p => p.Id != added.Id), "Delete unused product");
        SelectProduct(window, first.Id);
        Click(window, "Удалить");
        Check(messages.Last().Contains("входит в заказ") && store.Products().Any(p => p.Id == first.Id), "FK rejection");
        Pass("A-01");

        Click(window, "Заказы");
        DriveDialog<OrderEditor>(window, "Добавить заказ", editor =>
        {
            SelectAny(editor, "Адрес пункта выдачи");
            var selector = Field<ComboBox>(editor, "Артикул товара");
            selector.SelectedValue = first.Id;
            Click(editor, "Записать позицию");
            Snap(editor, "11-order-add");
            Click(editor, "Сохранить");
        });
        var created = store.Orders(admin).MaxBy(o => o.Id)!;
        Check(created.Items.Single().ProductId == first.Id, "Persist line item");
        SelectOrder(window, created.Id);
        DriveDialog<OrderEditor>(window, "Редактировать", editor =>
        {
            Check(Field<DatePicker>(editor, "Дата заказа").SelectedDate == created.OrderedOn &&
                Field<DatePicker>(editor, "Дата выдачи").SelectedDate == created.DeliveryOn &&
                Field<ComboBox>(editor, "Адрес пункта выдачи").SelectedValue?.Equals(created.PickupPointId) == true,
                "Order fields loaded");
            var status = Field<ComboBox>(editor, "Статус заказа");
            Check(status.SelectedValue?.Equals(created.StatusId) == true, "Order status loaded");
            status.SelectedValue = store.Statuses().Single(s => s.Id != created.StatusId).Id;
            Field<DatePicker>(editor, "Дата выдачи").SelectedDate = DateTime.Today.AddDays(1);
            Snap(editor, "06-order-edit");
            Click(editor, "Сохранить");
        });
        Check(store.Orders(admin).Single(o => o.Id == created.Id).StatusId != created.StatusId, "Updated status");
        SelectOrder(window, created.Id);
        var orderList = List(window, "Список заказов");
        orderList.ScrollIntoView(orderList.SelectedItem);
        Snap(window, "12-order-saved");
        Click(window, "Удалить");
        Check(store.Orders(admin).Count == 10 && store.Orders(admin).All(o => o.Id != created.Id), "Deleted order");
        Pass("A-02");
        Click(window, "Выйти");
    }

    private static void AssertRestricted(Window window) => Check(
        !All<TextBox>(window).Any() && !Buttons(window).Contains("Заказы") &&
        !Buttons(window).Contains("Добавить товар"), "Role restrictions");

    private static void Credentials(Window window, string[] account, string password)
    {
        Field<TextBox>(window, "Логин").Text = account[2];
        Field<PasswordBox>(window, "Пароль").Password = password;
    }

    private static void Login(Window window, string[] account)
    {
        Credentials(window, account, account[3]);
        Click(window, "Войти");
        Check(All<TextBlock>(window).Any(t => t.Text == account[1]), "Right user name: " + Title(window));
    }

    private static string Title(Window window) => window.Title + " | " + messages.LastOrDefault();
    private static string[] Buttons(Window window) => All<Button>(window).Select(x => x.Content as string).OfType<string>().ToArray();
    private static void Set(Window win, string field, string text) => Field<TextBox>(win, field).Text = text;
    private static void SelectAny(Window win, string field) => Field<ComboBox>(win, field).SelectedIndex = 0;
    private static ListBox List(Window win, string name) => Field<ListBox>(win, name);
    private static void SelectProduct(Window win, int id) => List(win, "Товары").SelectedItem =
        List(win, "Товары").Items.Cast<ListBoxItem>().Single(i => ((Product)i.Tag).Id == id);
    private static void SelectOrder(Window win, int id) => List(win, "Список заказов").SelectedItem =
        List(win, "Список заказов").Items.Cast<ListBoxItem>().Single(i => ((OrderRow)i.Tag).Id == id);
    private static string CardBackground(ListBox list) => ((Grid)((ListBoxItem)list.SelectedItem).Content).Background.ToString();
    private static void Pass(string id) => log.Add(id + "\tPASS");
    private static void Check(bool condition, string description)
    {
        Trace.WriteLine(description + ": " + condition);
        if (!condition) throw new InvalidOperationException(description);
    }

    private static T Field<T>(Window window, string name) where T : DependencyObject
    {
        window.UpdateLayout();
        return All<T>(window).Single(control => AutomationProperties.GetName(control) == name);
    }

    private static void Click(Window window, string text)
    {
        window.UpdateLayout();
        var button = All<Button>(window).Single(c => Equals(c.Content, text));
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
        window.UpdateLayout();
    }

    private static IEnumerable<T> All<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T match) yield return match;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var child in All<T>(VisualTreeHelper.GetChild(root, i))) yield return child;
    }

    private static void DriveDialog<T>(Window win, string button, Action<T> handler) where T : Window
    {
        dialogFailure = null;
        win.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            var editor = Application.Current.Windows.OfType<T>().SingleOrDefault();
            if (editor is null) return;
            try { handler(editor); }
            catch (Exception ex) { dialogFailure = ex; }
            if (editor.IsVisible)
            {
                editor.Close();
                dialogFailure ??= new InvalidOperationException("Dialog remained open: " + messages.LastOrDefault());
            }
        });
        Click(win, button);
        if (dialogFailure is not null) throw dialogFailure;
        if (messages.LastOrDefault()?.StartsWith("System.") == true) throw new InvalidOperationException(messages.Last());
    }

    private static void Snap(Window window, string filename)
    {
        window.UpdateLayout();
        var content = (FrameworkElement)window.Content;
        int width = (int)Math.Ceiling(content.ActualWidth);
        int height = (int)Math.Ceiling(content.ActualHeight);
        var image = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        image.Render(content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var file = File.Create(Path.Combine(DirectoryPath, filename + ".png"));
        encoder.Save(file);
    }
}
