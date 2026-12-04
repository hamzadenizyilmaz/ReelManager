-- ReelManager 1.0.0 — Microsoft SQL Server Core Schema (001_CreateTables.sql)
-- ReelManager 1.0.0 — Microsoft SQL Server Core Schema (T-SQL)

-- ============================================================================
-- 1. AUTHENTICATION & SECURITY
-- ============================================================================
IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
CREATE TABLE dbo.Users (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Username NVARCHAR(191) NOT NULL UNIQUE,
    Email NVARCHAR(191) NOT NULL UNIQUE,
    FirstName NVARCHAR(191) NOT NULL,
    LastName NVARCHAR(191) NOT NULL,
    PasswordHash NVARCHAR(MAX) NOT NULL,
    SecurityStamp NVARCHAR(191) NOT NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    IsLockedOut BIT NOT NULL DEFAULT 0,
    LockedOutUntil DATETIME2 NULL,
    FailedLoginCount INTEGER NOT NULL DEFAULT 0,
    MustChangePassword BIT NOT NULL DEFAULT 0,
    MfaEnabled BIT NOT NULL DEFAULT 0,
    MfaSecretProtected NVARCHAR(MAX) NULL,
    Language NVARCHAR(MAX) NOT NULL DEFAULT 'en',
    Theme NVARCHAR(MAX) NOT NULL DEFAULT 'system',
    LastLoginAt DATETIME2 NULL,
    LastLoginIp NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL
);
GO

IF OBJECT_ID(N'dbo.Roles', N'U') IS NULL
CREATE TABLE dbo.Roles (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Name NVARCHAR(191) NOT NULL UNIQUE,
    DisplayName NVARCHAR(191) NOT NULL,
    Description NVARCHAR(MAX) NULL,
    IsSystem BIT NOT NULL DEFAULT 0,
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL
);
GO

IF OBJECT_ID(N'dbo.Permissions', N'U') IS NULL
CREATE TABLE dbo.Permissions (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Code NVARCHAR(191) NOT NULL UNIQUE,
    Module NVARCHAR(191) NOT NULL,
    Description NVARCHAR(MAX) NOT NULL
);
GO

IF OBJECT_ID(N'dbo.UserRoles', N'U') IS NULL
CREATE TABLE dbo.UserRoles (
    UserId BIGINT NOT NULL,
    RoleId BIGINT NOT NULL,
    AssignedAt DATETIME2 NOT NULL,
    PRIMARY KEY (UserId, RoleId),
    FOREIGN KEY (UserId) REFERENCES Users(Id),
    FOREIGN KEY (RoleId) REFERENCES Roles(Id)
);
GO

IF OBJECT_ID(N'dbo.RolePermissions', N'U') IS NULL
CREATE TABLE dbo.RolePermissions (
    RoleId BIGINT NOT NULL,
    PermissionId BIGINT NOT NULL,
    PRIMARY KEY (RoleId, PermissionId),
    FOREIGN KEY (RoleId) REFERENCES Roles(Id),
    FOREIGN KEY (PermissionId) REFERENCES Permissions(Id)
);
GO

IF OBJECT_ID(N'dbo.UserSessions', N'U') IS NULL
CREATE TABLE dbo.UserSessions (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    SessionId NVARCHAR(191) NOT NULL UNIQUE,
    UserId BIGINT NOT NULL,
    ClientType NVARCHAR(191) NOT NULL DEFAULT 'web',
    DeviceName NVARCHAR(191) NULL,
    IpAddress NVARCHAR(191) NULL,
    UserAgent NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2 NOT NULL,
    LastActivityAt DATETIME2 NOT NULL,
    ExpiresAt DATETIME2 NOT NULL,
    RevokedAt DATETIME2 NULL,
    FOREIGN KEY (UserId) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.RefreshTokens', N'U') IS NULL
CREATE TABLE dbo.RefreshTokens (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TokenHash NVARCHAR(191) NOT NULL UNIQUE,
    FamilyId NVARCHAR(191) NOT NULL,
    SessionId NVARCHAR(191) NOT NULL,
    UserId BIGINT NOT NULL,
    ExpiresAt DATETIME2 NOT NULL,
    CreatedAt DATETIME2 NOT NULL,
    UsedAt DATETIME2 NULL,
    RevokedAt DATETIME2 NULL,
    ReplacedByTokenHash NVARCHAR(191) NULL,
    FOREIGN KEY (UserId) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.RecoveryCodes', N'U') IS NULL
CREATE TABLE dbo.RecoveryCodes (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    UserId BIGINT NOT NULL,
    CodeHash NVARCHAR(191) NOT NULL,
    UsedAt DATETIME2 NULL,
    CreatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (UserId) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.ApiKeys', N'U') IS NULL
CREATE TABLE dbo.ApiKeys (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    UserId BIGINT NOT NULL,
    Name NVARCHAR(191) NOT NULL,
    KeyPrefix NVARCHAR(191) NOT NULL,
    KeyHash NVARCHAR(191) NOT NULL UNIQUE,
    ScopesJson NVARCHAR(MAX) NOT NULL DEFAULT '[]',
    IsActive BIT NOT NULL DEFAULT 1,
    ExpiresAt DATETIME2 NULL,
    LastUsedAt DATETIME2 NULL,
    CreatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (UserId) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.SecurityEvents', N'U') IS NULL
CREATE TABLE dbo.SecurityEvents (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    UserId BIGINT NULL,
    EventType NVARCHAR(191) NOT NULL,
    Severity NVARCHAR(191) NOT NULL DEFAULT 'info',
    IpAddress NVARCHAR(191) NULL,
    UserAgent NVARCHAR(MAX) NULL,
    DetailsJson NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (UserId) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.AuditLogs', N'U') IS NULL
CREATE TABLE dbo.AuditLogs (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    UserId BIGINT NULL,
    Action NVARCHAR(191) NOT NULL,
    EntityType NVARCHAR(191) NOT NULL,
    EntityId NVARCHAR(191) NULL,
    Method NVARCHAR(191) NULL,
    Path NVARCHAR(MAX) NULL,
    StatusCode INTEGER NULL,
    OldValueJson NVARCHAR(MAX) NULL,
    NewValueJson NVARCHAR(MAX) NULL,
    IpAddress NVARCHAR(191) NULL,
    UserAgent NVARCHAR(MAX) NULL,
    CorrelationId NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (UserId) REFERENCES Users(Id)
);
GO

-- ============================================================================
-- 2. COMPONENT MASTER DATA
-- ============================================================================
IF OBJECT_ID(N'dbo.Categories', N'U') IS NULL
CREATE TABLE dbo.Categories (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ParentId BIGINT NULL,
    Slug NVARCHAR(191) NOT NULL UNIQUE,
    NameEn NVARCHAR(191) NOT NULL,
    NameTr NVARCHAR(191) NOT NULL,
    DescriptionEn NVARCHAR(MAX) NULL,
    DescriptionTr NVARCHAR(MAX) NULL,
    SortOrder INTEGER NOT NULL DEFAULT 0,
    IsActive BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (ParentId) REFERENCES Categories(Id)
);
GO

IF OBJECT_ID(N'dbo.Manufacturers', N'U') IS NULL
CREATE TABLE dbo.Manufacturers (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Name NVARCHAR(191) NOT NULL UNIQUE,
    Website NVARCHAR(MAX) NULL,
    Country NVARCHAR(191) NULL,
    Notes NVARCHAR(MAX) NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL
);
GO

IF OBJECT_ID(N'dbo.Packages', N'U') IS NULL
CREATE TABLE dbo.Packages (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Name NVARCHAR(191) NOT NULL UNIQUE,
    Footprint NVARCHAR(191) NULL,
    MountingType NVARCHAR(191) NOT NULL DEFAULT 'SMD',
    PinCount INTEGER NULL,
    DimensionsMm NVARCHAR(MAX) NULL,
    Description NVARCHAR(MAX) NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL
);
GO

IF OBJECT_ID(N'dbo.Components', N'U') IS NULL
CREATE TABLE dbo.Components (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ComponentCode NVARCHAR(191) NOT NULL UNIQUE,
    InternalPartNumber NVARCHAR(191) NOT NULL UNIQUE,
    ManufacturerPartNumber NVARCHAR(191) NOT NULL,
    Sku NVARCHAR(191) NOT NULL UNIQUE,
    Name NVARCHAR(191) NOT NULL,
    Description NVARCHAR(MAX) NULL,
    CategoryId BIGINT NOT NULL,
    SubcategoryId BIGINT NULL,
    ManufacturerId BIGINT NULL,
    PackageId BIGINT NULL,
    Footprint NVARCHAR(191) NULL,
    MountingType NVARCHAR(191) NOT NULL DEFAULT 'SMD',
    LifecycleStatus NVARCHAR(191) NOT NULL DEFAULT 'Active',
    RohsStatus NVARCHAR(191) NOT NULL DEFAULT 'Compliant',
    ReachStatus NVARCHAR(191) NOT NULL DEFAULT 'Compliant',
    MinimumStock INTEGER NOT NULL DEFAULT 0,
    TargetStock INTEGER NOT NULL DEFAULT 0,
    ReorderLevel INTEGER NOT NULL DEFAULT 0,
    UnitCost DECIMAL(18,4) NOT NULL DEFAULT 0,
    Currency NVARCHAR(191) NOT NULL DEFAULT 'USD',
    PrimaryValue NVARCHAR(191) NULL,
    PrimaryValueNormalized DECIMAL(18,4) NULL,
    PrimaryUnit NVARCHAR(191) NULL,
    DatasheetUrl NVARCHAR(MAX) NULL,
    ProductImageUrl NVARCHAR(MAX) NULL,
    Barcode NVARCHAR(191) NULL,
    QrCode NVARCHAR(191) NULL,
    TagsJson NVARCHAR(MAX) NOT NULL DEFAULT '[]',
    Notes NVARCHAR(MAX) NULL,
    Status NVARCHAR(191) NOT NULL DEFAULT 'Active',
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (CategoryId) REFERENCES Categories(Id),
    FOREIGN KEY (SubcategoryId) REFERENCES Categories(Id),
    FOREIGN KEY (ManufacturerId) REFERENCES Manufacturers(Id),
    FOREIGN KEY (PackageId) REFERENCES Packages(Id)
);
GO

IF OBJECT_ID(N'dbo.ComponentAttributeDefinitions', N'U') IS NULL
CREATE TABLE dbo.ComponentAttributeDefinitions (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    CategoryId BIGINT NOT NULL,
    AttributeKey NVARCHAR(191) NOT NULL,
    LabelEn NVARCHAR(191) NOT NULL,
    LabelTr NVARCHAR(191) NOT NULL,
    DataType NVARCHAR(191) NOT NULL DEFAULT 'text',
    DefaultUnit NVARCHAR(191) NULL,
    IsFilterable BIT NOT NULL DEFAULT 1,
    IsRequired BIT NOT NULL DEFAULT 0,
    SortOrder INTEGER NOT NULL DEFAULT 0,
    UNIQUE (CategoryId, AttributeKey),
    FOREIGN KEY (CategoryId) REFERENCES Categories(Id)
);
GO

IF OBJECT_ID(N'dbo.ComponentAttributes', N'U') IS NULL
CREATE TABLE dbo.ComponentAttributes (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ComponentId BIGINT NOT NULL,
    AttributeKey NVARCHAR(191) NOT NULL,
    DisplayValue NVARCHAR(191) NOT NULL,
    NumericValue DECIMAL(18,4) NULL,
    Unit NVARCHAR(191) NULL,
    NormalizedValue DECIMAL(18,4) NULL,
    BaseUnit NVARCHAR(191) NULL,
    UNIQUE (ComponentId, AttributeKey),
    FOREIGN KEY (ComponentId) REFERENCES Components(Id)
);
GO

IF OBJECT_ID(N'dbo.ComponentAlternatives', N'U') IS NULL
CREATE TABLE dbo.ComponentAlternatives (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ComponentId BIGINT NOT NULL,
    AlternativeComponentId BIGINT NOT NULL,
    MatchType NVARCHAR(191) NOT NULL DEFAULT 'DropIn',
    Notes NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2 NOT NULL,
    UNIQUE (ComponentId, AlternativeComponentId),
    FOREIGN KEY (ComponentId) REFERENCES Components(Id),
    FOREIGN KEY (AlternativeComponentId) REFERENCES Components(Id)
);
GO

IF OBJECT_ID(N'dbo.Datasheets', N'U') IS NULL
CREATE TABLE dbo.Datasheets (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ComponentId BIGINT NOT NULL,
    Title NVARCHAR(191) NOT NULL,
    SourceUrl NVARCHAR(MAX) NULL,
    LocalFilePath NVARCHAR(MAX) NULL,
    FileHash NVARCHAR(MAX) NULL,
    FileSizeBytes INTEGER NULL,
    Version NVARCHAR(191) NULL,
    IsPrimary BIT NOT NULL DEFAULT 0,
    CreatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (ComponentId) REFERENCES Components(Id)
);
GO

IF OBJECT_ID(N'dbo.Attachments', N'U') IS NULL
CREATE TABLE dbo.Attachments (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    EntityType NVARCHAR(191) NOT NULL,
    EntityId BIGINT NOT NULL,
    FileName NVARCHAR(191) NOT NULL,
    ContentType NVARCHAR(191) NOT NULL,
    StoragePath NVARCHAR(MAX) NOT NULL,
    FileSizeBytes INTEGER NOT NULL,
    Sha256Hash NVARCHAR(191) NOT NULL,
    UploadedBy BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (UploadedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.ComponentAttachments', N'U') IS NULL
CREATE TABLE dbo.ComponentAttachments (
    ComponentId BIGINT NOT NULL,
    AttachmentId BIGINT NOT NULL,
    PRIMARY KEY (ComponentId, AttachmentId),
    FOREIGN KEY (ComponentId) REFERENCES Components(Id),
    FOREIGN KEY (AttachmentId) REFERENCES Attachments(Id)
);
GO

-- ============================================================================
-- 3. WAREHOUSE & LOCATIONS
-- ============================================================================
IF OBJECT_ID(N'dbo.Warehouses', N'U') IS NULL
CREATE TABLE dbo.Warehouses (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Code NVARCHAR(191) NOT NULL UNIQUE,
    Name NVARCHAR(191) NOT NULL,
    Description NVARCHAR(MAX) NULL,
    Address NVARCHAR(MAX) NULL,
    IsDefault BIT NOT NULL DEFAULT 0,
    IsActive BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL
);
GO

IF OBJECT_ID(N'dbo.StorageLocations', N'U') IS NULL
CREATE TABLE dbo.StorageLocations (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    WarehouseId BIGINT NOT NULL,
    ParentId BIGINT NULL,
    Code NVARCHAR(191) NOT NULL UNIQUE,
    Name NVARCHAR(191) NOT NULL,
    LocationType NVARCHAR(191) NOT NULL DEFAULT 'Bin',
    QrCode NVARCHAR(191) NULL,
    Description NVARCHAR(MAX) NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (WarehouseId) REFERENCES Warehouses(Id),
    FOREIGN KEY (ParentId) REFERENCES StorageLocations(Id)
);
GO

-- ============================================================================
-- 4. PROCUREMENT (SUPPLIERS DEFINED BEFORE REELS FOR FK)
-- ============================================================================
IF OBJECT_ID(N'dbo.Suppliers', N'U') IS NULL
CREATE TABLE dbo.Suppliers (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Code NVARCHAR(191) NOT NULL UNIQUE,
    Name NVARCHAR(191) NOT NULL UNIQUE,
    Website NVARCHAR(MAX) NULL,
    ContactName NVARCHAR(MAX) NULL,
    ContactEmail NVARCHAR(MAX) NULL,
    Phone NVARCHAR(MAX) NULL,
    Address NVARCHAR(MAX) NULL,
    DefaultCurrency NVARCHAR(191) NOT NULL DEFAULT 'USD',
    LeadTimeDays INTEGER NULL,
    Notes NVARCHAR(MAX) NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL
);
GO

IF OBJECT_ID(N'dbo.SupplierComponents', N'U') IS NULL
CREATE TABLE dbo.SupplierComponents (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    SupplierId BIGINT NOT NULL,
    ComponentId BIGINT NOT NULL,
    SupplierPartNumber NVARCHAR(191) NOT NULL,
    UnitPrice DECIMAL(18,4) NOT NULL DEFAULT 0,
    Currency NVARCHAR(191) NOT NULL DEFAULT 'USD',
    MinimumOrderQuantity INTEGER NOT NULL DEFAULT 1,
    LeadTimeDays INTEGER NULL,
    ProductUrl NVARCHAR(MAX) NULL,
    IsPreferred BIT NOT NULL DEFAULT 0,
    LastUpdatedAt DATETIME2 NOT NULL,
    UNIQUE (SupplierId, ComponentId, SupplierPartNumber),
    FOREIGN KEY (SupplierId) REFERENCES Suppliers(Id),
    FOREIGN KEY (ComponentId) REFERENCES Components(Id)
);
GO

IF OBJECT_ID(N'dbo.PurchaseOrders', N'U') IS NULL
CREATE TABLE dbo.PurchaseOrders (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    OrderNumber NVARCHAR(191) NOT NULL UNIQUE,
    SupplierId BIGINT NOT NULL,
    WarehouseId BIGINT NULL,
    Status NVARCHAR(191) NOT NULL DEFAULT 'Draft',
    Currency NVARCHAR(191) NOT NULL DEFAULT 'USD',
    ExchangeRate DECIMAL(18,4) NOT NULL DEFAULT 1,
    SubtotalAmount DECIMAL(18,4) NOT NULL DEFAULT 0,
    ShippingCost DECIMAL(18,4) NOT NULL DEFAULT 0,
    TaxAmount DECIMAL(18,4) NOT NULL DEFAULT 0,
    TotalAmount DECIMAL(18,4) NOT NULL DEFAULT 0,
    OrderDate DATETIME2 NOT NULL,
    ExpectedDeliveryDate DATETIME2 NULL,
    Notes NVARCHAR(MAX) NULL,
    CreatedBy BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (SupplierId) REFERENCES Suppliers(Id),
    FOREIGN KEY (WarehouseId) REFERENCES Warehouses(Id),
    FOREIGN KEY (CreatedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.PurchaseOrderItems', N'U') IS NULL
CREATE TABLE dbo.PurchaseOrderItems (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    PurchaseOrderId BIGINT NOT NULL,
    ComponentId BIGINT NOT NULL,
    SupplierPartNumber NVARCHAR(191) NULL,
    OrderedQuantity INTEGER NOT NULL,
    ReceivedQuantity INTEGER NOT NULL DEFAULT 0,
    UnitPrice DECIMAL(18,4) NOT NULL DEFAULT 0,
    LineTotal DECIMAL(18,4) NOT NULL DEFAULT 0,
    Notes NVARCHAR(MAX) NULL,
    FOREIGN KEY (PurchaseOrderId) REFERENCES PurchaseOrders(Id),
    FOREIGN KEY (ComponentId) REFERENCES Components(Id)
);
GO

IF OBJECT_ID(N'dbo.GoodsReceipts', N'U') IS NULL
CREATE TABLE dbo.GoodsReceipts (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ReceiptNumber NVARCHAR(191) NOT NULL UNIQUE,
    PurchaseOrderId BIGINT NOT NULL,
    WarehouseId BIGINT NOT NULL,
    IdempotencyKey NVARCHAR(191) NULL,
    ReceivedBy BIGINT NULL,
    ReceivedAt DATETIME2 NOT NULL,
    Notes NVARCHAR(MAX) NULL,
    FOREIGN KEY (PurchaseOrderId) REFERENCES PurchaseOrders(Id),
    FOREIGN KEY (WarehouseId) REFERENCES Warehouses(Id),
    FOREIGN KEY (ReceivedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.GoodsReceiptItems', N'U') IS NULL
CREATE TABLE dbo.GoodsReceiptItems (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    GoodsReceiptId BIGINT NOT NULL,
    PurchaseOrderItemId BIGINT NOT NULL,
    ComponentId BIGINT NOT NULL,
    QuantityReceived INTEGER NOT NULL,
    StorageLocationId BIGINT NULL,
    CreatedReelId BIGINT NULL,
    LotNumber NVARCHAR(191) NULL,
    DateCode NVARCHAR(191) NULL,
    UnitCost DECIMAL(18,4) NOT NULL DEFAULT 0,
    FOREIGN KEY (GoodsReceiptId) REFERENCES GoodsReceipts(Id),
    FOREIGN KEY (PurchaseOrderItemId) REFERENCES PurchaseOrderItems(Id),
    FOREIGN KEY (ComponentId) REFERENCES Components(Id)
);
GO

IF OBJECT_ID(N'dbo.SupplierPriceHistory', N'U') IS NULL
CREATE TABLE dbo.SupplierPriceHistory (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    SupplierId BIGINT NOT NULL,
    ComponentId BIGINT NOT NULL,
    UnitPrice DECIMAL(18,4) NOT NULL,
    Currency NVARCHAR(191) NOT NULL DEFAULT 'USD',
    QuantityBreak INTEGER NOT NULL DEFAULT 1,
    Source NVARCHAR(191) NOT NULL DEFAULT 'Manual',
    RecordedAt DATETIME2 NOT NULL,
    FOREIGN KEY (SupplierId) REFERENCES Suppliers(Id),
    FOREIGN KEY (ComponentId) REFERENCES Components(Id)
);
GO

-- ============================================================================
-- 5. PHYSICAL REEL MANAGEMENT
-- ============================================================================
IF OBJECT_ID(N'dbo.ReelLots', N'U') IS NULL
CREATE TABLE dbo.ReelLots (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ComponentId BIGINT NOT NULL,
    LotNumber NVARCHAR(191) NOT NULL,
    BatchNumber NVARCHAR(191) NULL,
    DateCode NVARCHAR(191) NULL,
    ManufacturingDate DATETIME2 NULL,
    ExpirationDate DATETIME2 NULL,
    MslLevel NVARCHAR(191) NULL,
    CreatedAt DATETIME2 NOT NULL,
    UNIQUE (ComponentId, LotNumber),
    FOREIGN KEY (ComponentId) REFERENCES Components(Id)
);
GO

IF OBJECT_ID(N'dbo.Reels', N'U') IS NULL
CREATE TABLE dbo.Reels (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ReelCode NVARCHAR(191) NOT NULL UNIQUE,
    ComponentId BIGINT NOT NULL,
    ParentReelId BIGINT NULL,
    ReelLotId BIGINT NULL,
    StockForm NVARCHAR(191) NOT NULL DEFAULT 'Reel',
    Barcode NVARCHAR(191) NULL,
    QrCode NVARCHAR(191) NULL,
    ManufacturerId BIGINT NULL,
    SupplierId BIGINT NULL,
    PurchaseOrderId BIGINT NULL,
    LotNumber NVARCHAR(191) NULL,
    BatchNumber NVARCHAR(191) NULL,
    DateCode NVARCHAR(191) NULL,
    SerialNumber NVARCHAR(191) NULL,
    InitialQuantity INTEGER NOT NULL DEFAULT 0,
    CurrentQuantity INTEGER NOT NULL DEFAULT 0,
    AvailableQuantity INTEGER NOT NULL DEFAULT 0,
    ReservedQuantity INTEGER NOT NULL DEFAULT 0,
    DamagedQuantity INTEGER NOT NULL DEFAULT 0,
    QuarantineQuantity INTEGER NOT NULL DEFAULT 0,
    UnitCost DECIMAL(18,4) NOT NULL DEFAULT 0,
    Currency NVARCHAR(191) NOT NULL DEFAULT 'USD',
    WarehouseId BIGINT NOT NULL,
    StorageLocationId BIGINT NULL,
    ReceivedDate DATETIME2 NOT NULL,
    ManufacturingDate DATETIME2 NULL,
    ExpirationDate DATETIME2 NULL,
    MslLevel NVARCHAR(191) NULL,
    OpenedDate DATETIME2 NULL,
    MoistureExposureHours DECIMAL(18,4) NOT NULL DEFAULT 0,
    Status NVARCHAR(191) NOT NULL DEFAULT 'Active',
    IsLegacyInventory BIT NOT NULL DEFAULT 0,
    Notes NVARCHAR(MAX) NULL,
    RowVersion INTEGER NOT NULL DEFAULT 1,
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL,
    CHECK (CurrentQuantity >= 0),
    CHECK (AvailableQuantity >= 0),
    CHECK (ReservedQuantity >= 0),
    CHECK (DamagedQuantity >= 0),
    CHECK (QuarantineQuantity >= 0),
    FOREIGN KEY (ComponentId) REFERENCES Components(Id),
    FOREIGN KEY (ParentReelId) REFERENCES Reels(Id),
    FOREIGN KEY (ReelLotId) REFERENCES ReelLots(Id),
    FOREIGN KEY (ManufacturerId) REFERENCES Manufacturers(Id),
    FOREIGN KEY (SupplierId) REFERENCES Suppliers(Id),
    FOREIGN KEY (PurchaseOrderId) REFERENCES PurchaseOrders(Id),
    FOREIGN KEY (WarehouseId) REFERENCES Warehouses(Id),
    FOREIGN KEY (StorageLocationId) REFERENCES StorageLocations(Id)
);
GO

IF OBJECT_ID(N'dbo.ReelHistory', N'U') IS NULL
CREATE TABLE dbo.ReelHistory (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ReelId BIGINT NOT NULL,
    EventType NVARCHAR(191) NOT NULL,
    QuantityDelta INTEGER NOT NULL DEFAULT 0,
    QuantityBefore INTEGER NOT NULL DEFAULT 0,
    QuantityAfter INTEGER NOT NULL DEFAULT 0,
    FromLocationId BIGINT NULL,
    ToLocationId BIGINT NULL,
    ReferenceType NVARCHAR(191) NULL,
    ReferenceId BIGINT NULL,
    PerformedBy BIGINT NULL,
    Notes NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (ReelId) REFERENCES Reels(Id),
    FOREIGN KEY (PerformedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.ReelSplits', N'U') IS NULL
CREATE TABLE dbo.ReelSplits (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ParentReelId BIGINT NOT NULL,
    ChildReelId BIGINT NOT NULL,
    SplitQuantity INTEGER NOT NULL,
    PerformedBy BIGINT NULL,
    Notes NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (ParentReelId) REFERENCES Reels(Id),
    FOREIGN KEY (ChildReelId) REFERENCES Reels(Id),
    FOREIGN KEY (PerformedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.ReelExposureHistory', N'U') IS NULL
CREATE TABLE dbo.ReelExposureHistory (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ReelId BIGINT NOT NULL,
    Action NVARCHAR(191) NOT NULL,
    AmbientTempC DECIMAL(18,4) NULL,
    AmbientHumidityPct DECIMAL(18,4) NULL,
    DurationHours DECIMAL(18,4) NOT NULL DEFAULT 0,
    PerformedBy BIGINT NULL,
    Notes NVARCHAR(MAX) NULL,
    RecordedAt DATETIME2 NOT NULL,
    FOREIGN KEY (ReelId) REFERENCES Reels(Id),
    FOREIGN KEY (PerformedBy) REFERENCES Users(Id)
);
GO

-- ============================================================================
-- 6. INVENTORY & STOCK MOVEMENTS
-- ============================================================================
IF OBJECT_ID(N'dbo.InventoryBalances', N'U') IS NULL
CREATE TABLE dbo.InventoryBalances (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ComponentId BIGINT NOT NULL,
    WarehouseId BIGINT NOT NULL,
    StorageLocationId BIGINT NULL,
    TotalQuantity INTEGER NOT NULL DEFAULT 0,
    AvailableQuantity INTEGER NOT NULL DEFAULT 0,
    ReservedQuantity INTEGER NOT NULL DEFAULT 0,
    QuarantineQuantity INTEGER NOT NULL DEFAULT 0,
    DamagedQuantity INTEGER NOT NULL DEFAULT 0,
    UpdatedAt DATETIME2 NOT NULL,
    UNIQUE (ComponentId, WarehouseId, StorageLocationId),
    FOREIGN KEY (ComponentId) REFERENCES Components(Id),
    FOREIGN KEY (WarehouseId) REFERENCES Warehouses(Id),
    FOREIGN KEY (StorageLocationId) REFERENCES StorageLocations(Id)
);
GO

IF OBJECT_ID(N'dbo.StockMovements', N'U') IS NULL
CREATE TABLE dbo.StockMovements (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    MovementNumber NVARCHAR(191) NOT NULL UNIQUE,
    ComponentId BIGINT NOT NULL,
    ReelId BIGINT NULL,
    WarehouseId BIGINT NOT NULL,
    StorageLocationId BIGINT NULL,
    MovementType NVARCHAR(191) NOT NULL,
    Quantity INTEGER NOT NULL,
    QuantityBefore INTEGER NOT NULL,
    QuantityAfter INTEGER NOT NULL,
    UnitCost DECIMAL(18,4) NOT NULL DEFAULT 0,
    Currency NVARCHAR(191) NOT NULL DEFAULT 'USD',
    ReferenceType NVARCHAR(191) NULL,
    ReferenceId BIGINT NULL,
    IdempotencyKey NVARCHAR(191) NULL,
    Reason NVARCHAR(MAX) NULL,
    Notes NVARCHAR(MAX) NULL,
    PerformedBy BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (ComponentId) REFERENCES Components(Id),
    FOREIGN KEY (ReelId) REFERENCES Reels(Id),
    FOREIGN KEY (WarehouseId) REFERENCES Warehouses(Id),
    FOREIGN KEY (StorageLocationId) REFERENCES StorageLocations(Id),
    FOREIGN KEY (PerformedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.StockTransfers', N'U') IS NULL
CREATE TABLE dbo.StockTransfers (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TransferNumber NVARCHAR(191) NOT NULL UNIQUE,
    FromWarehouseId BIGINT NOT NULL,
    ToWarehouseId BIGINT NOT NULL,
    Status NVARCHAR(191) NOT NULL DEFAULT 'Completed',
    Notes NVARCHAR(MAX) NULL,
    PerformedBy BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (FromWarehouseId) REFERENCES Warehouses(Id),
    FOREIGN KEY (ToWarehouseId) REFERENCES Warehouses(Id),
    FOREIGN KEY (PerformedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.StockTransferItems', N'U') IS NULL
CREATE TABLE dbo.StockTransferItems (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    StockTransferId BIGINT NOT NULL,
    ComponentId BIGINT NOT NULL,
    ReelId BIGINT NULL,
    FromLocationId BIGINT NULL,
    ToLocationId BIGINT NULL,
    Quantity INTEGER NOT NULL,
    FOREIGN KEY (StockTransferId) REFERENCES StockTransfers(Id),
    FOREIGN KEY (ComponentId) REFERENCES Components(Id),
    FOREIGN KEY (ReelId) REFERENCES Reels(Id)
);
GO

IF OBJECT_ID(N'dbo.StockReservations', N'U') IS NULL
CREATE TABLE dbo.StockReservations (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ReservationCode NVARCHAR(191) NOT NULL UNIQUE,
    ComponentId BIGINT NOT NULL,
    ReelId BIGINT NULL,
    WarehouseId BIGINT NOT NULL,
    Quantity INTEGER NOT NULL,
    ReleasedQuantity INTEGER NOT NULL DEFAULT 0,
    ConsumedQuantity INTEGER NOT NULL DEFAULT 0,
    ReferenceType NVARCHAR(191) NOT NULL,
    ReferenceId BIGINT NOT NULL,
    Status NVARCHAR(191) NOT NULL DEFAULT 'Active',
    ReservedBy BIGINT NULL,
    ExpiresAt DATETIME2 NULL,
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (ComponentId) REFERENCES Components(Id),
    FOREIGN KEY (ReelId) REFERENCES Reels(Id),
    FOREIGN KEY (WarehouseId) REFERENCES Warehouses(Id),
    FOREIGN KEY (ReservedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.StockCounts', N'U') IS NULL
CREATE TABLE dbo.StockCounts (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    CountNumber NVARCHAR(191) NOT NULL UNIQUE,
    WarehouseId BIGINT NOT NULL,
    Status NVARCHAR(191) NOT NULL DEFAULT 'Open',
    Notes NVARCHAR(MAX) NULL,
    CreatedBy BIGINT NULL,
    CompletedBy BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL,
    CompletedAt DATETIME2 NULL,
    FOREIGN KEY (WarehouseId) REFERENCES Warehouses(Id),
    FOREIGN KEY (CreatedBy) REFERENCES Users(Id),
    FOREIGN KEY (CompletedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.StockCountItems', N'U') IS NULL
CREATE TABLE dbo.StockCountItems (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    StockCountId BIGINT NOT NULL,
    ComponentId BIGINT NOT NULL,
    ReelId BIGINT NULL,
    StorageLocationId BIGINT NULL,
    SystemQuantity INTEGER NOT NULL,
    CountedQuantity INTEGER NULL,
    Difference INTEGER NOT NULL DEFAULT 0,
    Notes NVARCHAR(MAX) NULL,
    FOREIGN KEY (StockCountId) REFERENCES StockCounts(Id),
    FOREIGN KEY (ComponentId) REFERENCES Components(Id),
    FOREIGN KEY (ReelId) REFERENCES Reels(Id)
);
GO

IF OBJECT_ID(N'dbo.StockAdjustments', N'U') IS NULL
CREATE TABLE dbo.StockAdjustments (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    AdjustmentNumber NVARCHAR(191) NOT NULL UNIQUE,
    ComponentId BIGINT NOT NULL,
    ReelId BIGINT NULL,
    WarehouseId BIGINT NOT NULL,
    QuantityDelta INTEGER NOT NULL,
    Reason NVARCHAR(MAX) NOT NULL,
    Notes NVARCHAR(MAX) NULL,
    PerformedBy BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (ComponentId) REFERENCES Components(Id),
    FOREIGN KEY (ReelId) REFERENCES Reels(Id),
    FOREIGN KEY (WarehouseId) REFERENCES Warehouses(Id),
    FOREIGN KEY (PerformedBy) REFERENCES Users(Id)
);
GO

-- ============================================================================
-- 7. ENGINEERING (PROJECTS & BOM)
-- ============================================================================
IF OBJECT_ID(N'dbo.Projects', N'U') IS NULL
CREATE TABLE dbo.Projects (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Code NVARCHAR(191) NOT NULL UNIQUE,
    Name NVARCHAR(191) NOT NULL,
    Description NVARCHAR(MAX) NULL,
    Status NVARCHAR(191) NOT NULL DEFAULT 'Active',
    CurrentRevision NVARCHAR(191) NOT NULL DEFAULT 'Rev 1.0',
    PcbLayerCount INTEGER NULL,
    PcbDimensionsMm NVARCHAR(191) NULL,
    PcbThicknessMm NVARCHAR(191) NULL,
    PcbSurfaceFinish NVARCHAR(191) NULL,
    Notes NVARCHAR(MAX) NULL,
    CreatedBy BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (CreatedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.ProjectMembers', N'U') IS NULL
CREATE TABLE dbo.ProjectMembers (
    ProjectId BIGINT NOT NULL,
    UserId BIGINT NOT NULL,
    Role NVARCHAR(191) NOT NULL DEFAULT 'Member',
    AddedAt DATETIME2 NOT NULL,
    PRIMARY KEY (ProjectId, UserId),
    FOREIGN KEY (ProjectId) REFERENCES Projects(Id),
    FOREIGN KEY (UserId) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.ProjectFiles', N'U') IS NULL
CREATE TABLE dbo.ProjectFiles (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ProjectId BIGINT NOT NULL,
    FileCategory NVARCHAR(191) NOT NULL DEFAULT 'General',
    FileName NVARCHAR(191) NOT NULL,
    ContentType NVARCHAR(191) NOT NULL,
    StoragePath NVARCHAR(MAX) NOT NULL,
    FileSizeBytes INTEGER NOT NULL,
    Sha256Hash NVARCHAR(191) NOT NULL,
    Revision NVARCHAR(191) NULL,
    UploadedBy BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (ProjectId) REFERENCES Projects(Id),
    FOREIGN KEY (UploadedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.Boms', N'U') IS NULL
CREATE TABLE dbo.Boms (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ProjectId BIGINT NOT NULL,
    Name NVARCHAR(191) NOT NULL,
    Description NVARCHAR(MAX) NULL,
    ActiveRevisionId BIGINT NULL,
    CreatedBy BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (ProjectId) REFERENCES Projects(Id),
    FOREIGN KEY (CreatedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.BomRevisions', N'U') IS NULL
CREATE TABLE dbo.BomRevisions (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    BomId BIGINT NOT NULL,
    RevisionCode NVARCHAR(191) NOT NULL,
    Status NVARCHAR(191) NOT NULL DEFAULT 'Draft',
    ChangeNotes NVARCHAR(MAX) NULL,
    CreatedBy BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL,
    UNIQUE (BomId, RevisionCode),
    FOREIGN KEY (BomId) REFERENCES Boms(Id),
    FOREIGN KEY (CreatedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.BomItems', N'U') IS NULL
CREATE TABLE dbo.BomItems (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    BomRevisionId BIGINT NOT NULL,
    ComponentId BIGINT NULL,
    ReferenceDesignators NVARCHAR(MAX) NOT NULL,
    RawPartNumber NVARCHAR(191) NULL,
    RawValue NVARCHAR(191) NULL,
    RawFootprint NVARCHAR(191) NULL,
    QuantityPerBoard INTEGER NOT NULL DEFAULT 1,
    ScrapPercentage DECIMAL(18,4) NOT NULL DEFAULT 0,
    IsDnp BIT NOT NULL DEFAULT 0,
    Notes NVARCHAR(MAX) NULL,
    FOREIGN KEY (BomRevisionId) REFERENCES BomRevisions(Id),
    FOREIGN KEY (ComponentId) REFERENCES Components(Id)
);
GO

IF OBJECT_ID(N'dbo.BomAlternatives', N'U') IS NULL
CREATE TABLE dbo.BomAlternatives (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    BomItemId BIGINT NOT NULL,
    AlternativeComponentId BIGINT NOT NULL,
    Priority INTEGER NOT NULL DEFAULT 1,
    FOREIGN KEY (BomItemId) REFERENCES BomItems(Id),
    FOREIGN KEY (AlternativeComponentId) REFERENCES Components(Id)
);
GO

IF OBJECT_ID(N'dbo.BomImportJobs', N'U') IS NULL
CREATE TABLE dbo.BomImportJobs (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    BomId BIGINT NOT NULL,
    SourceFormat NVARCHAR(191) NOT NULL,
    FileName NVARCHAR(191) NOT NULL,
    Status NVARCHAR(191) NOT NULL DEFAULT 'Pending',
    TotalRows INTEGER NOT NULL DEFAULT 0,
    MatchedRows INTEGER NOT NULL DEFAULT 0,
    UnmatchedRows INTEGER NOT NULL DEFAULT 0,
    ReportJson NVARCHAR(MAX) NULL,
    CreatedBy BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (BomId) REFERENCES Boms(Id),
    FOREIGN KEY (CreatedBy) REFERENCES Users(Id)
);
GO

-- ============================================================================
-- 8. PRODUCTION MANAGEMENT
-- ============================================================================
IF OBJECT_ID(N'dbo.ProductionOrders', N'U') IS NULL
CREATE TABLE dbo.ProductionOrders (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    OrderNumber NVARCHAR(191) NOT NULL UNIQUE,
    ProjectId BIGINT NOT NULL,
    BomId BIGINT NOT NULL,
    BomRevisionId BIGINT NOT NULL,
    WarehouseId BIGINT NOT NULL,
    PlannedQuantity INTEGER NOT NULL,
    CompletedQuantity INTEGER NOT NULL DEFAULT 0,
    FailedQuantity INTEGER NOT NULL DEFAULT 0,
    ScrapQuantity INTEGER NOT NULL DEFAULT 0,
    Status NVARCHAR(191) NOT NULL DEFAULT 'Planned',
    EstimatedCost DECIMAL(18,4) NOT NULL DEFAULT 0,
    ActualCost DECIMAL(18,4) NOT NULL DEFAULT 0,
    Currency NVARCHAR(191) NOT NULL DEFAULT 'USD',
    PlannedStartDate DATETIME2 NULL,
    StartedAt DATETIME2 NULL,
    CompletedAt DATETIME2 NULL,
    Notes NVARCHAR(MAX) NULL,
    CreatedBy BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (ProjectId) REFERENCES Projects(Id),
    FOREIGN KEY (BomId) REFERENCES Boms(Id),
    FOREIGN KEY (BomRevisionId) REFERENCES BomRevisions(Id),
    FOREIGN KEY (WarehouseId) REFERENCES Warehouses(Id),
    FOREIGN KEY (CreatedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.ProductionItems', N'U') IS NULL
CREATE TABLE dbo.ProductionItems (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ProductionOrderId BIGINT NOT NULL,
    ComponentId BIGINT NOT NULL,
    ReferenceDesignators NVARCHAR(MAX) NULL,
    RequiredQuantity INTEGER NOT NULL,
    ReservedQuantity INTEGER NOT NULL DEFAULT 0,
    ConsumedQuantity INTEGER NOT NULL DEFAULT 0,
    ScrapPercentage DECIMAL(18,4) NOT NULL DEFAULT 0,
    UnitCost DECIMAL(18,4) NOT NULL DEFAULT 0,
    FOREIGN KEY (ProductionOrderId) REFERENCES ProductionOrders(Id),
    FOREIGN KEY (ComponentId) REFERENCES Components(Id)
);
GO

IF OBJECT_ID(N'dbo.ProductionReservations', N'U') IS NULL
CREATE TABLE dbo.ProductionReservations (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ProductionOrderId BIGINT NOT NULL,
    StockReservationId BIGINT NOT NULL,
    FOREIGN KEY (ProductionOrderId) REFERENCES ProductionOrders(Id),
    FOREIGN KEY (StockReservationId) REFERENCES StockReservations(Id)
);
GO

IF OBJECT_ID(N'dbo.ProductionConsumption', N'U') IS NULL
CREATE TABLE dbo.ProductionConsumption (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ProductionOrderId BIGINT NOT NULL,
    ComponentId BIGINT NOT NULL,
    ReelId BIGINT NULL,
    QuantityConsumed INTEGER NOT NULL,
    UnitCost DECIMAL(18,4) NOT NULL DEFAULT 0,
    LotNumber NVARCHAR(191) NULL,
    ConsumedBy BIGINT NULL,
    ConsumedAt DATETIME2 NOT NULL,
    FOREIGN KEY (ProductionOrderId) REFERENCES ProductionOrders(Id),
    FOREIGN KEY (ComponentId) REFERENCES Components(Id),
    FOREIGN KEY (ReelId) REFERENCES Reels(Id),
    FOREIGN KEY (ConsumedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.ProductionWaste', N'U') IS NULL
CREATE TABLE dbo.ProductionWaste (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ProductionOrderId BIGINT NOT NULL,
    ComponentId BIGINT NOT NULL,
    ReelId BIGINT NULL,
    QuantityWasted INTEGER NOT NULL,
    Reason NVARCHAR(MAX) NULL,
    RecordedBy BIGINT NULL,
    RecordedAt DATETIME2 NOT NULL,
    FOREIGN KEY (ProductionOrderId) REFERENCES ProductionOrders(Id),
    FOREIGN KEY (ComponentId) REFERENCES Components(Id),
    FOREIGN KEY (ReelId) REFERENCES Reels(Id)
);
GO

IF OBJECT_ID(N'dbo.ProductionOutputs', N'U') IS NULL
CREATE TABLE dbo.ProductionOutputs (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ProductionOrderId BIGINT NOT NULL,
    SerialBatchCode NVARCHAR(191) NOT NULL,
    QuantityProduced INTEGER NOT NULL,
    QuantityPassed INTEGER NOT NULL,
    QuantityFailed INTEGER NOT NULL DEFAULT 0,
    Notes NVARCHAR(MAX) NULL,
    RecordedBy BIGINT NULL,
    RecordedAt DATETIME2 NOT NULL,
    FOREIGN KEY (ProductionOrderId) REFERENCES ProductionOrders(Id)
);
GO

-- ============================================================================
-- 9. SYSTEM, INTEGRATIONS, NOTIFICATIONS, BACKUPS, UPDATES
-- ============================================================================
IF OBJECT_ID(N'dbo.Settings', N'U') IS NULL
CREATE TABLE dbo.Settings (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Category NVARCHAR(191) NOT NULL,
    SettingKey NVARCHAR(191) NOT NULL UNIQUE,
    SettingValue NVARCHAR(MAX) NULL,
    IsSecret BIT NOT NULL DEFAULT 0,
    UpdatedBy BIGINT NULL,
    UpdatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (UpdatedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.DatabaseVersions', N'U') IS NULL
CREATE TABLE dbo.DatabaseVersions (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ScriptName NVARCHAR(191) NOT NULL,
    Version NVARCHAR(191) NOT NULL,
    Checksum NVARCHAR(MAX) NOT NULL,
    AppliedAt DATETIME2 NOT NULL,
    Status NVARCHAR(191) NOT NULL DEFAULT 'Applied'
);
GO

IF OBJECT_ID(N'dbo.SystemVersions', N'U') IS NULL
CREATE TABLE dbo.SystemVersions (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Version NVARCHAR(191) NOT NULL,
    InstalledAt DATETIME2 NOT NULL,
    Notes NVARCHAR(MAX) NULL
);
GO

IF OBJECT_ID(N'dbo.IntegrationProviders', N'U') IS NULL
CREATE TABLE dbo.IntegrationProviders (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Code NVARCHAR(191) NOT NULL UNIQUE,
    Name NVARCHAR(191) NOT NULL,
    ProviderType NVARCHAR(191) NOT NULL DEFAULT 'ComponentSearch',
    BaseUrl NVARCHAR(MAX) NULL,
    IsEnabled BIT NOT NULL DEFAULT 0,
    Priority INTEGER NOT NULL DEFAULT 10,
    RateLimitPerMinute INTEGER NOT NULL DEFAULT 60,
    CacheTtlMinutes INTEGER NOT NULL DEFAULT 1440,
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL
);
GO

IF OBJECT_ID(N'dbo.IntegrationSettings', N'U') IS NULL
CREATE TABLE dbo.IntegrationSettings (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ProviderId BIGINT NOT NULL,
    SettingKey NVARCHAR(191) NOT NULL,
    SettingValue NVARCHAR(MAX) NULL,
    IsSecret BIT NOT NULL DEFAULT 0,
    UpdatedAt DATETIME2 NOT NULL,
    UNIQUE (ProviderId, SettingKey),
    FOREIGN KEY (ProviderId) REFERENCES IntegrationProviders(Id)
);
GO

IF OBJECT_ID(N'dbo.Notifications', N'U') IS NULL
CREATE TABLE dbo.Notifications (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    UserId BIGINT NULL,
    NotificationType NVARCHAR(191) NOT NULL,
    Severity NVARCHAR(191) NOT NULL DEFAULT 'info',
    Title NVARCHAR(191) NOT NULL,
    Message NVARCHAR(MAX) NOT NULL,
    LinkUrl NVARCHAR(MAX) NULL,
    IsRead BIT NOT NULL DEFAULT 0,
    ReadAt DATETIME2 NULL,
    CreatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (UserId) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.Webhooks', N'U') IS NULL
CREATE TABLE dbo.Webhooks (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Name NVARCHAR(191) NOT NULL,
    Url NVARCHAR(MAX) NOT NULL,
    SecretHash NVARCHAR(MAX) NULL,
    EventsJson NVARCHAR(MAX) NOT NULL DEFAULT '[]',
    IsActive BIT NOT NULL DEFAULT 1,
    CreatedBy BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (CreatedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.WebhookDeliveries', N'U') IS NULL
CREATE TABLE dbo.WebhookDeliveries (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    WebhookId BIGINT NOT NULL,
    EventType NVARCHAR(191) NOT NULL,
    PayloadJson NVARCHAR(MAX) NOT NULL,
    ResponseStatus INTEGER NULL,
    ResponseBody NVARCHAR(MAX) NULL,
    AttemptCount INTEGER NOT NULL DEFAULT 1,
    Succeeded BIT NOT NULL DEFAULT 0,
    DeliveredAt DATETIME2 NOT NULL,
    FOREIGN KEY (WebhookId) REFERENCES Webhooks(Id)
);
GO

IF OBJECT_ID(N'dbo.BackgroundJobs', N'U') IS NULL
CREATE TABLE dbo.BackgroundJobs (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    JobType NVARCHAR(191) NOT NULL,
    Status NVARCHAR(191) NOT NULL DEFAULT 'Queued',
    ProgressPercent INTEGER NOT NULL DEFAULT 0,
    PayloadJson NVARCHAR(MAX) NULL,
    ResultJson NVARCHAR(MAX) NULL,
    ErrorMessage NVARCHAR(MAX) NULL,
    CreatedBy BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL,
    StartedAt DATETIME2 NULL,
    CompletedAt DATETIME2 NULL
);
GO

IF OBJECT_ID(N'dbo.BackupHistory', N'U') IS NULL
CREATE TABLE dbo.BackupHistory (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    BackupName NVARCHAR(191) NOT NULL UNIQUE,
    BackupType NVARCHAR(191) NOT NULL DEFAULT 'Full',
    FilePath NVARCHAR(MAX) NOT NULL,
    FileSizeBytes INTEGER NOT NULL DEFAULT 0,
    Sha256Checksum NVARCHAR(MAX) NOT NULL,
    IsEncrypted BIT NOT NULL DEFAULT 0,
    Status NVARCHAR(191) NOT NULL DEFAULT 'Completed',
    CreatedBy BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL,
    FOREIGN KEY (CreatedBy) REFERENCES Users(Id)
);
GO

IF OBJECT_ID(N'dbo.UpdateHistory', N'U') IS NULL
CREATE TABLE dbo.UpdateHistory (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    FromVersion NVARCHAR(191) NOT NULL,
    ToVersion NVARCHAR(191) NOT NULL,
    Channel NVARCHAR(191) NOT NULL DEFAULT 'stable',
    Status NVARCHAR(191) NOT NULL,
    ReleaseNotes NVARCHAR(MAX) NULL,
    ExecutedBy BIGINT NULL,
    ExecutedAt DATETIME2 NOT NULL
);
GO

IF OBJECT_ID(N'dbo.ImportJobs', N'U') IS NULL
CREATE TABLE dbo.ImportJobs (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    JobType NVARCHAR(191) NOT NULL,
    FileName NVARCHAR(191) NOT NULL,
    Status NVARCHAR(191) NOT NULL DEFAULT 'Pending',
    TotalRows INTEGER NOT NULL DEFAULT 0,
    ImportedRows INTEGER NOT NULL DEFAULT 0,
    SkippedRows INTEGER NOT NULL DEFAULT 0,
    FailedRows INTEGER NOT NULL DEFAULT 0,
    ErrorReportJson NVARCHAR(MAX) NULL,
    CreatedBy BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL,
    CompletedAt DATETIME2 NULL
);
GO

IF OBJECT_ID(N'dbo.ExportJobs', N'U') IS NULL
CREATE TABLE dbo.ExportJobs (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    JobType NVARCHAR(191) NOT NULL,
    Format NVARCHAR(191) NOT NULL,
    FileName NVARCHAR(191) NOT NULL,
    FilePath NVARCHAR(MAX) NULL,
    Status NVARCHAR(191) NOT NULL DEFAULT 'Completed',
    [RowCount] INTEGER NOT NULL DEFAULT 0,
    CreatedBy BIGINT NULL,
    CreatedAt DATETIME2 NOT NULL
);
GO

IF OBJECT_ID(N'dbo.LabelTemplates', N'U') IS NULL
CREATE TABLE dbo.LabelTemplates (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Name NVARCHAR(191) NOT NULL UNIQUE,
    TargetType NVARCHAR(191) NOT NULL DEFAULT 'Reel',
    WidthMm DECIMAL(18,4) NOT NULL DEFAULT 50,
    HeightMm DECIMAL(18,4) NOT NULL DEFAULT 25,
    Dpi INTEGER NOT NULL DEFAULT 203,
    TemplateJson NVARCHAR(MAX) NOT NULL,
    ZplTemplate NVARCHAR(MAX) NULL,
    IsDefault BIT NOT NULL DEFAULT 0,
    CreatedAt DATETIME2 NOT NULL,
    UpdatedAt DATETIME2 NOT NULL
);
GO

