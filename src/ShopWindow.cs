using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Data.SqlClient;
using System.Data.Entity.Core;
using System.Data.Entity.Infrastructure;

namespace TradePractice;

internal sealed class ShopWindow : Window
{
    private readonly Store store;
    private Session? session;
    private List<Product> products = [];
    private ListBox? catalog;
    private TextBox? search;
    private ComboBox? filter;
    private ComboBox? sorter;
    private TextBlock? count;

    public ShopWindow(Store store)
    {
        this.store = store;
        Ui.ConfigureWindow(this, "Вход");
        Width = 1060;
        Height = 820;
        MinWidth = 800;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowLogin();
    }

    private DockPanel Frame(string caption, Session? identity, bool showLogo = false)
    {
        Title = $"{caption} — {Variant.Shop}";
        var root = new DockPanel { Background = Ui.Theme("Canvas") };
        var band = new Grid { Background = Ui.Theme("Secondary"), Height = 8 };
        DockPanel.SetDock(band, Dock.Top);
        root.Children.Add(band);
        var header = new DockPanel { Margin = new Thickness(25, 16, 25, 14) };
        DockPanel.SetDock(header, Dock.Top);
        if (identity is not null)
        {
            var account = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            account.Children.Add(Ui.Text(identity.FullName, 14, true));
            var logout = Ui.Button("Выйти", ShowLogin);
            logout.Margin = new Thickness(15, 0, 0, 0);
            account.Children.Add(logout);
            DockPanel.SetDock(account, Dock.Right);
            header.Children.Add(account);
        }
        if (showLogo)
        {
            var logo = new Image { Source = Ui.ReadImage(Path.Combine(Ui.ImageRoot, "icon.png")), Width = 46, Height = 46,
                Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 12, 0) };
            DockPanel.SetDock(logo, Dock.Left);
            header.Children.Add(logo);
        }
        header.Children.Add(Ui.Text(caption, 26, true));
        root.Children.Add(header);
        return root;
    }

    private void ShowLogin()
    {
        session = null;
        catalog = null;
        var root = Frame(Variant.Shop, null, showLogo: true);
        var card = new StackPanel { Width = 356, VerticalAlignment = VerticalAlignment.Center };
        card.Children.Add(Ui.Text("Вход", 29, true));
        var login = new TextBox { MaxLength = 160 };
        var password = new PasswordBox { MaxLength = 256 };
        AddLoginField(card, "Логин", login);
        AddLoginField(card, "Пароль", password);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 22, 0, 0) };
        var enter = Ui.Button("Войти", () => Run(() =>
        {
            if (string.IsNullOrWhiteSpace(login.Text) || password.Password.Length == 0)
                throw new InvalidOperationException("Введите логин и пароль.");
            var identity = store.Authenticate(login.Text.Trim(), password.Password);
            if (identity is null) throw new InvalidOperationException("Логин или пароль указан неверно. Проверьте данные и повторите вход.");
            OpenCatalog(identity);
        }), true);
        enter.IsDefault = true;
        actions.Children.Add(enter);
        actions.Children.Add(Ui.Button("Войти как гость", () => Run(() => OpenCatalog(new Session(Role.Guest, "Гость")))));
        card.Children.Add(actions);
        root.Children.Add(new Border { Child = card, Padding = new Thickness(30), BorderThickness = new Thickness(1),
            BorderBrush = Ui.Theme("Line"), HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 55) });
        Content = root;
    }

    private static void AddLoginField(Panel panel, string name, Control field)
    {
        var label = Ui.Text(name, 14, true);
        label.Margin = new Thickness(0, 15, 0, 5);
        panel.Children.Add(label);
        Ui.Label(field, name);
        panel.Children.Add(field);
    }

    private void OpenCatalog(Session identity)
    {
        products = store.Products();
        session = identity;
        ShowCatalog();
    }

    private void ShowCatalog()
    {
        var identity = session!;
        var oldCatalog = catalog;
        string searchValue = oldCatalog is not null && identity.CanBrowseOrders ? search?.Text ?? "" : "";
        string filterValue = oldCatalog is not null && identity.CanBrowseOrders ? filter?.SelectedItem as string ?? "" : "";
        int order = oldCatalog is not null && identity.CanBrowseOrders ? sorter?.SelectedIndex ?? 0 : 0;
        var root = Frame("Каталог товаров", identity, showLogo: true);
        var body = new DockPanel { Margin = new Thickness(25, 0, 25, 20) };
        root.Children.Add(body);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(actions, Dock.Top);
        body.Children.Add(actions);
        if (identity.CanBrowseOrders) actions.Children.Add(Ui.Button("Заказы", () => Run(ShowOrders)));
        if (identity.CanManage)
        {
            actions.Children.Add(Ui.Button("Добавить товар", () => Run(() => EditProduct(null)), true));
            actions.Children.Add(Ui.Button("Редактировать", () => Run(() => EditProduct(SelectedProduct()))));
            actions.Children.Add(Ui.Button("Удалить", () => Run(DeleteSelectedProduct)));
        }
        search = null;
        filter = null;
        sorter = null;
        if (identity.CanBrowseOrders)
        {
            var controls = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            DockPanel.SetDock(controls, Dock.Top);
            body.Children.Add(controls);
            search = new TextBox { Text = searchValue, Width = 265, MaxLength = 260 };
            var filterNames = Variant.Key == "bikes" ? new[] { "0–11,99 %", "12–18,99 %", "19 % и более" } :
                products.Select(Variant.FilterValue).Distinct().OrderBy(value => value).ToArray();
            var options = new[] { Variant.FilterAll }.Concat(filterNames).ToArray();
            filter = new ComboBox { ItemsSource = options, Width = 195, SelectedItem = options.Contains(filterValue) ? filterValue : options[0] };
            var orders = new List<string> { "По умолчанию", "Остаток ↑", "Остаток ↓", "Цена ↑", "Цена ↓" };
            if (Variant.SortByDiscount) orders.AddRange(["Скидка ↑", "Скидка ↓"]);
            sorter = new ComboBox { ItemsSource = orders, Width = 160, SelectedIndex = Math.Max(order, 0) };
            AddControl(controls, "Поиск по каталогу", search);
            AddControl(controls, Variant.FilterLabel, filter);
            AddControl(controls, "Сортировка", sorter);
            search.TextChanged += (_, _) => RenderProducts();
            filter.SelectionChanged += (_, _) => RenderProducts();
            sorter.SelectionChanged += (_, _) => RenderProducts();
        }
        count = Ui.Text("");
        count.Margin = new Thickness(0, 0, 0, 7);
        DockPanel.SetDock(count, Dock.Top);
        body.Children.Add(count);
        catalog = CardList("Товары");
        if (identity.CanManage)
        {
            catalog.MouseDoubleClick += (_, args) =>
            {
                if (catalog.SelectedItem is ListBoxItem { Tag: Product product })
                {
                    args.Handled = true;
                    Run(() => EditProduct(product));
                }
            };
            catalog.KeyDown += (_, args) =>
            {
                if (args.Key == Key.Enter && catalog.SelectedItem is ListBoxItem { Tag: Product product })
                {
                    args.Handled = true;
                    Run(() => EditProduct(product));
                }
            };
        }
        body.Children.Add(catalog);
        Content = root;
        RenderProducts();
    }

    private static void AddControl(Panel parent, string name, Control element)
    {
        var column = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
        var label = Ui.Text(name, 13, true);
        label.Margin = new Thickness(0, 0, 0, 4);
        column.Children.Add(label);
        Ui.Label(element, name);
        column.Children.Add(element);
        parent.Children.Add(column);
    }

    private static ListBox CardList(string name)
    {
        var list = new ListBox { BorderThickness = new Thickness(0), Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Stretch };
        Ui.Label(list, name);
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        return list;
    }

    /// <summary>Совмещает поиск по нескольким текстовым полям, фильтр и выбранный порядок.</summary>
    private void RenderProducts()
    {
        if (catalog is null || count is null) return;
        var terms = (search?.Text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var activeFilter = filter?.SelectedIndex > 0 ? filter.SelectedItem as string : null;
        var rows = products.Where(product =>
        {
            string searchable = string.Join(" ", product.Article, product.Name, product.Category, product.Description,
                product.Supplier, product.Manufacturer, product.Unit);
            return terms.All(term => searchable.Contains(term, StringComparison.CurrentCultureIgnoreCase)) &&
                (activeFilter is null || activeFilter == Variant.FilterValue(product));
        });
        rows = sorter?.SelectedIndex switch
        {
            1 => rows.OrderBy(p => p.Stock),
            2 => rows.OrderByDescending(p => p.Stock),
            3 => rows.OrderBy(p => p.Price),
            4 => rows.OrderByDescending(p => p.Price),
            5 => rows.OrderBy(p => p.Discount),
            6 => rows.OrderByDescending(p => p.Discount),
            _ => rows
        };
        catalog.Items.Clear();
        foreach (var product in rows) catalog.Items.Add(ProductCard(product));
        count.Text = catalog.Items.Count == 0 ? "Товары не найдены" : $"Товаров в списке: {catalog.Items.Count}";
    }

    private static ListBoxItem ProductCard(Product product)
    {
        string background = product.Stock == 0 ? Variant.OutOfStock :
            product.Discount > Variant.Threshold ? Variant.DiscountColor : "#FFFFFF";
        var row = new Grid { Background = Ui.Brush(background), MinHeight = 126 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
        var photo = new Image { Source = Ui.Photo(product.Photo), Stretch = Stretch.Uniform, Height = 108 };
        row.Children.Add(Ui.Box(photo, new Thickness(8)));
        var details = new StackPanel();
        details.Children.Add(Ui.Text($"{product.Category} | {product.Name}", 15, true));
        details.Children.Add(Ui.Text($"Описание: {product.Description}"));
        details.Children.Add(Ui.Text($"Производитель: {product.Manufacturer}"));
        details.Children.Add(Ui.Text($"Поставщик: {product.Supplier}"));
        var price = Ui.Text("Цена: ");
        if (product.Discount > 0)
        {
            var original = new Run($"{product.Price:N2} ₽") { Foreground = Brushes.DarkRed, TextDecorations = TextDecorations.Strikethrough };
            price.Inlines.Add(original);
            price.Inlines.Add(new Run($"  {decimal.Round(product.Price * (100 - product.Discount) / 100, 2, MidpointRounding.AwayFromZero):N2} ₽")
                { Foreground = Brushes.Black, FontWeight = FontWeights.Bold });
        }
        else price.Inlines.Add(new Run($"{product.Price:N2} ₽"));
        details.Children.Add(price);
        details.Children.Add(Ui.Text($"Ед. измерения: {product.Unit}    Остаток: {product.Stock}    Артикул: {product.Article}"));
        var mid = Ui.Box(details, new Thickness(10, 7, 10, 7));
        Grid.SetColumn(mid, 1);
        row.Children.Add(mid);
        var discount = Ui.Text($"Действующая\nскидка\n{product.Discount:0.##} %", 15, true);
        discount.TextAlignment = TextAlignment.Center;
        var badge = Ui.Box(discount, new Thickness(5));
        Grid.SetColumn(badge, 2);
        row.Children.Add(badge);
        if (background == "#483D8B")
        {
            // Светлые поля сохраняют читаемость красной и чёрной цены на тёмно-фиолетовой строке.
            mid.Background = Ui.Brush("#F7F5FF");
            mid.Margin = new Thickness(6, 5, 6, 5);
            discount.Foreground = Brushes.White;
        }
        return MakeItem(row, product, product.Article + " " + product.Name);
    }

    private static ListBoxItem MakeItem(Grid content, object itemValue, string label)
    {
        var item = new ListBoxItem { Content = content, Tag = itemValue, Margin = new Thickness(0, 0, 0, 7),
            Padding = new Thickness(2), HorizontalContentAlignment = HorizontalAlignment.Stretch };
        Ui.Label(item, label);
        return item;
    }

    private Product SelectedProduct() => catalog?.SelectedItem is ListBoxItem { Tag: Product product } ? product :
        throw new InvalidOperationException("Выберите товар в списке.");

    private void EditProduct(Product? product)
    {
        var identity = session!;
        var editor = new ProductEditor(this, store, identity, product);
        if (editor.ShowDialog() != true) return;
        ReloadCatalog();
        Inform("Товар сохранён.");
    }

    private void DeleteSelectedProduct()
    {
        var product = SelectedProduct();
        if (!Confirm($"Удалить товар «{product.Name}»?")) return;
        try
        {
            store.DeleteProduct(session!, product.Id);
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            throw new InvalidOperationException("Товар входит в заказ. Удаление запрещено.", ex);
        }
        ProductEditor.RemoveUnusedPhoto(store, product.Photo);
        ReloadCatalog();
        Inform("Товар удалён.");
    }

    private void ReloadCatalog()
    {
        products = store.Products();
        ShowCatalog();
    }

    private void ShowOrders()
    {
        var identity = session!;
        var orders = store.Orders(identity);
        var root = Frame("Заказы", identity);
        var body = new DockPanel { Margin = new Thickness(25, 0, 25, 20) };
        root.Children.Add(body);
        var list = CardList("Список заказов");
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(actions, Dock.Top);
        body.Children.Add(actions);
        actions.Children.Add(Ui.Button("Назад", () => Run(ReloadCatalog)));
        OrderRow Selected() => list.SelectedItem is ListBoxItem { Tag: OrderRow row } ? row :
            throw new InvalidOperationException("Выберите заказ в списке.");
        if (identity.CanManage)
        {
            actions.Children.Add(Ui.Button("Добавить заказ", () => Run(() => EditOrder(null)), true));
            actions.Children.Add(Ui.Button("Редактировать", () => Run(() => EditOrder(Selected()))));
            actions.Children.Add(Ui.Button("Удалить", () => Run(() =>
            {
                var chosen = Selected();
                if (!Confirm($"Удалить заказ № {chosen.Id} и его позиции?")) return;
                store.DeleteOrder(identity, chosen.Id);
                ShowOrders();
                Inform("Заказ удалён.");
            })));
            list.MouseDoubleClick += (_, _) =>
            {
                if (list.SelectedItem is ListBoxItem { Tag: OrderRow row }) Run(() => EditOrder(row));
            };
            list.KeyDown += (_, args) =>
            {
                if (args.Key == Key.Enter && list.SelectedItem is ListBoxItem { Tag: OrderRow row })
                {
                    args.Handled = true;
                    Run(() => EditOrder(row));
                }
            };
        }
        foreach (var order in orders) list.Items.Add(OrderCard(order));
        if (orders.Count == 0) body.Children.Add(Ui.Text("Заказов пока нет."));
        else body.Children.Add(list);
        Content = root;
    }

    private static ListBoxItem OrderCard(OrderRow order)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(156) });
        var details = new StackPanel();
        details.Children.Add(Ui.Text($"Заказ № {order.Id} | {string.Join(", ", order.Items.Select(i => $"{i.Article} × {i.Quantity}"))}", 15, true));
        details.Children.Add(Ui.Text($"Статус: {order.Status}"));
        details.Children.Add(Ui.Text($"Пункт выдачи: {order.PickupPoint}"));
        details.Children.Add(Ui.Text($"Дата заказа: {order.OrderedOn?.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) ?? "не указана"}"));
        row.Children.Add(Ui.Box(details, new Thickness(11, 7, 11, 7)));
        var delivery = Ui.Text($"Дата доставки\n{order.DeliveryOn:dd.MM.yyyy}", 14, true);
        delivery.TextAlignment = TextAlignment.Center;
        var deliveryBox = Ui.Box(delivery, new Thickness(7));
        Grid.SetColumn(deliveryBox, 1);
        row.Children.Add(deliveryBox);
        return MakeItem(row, order, $"Заказ № {order.Id}");
    }

    private void EditOrder(OrderRow? order)
    {
        var editor = new OrderEditor(this, store, session!, order);
        if (editor.ShowDialog() != true) return;
        ShowOrders();
        Inform("Заказ сохранён.");
    }

    private bool Confirm(string text)
    {
#if PRACTICE_TEST
        PracticeTest.Message(text);
        return true;
#else
        return MessageBox.Show(this, text, "Подтверждение", MessageBoxButton.YesNo,
            MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
#endif
    }

    private void Inform(string text)
    {
#if PRACTICE_TEST
        PracticeTest.Message(text);
#else
        MessageBox.Show(this, text, "Готово", MessageBoxButton.OK, MessageBoxImage.Information);
#endif
    }

    private void Run(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is SqlException or EntityException or DbUpdateException or IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            #if PRACTICE_TEST
            PracticeTest.Message(ex.ToString());
#else
            MessageBox.Show(this, ex is SqlException or EntityException or DbUpdateException ?
                "Операция с базой данных не выполнена. Проверьте подключение и повторите действие." : ex.Message,
                "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
#endif
        }
    }
}
