SET XACT_ABORT ON;
GO
CREATE TABLE dbo.Roles (Id int IDENTITY PRIMARY KEY, Name nvarchar(80) NOT NULL UNIQUE);
CREATE TABLE dbo.Users (
    Id int IDENTITY PRIMARY KEY,
    RoleId int NOT NULL REFERENCES dbo.Roles(Id),
    FullName nvarchar(180) NOT NULL,
    Login nvarchar(160) COLLATE Latin1_General_100_BIN2 NOT NULL UNIQUE,
    Salt binary(16) NOT NULL,
    PasswordHash binary(32) NOT NULL
);
CREATE TABLE dbo.Categories (Id int IDENTITY PRIMARY KEY, Name nvarchar(150) NOT NULL UNIQUE);
CREATE TABLE dbo.Manufacturers (Id int IDENTITY PRIMARY KEY, Name nvarchar(150) NOT NULL UNIQUE);
CREATE TABLE dbo.Suppliers (Id int IDENTITY PRIMARY KEY, Name nvarchar(150) NOT NULL UNIQUE);
CREATE TABLE dbo.Units (Id int IDENTITY PRIMARY KEY, Name nvarchar(40) NOT NULL UNIQUE);
CREATE TABLE dbo.Products (
    Id int PRIMARY KEY,
    Article nvarchar(32) NOT NULL UNIQUE,
    Name nvarchar(260) NOT NULL,
    CategoryId int NOT NULL REFERENCES dbo.Categories(Id),
    Description nvarchar(2000) NOT NULL,
    ManufacturerId int NOT NULL REFERENCES dbo.Manufacturers(Id),
    SupplierId int NOT NULL REFERENCES dbo.Suppliers(Id),
    Price decimal(12,2) NOT NULL CHECK (Price >= 0),
    UnitId int NOT NULL REFERENCES dbo.Units(Id),
    Stock int NOT NULL CHECK (Stock >= 0),
    Discount decimal(5,2) NOT NULL CHECK (Discount BETWEEN 0 AND 100),
    Photo nvarchar(160) NULL
);
CREATE TABLE dbo.PickupPoints (Id int IDENTITY PRIMARY KEY, Name nvarchar(260) NOT NULL);
CREATE TABLE dbo.OrderStatuses (Id int IDENTITY PRIMARY KEY, Name nvarchar(80) NOT NULL UNIQUE);
CREATE TABLE dbo.Orders (
    Id int IDENTITY PRIMARY KEY,
    StatusId int NOT NULL REFERENCES dbo.OrderStatuses(Id),
    PickupPointId int NOT NULL REFERENCES dbo.PickupPoints(Id),
    CustomerId int NULL REFERENCES dbo.Users(Id),
    PickupCode int NULL,
    OrderedOn date NULL,
    DeliveryOn date NOT NULL,
    CONSTRAINT CK_Orders_DateSequence CHECK (OrderedOn IS NULL OR DeliveryOn >= OrderedOn)
);
CREATE TABLE dbo.OrderItems (
    OrderId int NOT NULL REFERENCES dbo.Orders(Id) ON DELETE CASCADE,
    ProductId int NOT NULL REFERENCES dbo.Products(Id),
    Quantity int NOT NULL CHECK (Quantity > 0),
    PRIMARY KEY (OrderId, ProductId)
);
CREATE INDEX IX_OrderItems_ProductId ON dbo.OrderItems(ProductId);
GO
