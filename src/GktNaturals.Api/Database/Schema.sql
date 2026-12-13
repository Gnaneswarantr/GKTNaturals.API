-- GKT Naturals - SQL Server 2022 schema (idempotent).
-- Mirrors the original EF Core model; safe to run on every start.

IF OBJECT_ID(N'dbo.Roles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Roles
    (
        Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,
        Name        NVARCHAR(80)  NOT NULL,
        Description NVARCHAR(MAX) NULL,
        IsSystem    BIT           NOT NULL CONSTRAINT DF_Roles_IsSystem DEFAULT(0)
    );
END;

IF OBJECT_ID(N'dbo.Permissions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Permissions
    (
        [Key]       NVARCHAR(80)  NOT NULL CONSTRAINT PK_Permissions PRIMARY KEY,
        Module      NVARCHAR(60)  NOT NULL,
        Description NVARCHAR(200) NOT NULL
    );
END;

IF OBJECT_ID(N'dbo.RolePermissions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RolePermissions
    (
        RoleId        INT          NOT NULL,
        PermissionKey NVARCHAR(80) NOT NULL,
        CONSTRAINT PK_RolePermissions PRIMARY KEY (RoleId, PermissionKey),
        CONSTRAINT FK_RolePermissions_Roles_RoleId FOREIGN KEY (RoleId) REFERENCES dbo.Roles (Id) ON DELETE CASCADE,
        CONSTRAINT FK_RolePermissions_Permissions_PermissionKey FOREIGN KEY (PermissionKey) REFERENCES dbo.Permissions ([Key]) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users
    (
        Id                    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
        FullName              NVARCHAR(120) NOT NULL,
        Mobile                NVARCHAR(15)  NOT NULL,
        Email                 NVARCHAR(160) NULL,
        PasswordHash          NVARCHAR(400) NOT NULL,
        RoleId                INT           NOT NULL,
        IsActive              BIT           NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT(1),
        CreatedAt             DATETIME2     NOT NULL,
        LastLoginAt           DATETIME2     NULL,
        RefreshTokenHash      NVARCHAR(MAX) NULL,
        RefreshTokenExpiresAt DATETIME2     NULL,
        InternalNotes         NVARCHAR(MAX) NULL,
        CONSTRAINT FK_Users_Roles_RoleId FOREIGN KEY (RoleId) REFERENCES dbo.Roles (Id) ON DELETE NO ACTION
    );
END;

IF OBJECT_ID(N'dbo.ProductCategories', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProductCategories
    (
        Id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProductCategories PRIMARY KEY,
        Name         NVARCHAR(120) NOT NULL,
        Slug         NVARCHAR(140) NOT NULL,
        Description  NVARCHAR(MAX) NULL,
        ImageUrl     NVARCHAR(MAX) NULL,
        DisplayOrder INT           NOT NULL CONSTRAINT DF_ProductCategories_DisplayOrder DEFAULT(0),
        IsActive     BIT           NOT NULL CONSTRAINT DF_ProductCategories_IsActive DEFAULT(1)
    );
END;

IF OBJECT_ID(N'dbo.Products', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Products
    (
        Id               INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Products PRIMARY KEY,
        Name             NVARCHAR(160) NOT NULL,
        Slug             NVARCHAR(180) NOT NULL,
        CategoryId       INT           NOT NULL,
        ShortDescription NVARCHAR(MAX) NOT NULL,
        Description      NVARCHAR(MAX) NOT NULL,
        Ingredients      NVARCHAR(MAX) NULL,
        UsageStorage     NVARCHAR(MAX) NULL,
        IsActive         BIT           NOT NULL CONSTRAINT DF_Products_IsActive DEFAULT(1),
        IsFeatured       BIT           NOT NULL CONSTRAINT DF_Products_IsFeatured DEFAULT(0),
        CreatedAt        DATETIME2     NOT NULL,
        CONSTRAINT FK_Products_ProductCategories_CategoryId FOREIGN KEY (CategoryId) REFERENCES dbo.ProductCategories (Id) ON DELETE NO ACTION
    );
END;

IF OBJECT_ID(N'dbo.ProductVariants', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProductVariants
    (
        Id               INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProductVariants PRIMARY KEY,
        ProductId        INT           NOT NULL,
        Sku              NVARCHAR(60)  NOT NULL,
        Size             NVARCHAR(40)  NOT NULL,
        Volume           DECIMAL(18,3) NOT NULL,
        Unit             NVARCHAR(10)  NOT NULL,
        Mrp              DECIMAL(18,2) NOT NULL,
        SalePrice        DECIMAL(18,2) NOT NULL,
        StockQuantity    INT           NOT NULL,
        ReservedQuantity INT           NOT NULL CONSTRAINT DF_ProductVariants_Reserved DEFAULT(0),
        ReorderLevel     INT           NOT NULL CONSTRAINT DF_ProductVariants_Reorder DEFAULT(10),
        IsActive         BIT           NOT NULL CONSTRAINT DF_ProductVariants_IsActive DEFAULT(1),
        AvailableStock AS (StockQuantity - ReservedQuantity),
        CONSTRAINT FK_ProductVariants_Products_ProductId FOREIGN KEY (ProductId) REFERENCES dbo.Products (Id) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'dbo.ProductImages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProductImages
    (
        Id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProductImages PRIMARY KEY,
        ProductId    INT           NOT NULL,
        Url          NVARCHAR(500) NOT NULL,
        AltText      NVARCHAR(MAX) NULL,
        DisplayOrder INT           NOT NULL CONSTRAINT DF_ProductImages_DisplayOrder DEFAULT(0),
        IsPrimary    BIT           NOT NULL CONSTRAINT DF_ProductImages_IsPrimary DEFAULT(0),
        CONSTRAINT FK_ProductImages_Products_ProductId FOREIGN KEY (ProductId) REFERENCES dbo.Products (Id) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'dbo.Coupons', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Coupons
    (
        Id                 INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Coupons PRIMARY KEY,
        Code               NVARCHAR(40)  NOT NULL,
        Description        NVARCHAR(MAX) NULL,
        Type               INT           NOT NULL,
        Value              DECIMAL(18,2) NOT NULL,
        MinimumOrderAmount DECIMAL(18,2) NOT NULL,
        MaxDiscountAmount  DECIMAL(18,2) NULL,
        StartsAt           DATETIME2     NOT NULL,
        EndsAt             DATETIME2     NULL,
        UsageLimit         INT           NULL,
        PerCustomerLimit   INT           NULL,
        IsActive           BIT           NOT NULL CONSTRAINT DF_Coupons_IsActive DEFAULT(1)
    );
END;

IF OBJECT_ID(N'dbo.CouponUsages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CouponUsages
    (
        Id             INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CouponUsages PRIMARY KEY,
        CouponId       INT           NOT NULL,
        UserId         INT           NOT NULL,
        OrderId        INT           NOT NULL,
        DiscountAmount DECIMAL(18,2) NOT NULL,
        UsedAt         DATETIME2     NOT NULL,
        CONSTRAINT FK_CouponUsages_Coupons_CouponId FOREIGN KEY (CouponId) REFERENCES dbo.Coupons (Id) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'dbo.Combos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Combos
    (
        Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Combos PRIMARY KEY,
        Name        NVARCHAR(160) NOT NULL,
        Slug        NVARCHAR(180) NOT NULL,
        Description NVARCHAR(MAX) NULL,
        ImageUrl    NVARCHAR(MAX) NULL,
        ComboPrice  DECIMAL(18,2) NOT NULL,
        StartsAt    DATETIME2 NULL,
        EndsAt      DATETIME2 NULL,
        IsActive    BIT NOT NULL CONSTRAINT DF_Combos_IsActive DEFAULT(1)
    );
END;

IF OBJECT_ID(N'dbo.ComboItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ComboItems
    (
        Id               INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ComboItems PRIMARY KEY,
        ComboId          INT NOT NULL,
        ProductVariantId INT NOT NULL,
        Quantity         INT NOT NULL CONSTRAINT DF_ComboItems_Quantity DEFAULT(1),
        CONSTRAINT FK_ComboItems_Combos_ComboId FOREIGN KEY (ComboId) REFERENCES dbo.Combos (Id) ON DELETE CASCADE,
        CONSTRAINT FK_ComboItems_ProductVariants_ProductVariantId FOREIGN KEY (ProductVariantId) REFERENCES dbo.ProductVariants (Id) ON DELETE NO ACTION
    );
END;

IF OBJECT_ID(N'dbo.Carts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Carts
    (
        Id         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Carts PRIMARY KEY,
        CartKey    NVARCHAR(64) NOT NULL,
        CouponCode NVARCHAR(MAX) NULL,
        UserId     INT NULL,
        CreatedAt  DATETIME2 NOT NULL,
        UpdatedAt  DATETIME2 NOT NULL,
        CONSTRAINT FK_Carts_Users_UserId FOREIGN KEY (UserId) REFERENCES dbo.Users (Id) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'dbo.CartItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CartItems
    (
        Id               INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CartItems PRIMARY KEY,
        CartId           INT NOT NULL,
        ProductVariantId INT NULL,
        ComboId          INT NULL,
        Quantity         INT NOT NULL,
        CONSTRAINT FK_CartItems_Carts_CartId FOREIGN KEY (CartId) REFERENCES dbo.Carts (Id) ON DELETE CASCADE,
        CONSTRAINT FK_CartItems_ProductVariants_ProductVariantId FOREIGN KEY (ProductVariantId) REFERENCES dbo.ProductVariants (Id) ON DELETE CASCADE,
        CONSTRAINT FK_CartItems_Combos_ComboId FOREIGN KEY (ComboId) REFERENCES dbo.Combos (Id) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'dbo.WishlistItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WishlistItems
    (
        Id        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_WishlistItems PRIMARY KEY,
        UserId    INT NOT NULL,
        ProductId INT NOT NULL,
        CreatedAt DATETIME2 NOT NULL,
        CONSTRAINT FK_WishlistItems_Users_UserId FOREIGN KEY (UserId) REFERENCES dbo.Users (Id) ON DELETE CASCADE,
        CONSTRAINT FK_WishlistItems_Products_ProductId FOREIGN KEY (ProductId) REFERENCES dbo.Products (Id) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'dbo.SalesOrders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SalesOrders
    (
        Id                 INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SalesOrders PRIMARY KEY,
        OrderNumber        NVARCHAR(30) NOT NULL,
        UserId             INT NOT NULL,
        Status             INT NOT NULL,
        PaymentStatus      INT NOT NULL,
        PaymentMethod      INT NOT NULL,
        SubTotal           DECIMAL(18,2) NOT NULL,
        DiscountTotal      DECIMAL(18,2) NOT NULL,
        DeliveryFee        DECIMAL(18,2) NOT NULL,
        TaxTotal           DECIMAL(18,2) NOT NULL,
        GrandTotal         DECIMAL(18,2) NOT NULL,
        CouponId           INT NULL,
        CouponCode         NVARCHAR(MAX) NULL,
        IdempotencyKey     NVARCHAR(450) NULL,
        Notes              NVARCHAR(MAX) NULL,
        RecipientName      NVARCHAR(MAX) NOT NULL,
        Phone              NVARCHAR(MAX) NOT NULL,
        Line1              NVARCHAR(MAX) NOT NULL,
        Line2              NVARCHAR(MAX) NULL,
        Landmark           NVARCHAR(MAX) NULL,
        City               NVARCHAR(MAX) NOT NULL,
        State              NVARCHAR(MAX) NOT NULL,
        Pincode            NVARCHAR(MAX) NOT NULL,
        PlacedAt           DATETIME2 NOT NULL,
        DeliveredAt        DATETIME2 NULL,
        CancelledAt        DATETIME2 NULL,
        CancellationReason NVARCHAR(MAX) NULL,
        CONSTRAINT FK_SalesOrders_Users_UserId FOREIGN KEY (UserId) REFERENCES dbo.Users (Id) ON DELETE NO ACTION
    );
END;

IF OBJECT_ID(N'dbo.SalesOrderItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SalesOrderItems
    (
        Id               INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SalesOrderItems PRIMARY KEY,
        OrderId          INT NOT NULL,
        ProductVariantId INT NULL,
        ComboId          INT NULL,
        ProductName      NVARCHAR(MAX) NOT NULL,
        VariantSize      NVARCHAR(MAX) NOT NULL,
        Sku              NVARCHAR(MAX) NOT NULL,
        UnitPrice        DECIMAL(18,2) NOT NULL,
        Quantity         INT NOT NULL,
        LineTotal        DECIMAL(18,2) NOT NULL,
        ComboComponents  NVARCHAR(MAX) NULL,
        ImageUrl         NVARCHAR(MAX) NULL,
        CONSTRAINT FK_SalesOrderItems_SalesOrders_OrderId FOREIGN KEY (OrderId) REFERENCES dbo.SalesOrders (Id) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'dbo.OrderStatusHistories', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OrderStatusHistories
    (
        Id              INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_OrderStatusHistories PRIMARY KEY,
        OrderId         INT NOT NULL,
        Status          INT NOT NULL,
        Note            NVARCHAR(MAX) NULL,
        ChangedByUserId INT NULL,
        ChangedAt       DATETIME2 NOT NULL,
        CONSTRAINT FK_OrderStatusHistories_SalesOrders_OrderId FOREIGN KEY (OrderId) REFERENCES dbo.SalesOrders (Id) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'dbo.Payments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Payments
    (
        Id              INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Payments PRIMARY KEY,
        OrderId         INT NOT NULL,
        Method          INT NOT NULL,
        Status          INT NOT NULL,
        Amount          DECIMAL(18,2) NOT NULL,
        GatewayOrderId  NVARCHAR(MAX) NULL,
        GatewayPaymentId NVARCHAR(MAX) NULL,
        FailureReason   NVARCHAR(MAX) NULL,
        GatewayResponse NVARCHAR(MAX) NULL,
        CreatedAt       DATETIME2 NOT NULL,
        PaidAt          DATETIME2 NULL,
        CONSTRAINT FK_Payments_SalesOrders_OrderId FOREIGN KEY (OrderId) REFERENCES dbo.SalesOrders (Id) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'dbo.CustomerAddresses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CustomerAddresses
    (
        Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CustomerAddresses PRIMARY KEY,
        UserId        INT NOT NULL,
        RecipientName NVARCHAR(120) NOT NULL,
        Phone         NVARCHAR(15) NOT NULL,
        Line1         NVARCHAR(MAX) NOT NULL,
        Line2         NVARCHAR(MAX) NULL,
        Landmark      NVARCHAR(MAX) NULL,
        City          NVARCHAR(MAX) NOT NULL,
        State         NVARCHAR(MAX) NOT NULL,
        Pincode       NVARCHAR(6) NOT NULL,
        IsDefault     BIT NOT NULL CONSTRAINT DF_CustomerAddresses_IsDefault DEFAULT(0),
        CreatedAt     DATETIME2 NOT NULL,
        CONSTRAINT FK_CustomerAddresses_Users_UserId FOREIGN KEY (UserId) REFERENCES dbo.Users (Id) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'dbo.DeliveryZones', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DeliveryZones
    (
        Id                    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DeliveryZones PRIMARY KEY,
        Name                  NVARCHAR(120) NOT NULL,
        DeliveryFee           DECIMAL(18,2) NOT NULL,
        FreeDeliveryThreshold DECIMAL(18,2) NOT NULL,
        EstimatedDays         INT NOT NULL CONSTRAINT DF_DeliveryZones_EstimatedDays DEFAULT(3),
        IsActive              BIT NOT NULL CONSTRAINT DF_DeliveryZones_IsActive DEFAULT(1)
    );
END;

IF OBJECT_ID(N'dbo.ServiceablePincodes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ServiceablePincodes
    (
        Id             INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ServiceablePincodes PRIMARY KEY,
        DeliveryZoneId INT NOT NULL,
        Pincode        NVARCHAR(6) NOT NULL,
        CONSTRAINT FK_ServiceablePincodes_DeliveryZones_DeliveryZoneId FOREIGN KEY (DeliveryZoneId) REFERENCES dbo.DeliveryZones (Id) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'dbo.Deliveries', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Deliveries
    (
        Id                INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Deliveries PRIMARY KEY,
        OrderId           INT NOT NULL,
        DeliveryZoneId    INT NULL,
        AssigneeName      NVARCHAR(MAX) NULL,
        AssigneePhone     NVARCHAR(MAX) NULL,
        TrackingReference NVARCHAR(MAX) NULL,
        Status            INT NOT NULL,
        DispatchedAt      DATETIME2 NULL,
        DeliveredAt       DATETIME2 NULL,
        Notes             NVARCHAR(MAX) NULL,
        CONSTRAINT FK_Deliveries_SalesOrders_OrderId FOREIGN KEY (OrderId) REFERENCES dbo.SalesOrders (Id) ON DELETE CASCADE,
        CONSTRAINT FK_Deliveries_DeliveryZones_DeliveryZoneId FOREIGN KEY (DeliveryZoneId) REFERENCES dbo.DeliveryZones (Id) ON DELETE SET NULL
    );
END;

IF OBJECT_ID(N'dbo.DeliveryStatusHistories', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DeliveryStatusHistories
    (
        Id         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DeliveryStatusHistories PRIMARY KEY,
        DeliveryId INT NOT NULL,
        Status     INT NOT NULL,
        Note       NVARCHAR(MAX) NULL,
        ChangedAt  DATETIME2 NOT NULL,
        CONSTRAINT FK_DeliveryStatusHistories_Deliveries_DeliveryId FOREIGN KEY (DeliveryId) REFERENCES dbo.Deliveries (Id) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'dbo.ProductReviews', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProductReviews
    (
        Id        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProductReviews PRIMARY KEY,
        ProductId INT NOT NULL,
        UserId    INT NOT NULL,
        OrderId   INT NULL,
        Rating    INT NOT NULL,
        Comment   NVARCHAR(MAX) NOT NULL,
        Status    INT NOT NULL,
        CreatedAt DATETIME2 NOT NULL,
        CONSTRAINT FK_ProductReviews_Products_ProductId FOREIGN KEY (ProductId) REFERENCES dbo.Products (Id) ON DELETE CASCADE,
        CONSTRAINT FK_ProductReviews_Users_UserId FOREIGN KEY (UserId) REFERENCES dbo.Users (Id) ON DELETE NO ACTION
    );
END;

IF OBJECT_ID(N'dbo.ContactEnquiries', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ContactEnquiries
    (
        Id        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ContactEnquiries PRIMARY KEY,
        Name      NVARCHAR(120) NOT NULL,
        Phone     NVARCHAR(15) NOT NULL,
        Email     NVARCHAR(MAX) NULL,
        Message   NVARCHAR(2000) NOT NULL,
        Status    INT NOT NULL,
        CreatedAt DATETIME2 NOT NULL
    );
END;

IF OBJECT_ID(N'dbo.Banners', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Banners
    (
        Id              INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Banners PRIMARY KEY,
        Title           NVARCHAR(160) NOT NULL,
        Subtitle        NVARCHAR(MAX) NULL,
        DesktopImageUrl NVARCHAR(MAX) NULL,
        MobileImageUrl  NVARCHAR(MAX) NULL,
        CtaLabel        NVARCHAR(MAX) NULL,
        CtaUrl          NVARCHAR(MAX) NULL,
        DisplayOrder    INT NOT NULL CONSTRAINT DF_Banners_DisplayOrder DEFAULT(0),
        StartsAt        DATETIME2 NULL,
        EndsAt          DATETIME2 NULL,
        IsActive        BIT NOT NULL CONSTRAINT DF_Banners_IsActive DEFAULT(1)
    );
END;

IF OBJECT_ID(N'dbo.StaticPages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StaticPages
    (
        Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_StaticPages PRIMARY KEY,
        Slug        NVARCHAR(120) NOT NULL,
        Title       NVARCHAR(MAX) NOT NULL,
        BodyHtml    NVARCHAR(MAX) NOT NULL,
        IsPublished BIT NOT NULL CONSTRAINT DF_StaticPages_IsPublished DEFAULT(1),
        UpdatedAt   DATETIME2 NOT NULL
    );
END;

IF OBJECT_ID(N'dbo.AuditLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLogs
    (
        Id        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditLogs PRIMARY KEY,
        UserId    INT NULL,
        Action    NVARCHAR(80) NOT NULL,
        Entity    NVARCHAR(80) NOT NULL,
        EntityId  NVARCHAR(MAX) NULL,
        Details   NVARCHAR(MAX) NULL,
        CreatedAt DATETIME2 NOT NULL
    );
END;

IF OBJECT_ID(N'dbo.StockTransactions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StockTransactions
    (
        Id               INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_StockTransactions PRIMARY KEY,
        ProductVariantId INT NOT NULL,
        Type             INT NOT NULL,
        Quantity         INT NOT NULL,
        BalanceAfter     INT NOT NULL,
        Reference        NVARCHAR(MAX) NULL,
        Reason           NVARCHAR(MAX) NULL,
        UserId           INT NULL,
        CreatedAt        DATETIME2 NOT NULL,
        CONSTRAINT FK_StockTransactions_ProductVariants_ProductVariantId FOREIGN KEY (ProductVariantId) REFERENCES dbo.ProductVariants (Id) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'dbo.StoreSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StoreSettings
    (
        [Key] NVARCHAR(80) NOT NULL CONSTRAINT PK_StoreSettings PRIMARY KEY,
        Value NVARCHAR(1000) NOT NULL
    );
END;

-- Indexes -------------------------------------------------------------

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Roles_Name' AND object_id = OBJECT_ID('dbo.Roles'))
    CREATE UNIQUE INDEX IX_Roles_Name ON dbo.Roles (Name);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_RolePermissions_PermissionKey' AND object_id = OBJECT_ID('dbo.RolePermissions'))
    CREATE INDEX IX_RolePermissions_PermissionKey ON dbo.RolePermissions (PermissionKey);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Users_Mobile' AND object_id = OBJECT_ID('dbo.Users'))
    CREATE UNIQUE INDEX IX_Users_Mobile ON dbo.Users (Mobile);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Users_Email' AND object_id = OBJECT_ID('dbo.Users'))
    CREATE UNIQUE INDEX IX_Users_Email ON dbo.Users (Email) WHERE [Email] IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Users_RoleId' AND object_id = OBJECT_ID('dbo.Users'))
    CREATE INDEX IX_Users_RoleId ON dbo.Users (RoleId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ProductCategories_Slug' AND object_id = OBJECT_ID('dbo.ProductCategories'))
    CREATE UNIQUE INDEX IX_ProductCategories_Slug ON dbo.ProductCategories (Slug);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Products_Slug' AND object_id = OBJECT_ID('dbo.Products'))
    CREATE UNIQUE INDEX IX_Products_Slug ON dbo.Products (Slug);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Products_Name' AND object_id = OBJECT_ID('dbo.Products'))
    CREATE INDEX IX_Products_Name ON dbo.Products (Name);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Products_CategoryId' AND object_id = OBJECT_ID('dbo.Products'))
    CREATE INDEX IX_Products_CategoryId ON dbo.Products (CategoryId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ProductVariants_Sku' AND object_id = OBJECT_ID('dbo.ProductVariants'))
    CREATE UNIQUE INDEX IX_ProductVariants_Sku ON dbo.ProductVariants (Sku);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ProductVariants_ProductId' AND object_id = OBJECT_ID('dbo.ProductVariants'))
    CREATE INDEX IX_ProductVariants_ProductId ON dbo.ProductVariants (ProductId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ProductImages_ProductId' AND object_id = OBJECT_ID('dbo.ProductImages'))
    CREATE INDEX IX_ProductImages_ProductId ON dbo.ProductImages (ProductId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Coupons_Code' AND object_id = OBJECT_ID('dbo.Coupons'))
    CREATE UNIQUE INDEX IX_Coupons_Code ON dbo.Coupons (Code);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_CouponUsages_CouponId' AND object_id = OBJECT_ID('dbo.CouponUsages'))
    CREATE INDEX IX_CouponUsages_CouponId ON dbo.CouponUsages (CouponId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Combos_Slug' AND object_id = OBJECT_ID('dbo.Combos'))
    CREATE UNIQUE INDEX IX_Combos_Slug ON dbo.Combos (Slug);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ComboItems_ComboId' AND object_id = OBJECT_ID('dbo.ComboItems'))
    CREATE INDEX IX_ComboItems_ComboId ON dbo.ComboItems (ComboId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Carts_CartKey' AND object_id = OBJECT_ID('dbo.Carts'))
    CREATE UNIQUE INDEX IX_Carts_CartKey ON dbo.Carts (CartKey);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Carts_UserId' AND object_id = OBJECT_ID('dbo.Carts'))
    CREATE INDEX IX_Carts_UserId ON dbo.Carts (UserId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_CartItems_CartId' AND object_id = OBJECT_ID('dbo.CartItems'))
    CREATE INDEX IX_CartItems_CartId ON dbo.CartItems (CartId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_WishlistItems_UserId_ProductId' AND object_id = OBJECT_ID('dbo.WishlistItems'))
    CREATE UNIQUE INDEX IX_WishlistItems_UserId_ProductId ON dbo.WishlistItems (UserId, ProductId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_SalesOrders_OrderNumber' AND object_id = OBJECT_ID('dbo.SalesOrders'))
    CREATE UNIQUE INDEX IX_SalesOrders_OrderNumber ON dbo.SalesOrders (OrderNumber);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_SalesOrders_IdempotencyKey' AND object_id = OBJECT_ID('dbo.SalesOrders'))
    CREATE UNIQUE INDEX IX_SalesOrders_IdempotencyKey ON dbo.SalesOrders (IdempotencyKey) WHERE [IdempotencyKey] IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_SalesOrders_PlacedAt' AND object_id = OBJECT_ID('dbo.SalesOrders'))
    CREATE INDEX IX_SalesOrders_PlacedAt ON dbo.SalesOrders (PlacedAt);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_SalesOrders_UserId' AND object_id = OBJECT_ID('dbo.SalesOrders'))
    CREATE INDEX IX_SalesOrders_UserId ON dbo.SalesOrders (UserId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_SalesOrderItems_OrderId' AND object_id = OBJECT_ID('dbo.SalesOrderItems'))
    CREATE INDEX IX_SalesOrderItems_OrderId ON dbo.SalesOrderItems (OrderId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_OrderStatusHistories_OrderId' AND object_id = OBJECT_ID('dbo.OrderStatusHistories'))
    CREATE INDEX IX_OrderStatusHistories_OrderId ON dbo.OrderStatusHistories (OrderId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Payments_OrderId' AND object_id = OBJECT_ID('dbo.Payments'))
    CREATE INDEX IX_Payments_OrderId ON dbo.Payments (OrderId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_CustomerAddresses_UserId' AND object_id = OBJECT_ID('dbo.CustomerAddresses'))
    CREATE INDEX IX_CustomerAddresses_UserId ON dbo.CustomerAddresses (UserId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ServiceablePincodes_Pincode' AND object_id = OBJECT_ID('dbo.ServiceablePincodes'))
    CREATE UNIQUE INDEX IX_ServiceablePincodes_Pincode ON dbo.ServiceablePincodes (Pincode);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ServiceablePincodes_DeliveryZoneId' AND object_id = OBJECT_ID('dbo.ServiceablePincodes'))
    CREATE INDEX IX_ServiceablePincodes_DeliveryZoneId ON dbo.ServiceablePincodes (DeliveryZoneId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Deliveries_OrderId' AND object_id = OBJECT_ID('dbo.Deliveries'))
    CREATE UNIQUE INDEX IX_Deliveries_OrderId ON dbo.Deliveries (OrderId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_DeliveryStatusHistories_DeliveryId' AND object_id = OBJECT_ID('dbo.DeliveryStatusHistories'))
    CREATE INDEX IX_DeliveryStatusHistories_DeliveryId ON dbo.DeliveryStatusHistories (DeliveryId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ProductReviews_ProductId_UserId' AND object_id = OBJECT_ID('dbo.ProductReviews'))
    CREATE UNIQUE INDEX IX_ProductReviews_ProductId_UserId ON dbo.ProductReviews (ProductId, UserId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ProductReviews_UserId' AND object_id = OBJECT_ID('dbo.ProductReviews'))
    CREATE INDEX IX_ProductReviews_UserId ON dbo.ProductReviews (UserId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_StaticPages_Slug' AND object_id = OBJECT_ID('dbo.StaticPages'))
    CREATE UNIQUE INDEX IX_StaticPages_Slug ON dbo.StaticPages (Slug);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AuditLogs_CreatedAt' AND object_id = OBJECT_ID('dbo.AuditLogs'))
    CREATE INDEX IX_AuditLogs_CreatedAt ON dbo.AuditLogs (CreatedAt);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_StockTransactions_CreatedAt' AND object_id = OBJECT_ID('dbo.StockTransactions'))
    CREATE INDEX IX_StockTransactions_CreatedAt ON dbo.StockTransactions (CreatedAt);
