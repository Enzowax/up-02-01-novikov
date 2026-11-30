using System.Data.Entity;
using System.Data.Entity.Core.EntityClient;
using System.Data.Entity.SqlServer;
using System.Data.SqlClient;

namespace TradePractice.Model;

public sealed class TradeConfiguration : DbConfiguration
{
    public TradeConfiguration()
    {
        SetProviderFactory("System.Data.SqlClient", SqlClientFactory.Instance);
        SetProviderServices("System.Data.SqlClient", SqlProviderServices.Instance);
    }
}

/// <summary>Контекст EF6 Database First с метаданными из модели Trade.edmx.</summary>
[DbConfigurationType(typeof(TradeConfiguration))]
public sealed class TradeContext : DbContext
{
    static TradeContext() => Database.SetInitializer<TradeContext>(null);

    public TradeContext() : base(new EntityConnection(BuildConnectionString()), true) { }

    public DbSet<UserRole> Roles { get; set; } = null!;
    public DbSet<Account> Users { get; set; } = null!;
    public DbSet<Category> Categories { get; set; } = null!;
    public DbSet<Manufacturer> Manufacturers { get; set; } = null!;
    public DbSet<Supplier> Suppliers { get; set; } = null!;
    public DbSet<Unit> Units { get; set; } = null!;
    public DbSet<CatalogProduct> Products { get; set; } = null!;
    public DbSet<PickupPoint> PickupPoints { get; set; } = null!;
    public DbSet<OrderStatus> OrderStatuses { get; set; } = null!;
    public DbSet<Order> Orders { get; set; } = null!;
    public DbSet<PurchaseLine> OrderItems { get; set; } = null!;

    private static string BuildConnectionString()
    {
        var provider = new SqlConnectionStringBuilder
        {
            DataSource = Environment.GetEnvironmentVariable("UP0201_SQL_SERVER") ?? @"(localdb)\UP0201",
            InitialCatalog = "UP0201_" + Variant.Key + Environment.GetEnvironmentVariable("UP0201_DB_SUFFIX"),
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            ConnectTimeout = 5
        };
        return new EntityConnectionStringBuilder
        {
            Provider = "System.Data.SqlClient",
            ProviderConnectionString = provider.ConnectionString,
            Metadata = "res://*/Model.Trade.csdl|res://*/Model.Trade.ssdl|res://*/Model.Trade.msl"
        }.ConnectionString;
    }
}
