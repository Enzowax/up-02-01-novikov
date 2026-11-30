namespace TradePractice.Model;

public sealed class UserRole
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class Account
{
    public int Id { get; set; }
    public int RoleId { get; set; }
    public string FullName { get; set; } = "";
    public string Login { get; set; } = "";
    public byte[] Salt { get; set; } = [];
    public byte[] PasswordHash { get; set; } = [];
}

public sealed class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class Manufacturer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class Supplier
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class Unit
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class CatalogProduct
{
    public int Id { get; set; }
    public string Article { get; set; } = "";
    public string Name { get; set; } = "";
    public int CategoryId { get; set; }
    public string Description { get; set; } = "";
    public int ManufacturerId { get; set; }
    public int SupplierId { get; set; }
    public decimal Price { get; set; }
    public int UnitId { get; set; }
    public int Stock { get; set; }
    public decimal Discount { get; set; }
    public string? Photo { get; set; }
}

public sealed class PickupPoint
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class OrderStatus
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class Order
{
    public int Id { get; set; }
    public int StatusId { get; set; }
    public int PickupPointId { get; set; }
    public int? CustomerId { get; set; }
    public int? PickupCode { get; set; }
    public DateTime? OrderedOn { get; set; }
    public DateTime DeliveryOn { get; set; }
}

public sealed class PurchaseLine
{
    public int OrderId { get; set; }
    public int ProductId { get; set; }
    public int Quantity { get; set; }
}
