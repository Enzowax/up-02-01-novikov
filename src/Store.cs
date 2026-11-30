using System.Data;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.Data.SqlClient;
using System.Security.Cryptography;
using TradePractice.Model;
using EntityProduct = TradePractice.Model.CatalogProduct;
using EntityOrder = TradePractice.Model.Order;
using EntityItem = TradePractice.Model.PurchaseLine;

namespace TradePractice;

internal sealed class Store
{
    /// <summary>Проверяет пароль по хешу PBKDF2 с солью из записи пользователя.</summary>
    /// <param name="login">Логин из импортированной учётной записи.</param>
    /// <param name="password">Пароль с учётом регистра.</param>
    /// <returns>Сеанс с ролью пользователя при совпадении учётных данных.</returns>
    public Session? Authenticate(string login, string password)
    {
        using var db = new TradeContext();
        var account = db.Users.AsNoTracking().SingleOrDefault(user => user.Login == login);
        if (account is null) return null;
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, account.Salt, 120000, HashAlgorithmName.SHA256, 32);
        if (!CryptographicOperations.FixedTimeEquals(actual, account.PasswordHash)) return null;
        Role role = account.RoleId switch
        {
            1 => Role.Administrator,
            2 => Role.Manager,
            3 => Role.Customer,
            _ => throw new InvalidOperationException("Неизвестная роль пользователя.")
        };
        return new Session(role, account.FullName);
    }

    public List<Product> Products()
    {
        using var db = new TradeContext();
        var query =
            from product in db.Products.AsNoTracking()
            join category in db.Categories on product.CategoryId equals category.Id
            join maker in db.Manufacturers on product.ManufacturerId equals maker.Id
            join supplier in db.Suppliers on product.SupplierId equals supplier.Id
            join unit in db.Units on product.UnitId equals unit.Id
            orderby product.Id
            select new { Product = product, Category = category.Name, Maker = maker.Name, Supplier = supplier.Name, Unit = unit.Name };
        return query.AsEnumerable().Select(r => new Product(r.Product.Id, r.Product.Article, r.Product.Name,
            r.Product.CategoryId, r.Category, r.Product.Description, r.Product.ManufacturerId, r.Maker,
            r.Product.SupplierId, r.Supplier, r.Product.Price, r.Product.UnitId, r.Unit,
            r.Product.Stock, r.Product.Discount, r.Product.Photo)).ToList();
    }

    public List<Lookup> Categories() => LookupRows(db => db.Categories.Select(x => new { x.Id, x.Name })
        .AsEnumerable().Select(x => new Lookup(x.Id, x.Name)));
    public List<Lookup> Manufacturers() => LookupRows(db => db.Manufacturers.Select(x => new { x.Id, x.Name })
        .AsEnumerable().Select(x => new Lookup(x.Id, x.Name)));
    public List<Lookup> Suppliers() => LookupRows(db => db.Suppliers.Select(x => new { x.Id, x.Name })
        .AsEnumerable().Select(x => new Lookup(x.Id, x.Name)));
    public List<Lookup> Units() => LookupRows(db => db.Units.Select(x => new { x.Id, x.Name })
        .AsEnumerable().Select(x => new Lookup(x.Id, x.Name)));
    public List<Lookup> Statuses() => LookupRows(db => db.OrderStatuses.Select(x => new { x.Id, x.Name })
        .AsEnumerable().Select(x => new Lookup(x.Id, x.Name)));
    public List<Lookup> PickupPoints() => LookupRows(db => db.PickupPoints.Select(x => new { x.Id, x.Name })
        .AsEnumerable().Select(x => new Lookup(x.Id, x.Name)));

    private static List<Lookup> LookupRows(Func<TradeContext, IEnumerable<Lookup>> query)
    {
        using var db = new TradeContext();
        return query(db).OrderBy(x => x.Name).ToList();
    }

    public List<OrderRow> Orders(Session session)
    {
        if (!session.CanBrowseOrders) throw new InvalidOperationException("Просмотр заказов недоступен для этой роли.");
        using var db = new TradeContext();
        using var transaction = db.Database.BeginTransaction(IsolationLevel.RepeatableRead);
        var orders =
            from order in db.Orders.AsNoTracking()
            join status in db.OrderStatuses on order.StatusId equals status.Id
            join point in db.PickupPoints on order.PickupPointId equals point.Id
            orderby order.Id
            select new { Order = order, Status = status.Name, Point = point.Name };
        var items =
            from item in db.OrderItems.AsNoTracking()
            join product in db.Products on item.ProductId equals product.Id
            orderby item.ProductId
            select new { item.OrderId, item.ProductId, product.Article, item.Quantity };
        var byOrder = items.ToLookup(item => item.OrderId, item => new OrderItem(item.ProductId, item.Article, item.Quantity));
        var result = orders.AsEnumerable().Select(r => new OrderRow(r.Order.Id, r.Order.StatusId, r.Status,
            r.Order.PickupPointId, r.Point, r.Order.OrderedOn, r.Order.DeliveryOn, byOrder[r.Order.Id].ToList())).ToList();
        transaction.Commit();
        return result;
    }

    /// <summary>Сохраняет карточку товара. Для нового товара вычисляет очередной ID внутри транзакции.</summary>
    public void SaveProduct(Session session, int? id, ProductDraft draft)
    {
        RequireAdmin(session);
        using var db = new TradeContext();
        using var transaction = db.Database.BeginTransaction(IsolationLevel.Serializable);
        EntityProduct product;
        if (id is int existing)
            product = db.Products.Find(existing) ?? throw new InvalidOperationException("Товар уже удалён.");
        else
        {
            product = new EntityProduct { Id = (db.Products.Max(p => (int?)p.Id) ?? 0) + 1 };
            db.Products.Add(product);
        }
        product.Article = draft.Article;
        product.Name = draft.Name;
        product.CategoryId = draft.CategoryId;
        product.Description = draft.Description;
        product.ManufacturerId = draft.ManufacturerId;
        product.SupplierId = draft.SupplierId;
        product.Price = draft.Price;
        product.UnitId = draft.UnitId;
        product.Stock = draft.Stock;
        product.Discount = draft.Discount;
        product.Photo = draft.Photo;
        try
        {
            db.SaveChanges();
            transaction.Commit();
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is SqlException { Number: 2601 or 2627 })
        {
            throw new InvalidOperationException("Товар с таким артикулом уже существует. Проверьте артикул.", ex);
        }
    }

    public void DeleteProduct(Session session, int id)
    {
        RequireAdmin(session);
        using var db = new TradeContext();
        if (db.OrderItems.Any(item => item.ProductId == id))
            throw new InvalidOperationException("Товар входит в заказ. Удаление запрещено.");
        var product = db.Products.Find(id) ?? throw new InvalidOperationException("Товар уже удалён.");
        db.Products.Remove(product);
        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is SqlException { Number: 547 })
        {
            throw new InvalidOperationException("Товар входит в заказ. Удаление запрещено.", ex);
        }
    }

    /// <summary>Сохраняет заказ и его позиции атомарно, сохраняя импортированные сведения о клиенте.</summary>
    public void SaveOrder(Session session, int? id, OrderDraft draft)
    {
        RequireAdmin(session);
        if (draft.Items.Count == 0) throw new InvalidOperationException("Добавьте хотя бы одну позицию.");
        using var db = new TradeContext();
        using var transaction = db.Database.BeginTransaction();
        EntityOrder order;
        if (id is int existing)
            order = db.Orders.Find(existing) ?? throw new InvalidOperationException("Заказ уже удалён.");
        else
        {
            order = new EntityOrder();
            db.Orders.Add(order);
        }
        order.StatusId = draft.StatusId;
        order.PickupPointId = draft.PickupPointId;
        order.OrderedOn = draft.OrderedOn;
        order.DeliveryOn = draft.DeliveryOn;
        db.SaveChanges();
        var wanted = draft.Items.ToDictionary(item => item.ProductId);
        var oldItems = db.OrderItems.Where(item => item.OrderId == order.Id).ToList();
        foreach (var old in oldItems)
        {
            if (wanted.Remove(old.ProductId, out var update)) old.Quantity = update.Quantity;
            else db.OrderItems.Remove(old);
        }
        foreach (var item in wanted.Values)
            db.OrderItems.Add(new EntityItem { OrderId = order.Id, ProductId = item.ProductId, Quantity = item.Quantity });
        db.SaveChanges();
        transaction.Commit();
    }

    public void DeleteOrder(Session session, int id)
    {
        RequireAdmin(session);
        using var db = new TradeContext();
        var order = db.Orders.Find(id) ?? throw new InvalidOperationException("Заказ уже удалён.");
        db.Orders.Remove(order);
        db.SaveChanges();
    }

    public bool IsPhotoUsed(string photo)
    {
        using var db = new TradeContext();
        return db.Products.Any(p => p.Photo == photo);
    }

    private static void RequireAdmin(Session session)
    {
        if (!session.CanManage) throw new InvalidOperationException("Действие доступно только администратору.");
    }
}
