namespace TradePractice;

internal static class Variant
{
#if BIKES
    public const string Key = "bikes";
    public const string Shop = "ВелосипедДрайв";
    public const decimal Threshold = 15;
    public const string OutOfStock = "#D0D0D0";
    public const string DiscountColor = "#483D8B";
    public const string FilterLabel = "Диапазон скидки";
    public const string FilterAll = "Все диапазоны";
#elif TOYS
    public const string Key = "toys";
    public const string Shop = "МирИгрушек";
    public const decimal Threshold = 17;
    public const string OutOfStock = "#ADD8E6";
    public const string DiscountColor = "#FFDEAD";
    public const string FilterLabel = "Поставщик";
    public const string FilterAll = "Все поставщики";
#else
    public const string Key = "materials";
    public const string Shop = "СтройМатериалы";
    public const decimal Threshold = 12;
    public const string OutOfStock = "#ADD8E6";
    public const string DiscountColor = "#F4A460";
    public const string FilterLabel = "Производитель";
    public const string FilterAll = "Все производители";
#endif

    public static bool SortByDiscount => Key != "toys";

    public static string FilterValue(Product product) => Key switch
    {
        "bikes" => product.Discount < 12 ? "0–11,99 %" : product.Discount < 19 ? "12–18,99 %" : "19 % и более",
        "toys" => product.Supplier,
        _ => product.Manufacturer
    };
}

internal enum Role
{
    Guest,
    Customer,
    Manager,
    Administrator
}

internal sealed record Session(Role Role, string FullName)
{
    public bool CanBrowseOrders => Role is Role.Manager or Role.Administrator;
    public bool CanManage => Role is Role.Administrator;
}

internal sealed record Lookup(int Id, string Name);
internal sealed record Product(int Id, string Article, string Name, int CategoryId, string Category,
    string Description, int ManufacturerId, string Manufacturer, int SupplierId, string Supplier,
    decimal Price, int UnitId, string Unit, int Stock, decimal Discount, string? Photo);
internal sealed record OrderItem(int ProductId, string Article, int Quantity);
internal sealed record OrderRow(int Id, int StatusId, string Status, int PickupPointId, string PickupPoint,
    DateTime? OrderedOn, DateTime DeliveryOn, List<OrderItem> Items);
internal sealed record ProductDraft(string Article, string Name, int CategoryId, string Description,
    int ManufacturerId, int SupplierId, decimal Price, int UnitId, int Stock, decimal Discount, string? Photo);
internal sealed record OrderDraft(int StatusId, int PickupPointId, DateTime OrderedOn, DateTime DeliveryOn,
    IReadOnlyList<OrderItem> Items);
