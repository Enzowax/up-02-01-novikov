using System.Windows;
using System.Windows.Controls;

namespace TradePractice;

internal sealed class OrderEditor : EditWindow
{
    private readonly Store store;
    private readonly Session session;
    private readonly OrderRow? original;
    private readonly ComboBox status;
    private readonly ComboBox pickup;
    private readonly DatePicker ordered;
    private readonly DatePicker delivery;
    private readonly ListBox positions;
    private readonly List<OrderItem> items;
    private readonly List<Product> products;

    public OrderEditor(Window owner, Store store, Session session, OrderRow? order)
        : base(owner, order is null ? "Добавление заказа" : "Редактирование заказа")
    {
        this.store = store;
        this.session = session;
        original = order;
        if (order is not null) Input("Номер заказа", order.Id.ToString(), readOnly: true);
        var allStatuses = store.Statuses();
        status = Pick("Статус заказа", allStatuses, order?.StatusId ?? allStatuses.First(x => x.Name == "Новый").Id);
        pickup = Pick("Адрес пункта выдачи", store.PickupPoints(), order?.PickupPointId);
        ordered = new DatePicker { SelectedDate = order is null ? DateTime.Today : order.OrderedOn };
        delivery = new DatePicker { SelectedDate = order?.DeliveryOn ?? DateTime.Today };
        AddField("Дата заказа", ordered);
        AddField("Дата выдачи", delivery);
        if (order is not null && order.OrderedOn is null)
            Fields.Children.Add(Ui.Text("В исходной таблице была некорректная дата. Укажите её перед сохранением."));
        items = order?.Items.ToList() ?? [];
        products = store.Products();
        var heading = Ui.Text("Позиции заказа", 16, true);
        heading.Margin = new Thickness(0, 12, 0, 5);
        Fields.Children.Add(heading);
        var selector = Pick("Артикул товара", products.Select(p => new Lookup(p.Id, $"{p.Article} | {p.Name}")).ToList(), null);
        var quantity = Input("Количество позиции", "1", 10);
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        Fields.Children.Add(controls);
        positions = new ListBox { Height = 165, DisplayMemberPath = "Text" };
        Ui.Label(positions, "Позиции заказа");
        controls.Children.Add(Ui.Button("Записать позицию", () => Run(() =>
        {
            int productId = Selected(selector, "Артикул товара");
            if (!int.TryParse(quantity.Text, out int value) || value <= 0)
                throw new InvalidOperationException("Укажите положительное целое количество позиции.");
            var product = products.First(p => p.Id == productId);
            items.RemoveAll(item => item.ProductId == productId);
            items.Add(new OrderItem(productId, product.Article, value));
            Refresh();
        })));
        controls.Children.Add(Ui.Button("Убрать позицию", () => Run(() =>
        {
            if (positions.SelectedItem is not PositionRow chosen)
                throw new InvalidOperationException("Выберите позицию в списке.");
            items.Remove(chosen.Item);
            Refresh();
        })));
        positions.SelectionChanged += (_, _) =>
        {
            if (positions.SelectedItem is not PositionRow chosen) return;
            selector.SelectedValue = chosen.Item.ProductId;
            quantity.Text = chosen.Item.Quantity.ToString();
        };
        Fields.Children.Add(positions);
        Refresh();
    }

    private sealed record PositionRow(OrderItem Item)
    {
        public string Text => $"{Item.Article} × {Item.Quantity}";
    }

    private void Refresh() => positions.ItemsSource = items.OrderBy(x => x.Article).Select(x => new PositionRow(x)).ToArray();

    protected override void Save()
    {
        if (ordered.SelectedDate is not DateTime start || delivery.SelectedDate is not DateTime end)
            throw new InvalidOperationException("Выберите корректные даты заказа и выдачи.");
        if (end < start) throw new InvalidOperationException("Дата выдачи не может быть раньше даты заказа.");
        if (items.Count == 0) throw new InvalidOperationException("Добавьте хотя бы одну позицию заказа.");
        store.SaveOrder(session, original?.Id,
            new OrderDraft(Selected(status, "Статус заказа"), Selected(pickup, "Адрес пункта выдачи"), start, end, items));
    }
}
