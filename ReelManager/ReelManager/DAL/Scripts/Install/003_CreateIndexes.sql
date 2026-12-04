-- ReelManager 1.0.0 — Microsoft SQL Server Performance Indexes (003_CreateIndexes.sql)

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Users_Email') CREATE INDEX IX_Users_Email ON dbo.Users(Email);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_UserSessions_UserId') CREATE INDEX IX_UserSessions_UserId ON dbo.UserSessions(UserId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_RefreshTokens_UserId_Family') CREATE INDEX IX_RefreshTokens_UserId_Family ON dbo.RefreshTokens(UserId, FamilyId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditLogs_Entity') CREATE INDEX IX_AuditLogs_Entity ON dbo.AuditLogs(EntityType, EntityId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditLogs_CreatedAt') CREATE INDEX IX_AuditLogs_CreatedAt ON dbo.AuditLogs(CreatedAt);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SecurityEvents_CreatedAt') CREATE INDEX IX_SecurityEvents_CreatedAt ON dbo.SecurityEvents(CreatedAt);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Components_MPN') CREATE INDEX IX_Components_MPN ON dbo.Components(ManufacturerPartNumber);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Components_CategoryId') CREATE INDEX IX_Components_CategoryId ON dbo.Components(CategoryId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Components_ManufacturerId') CREATE INDEX IX_Components_ManufacturerId ON dbo.Components(ManufacturerId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Components_Status') CREATE INDEX IX_Components_Status ON dbo.Components(Status);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ComponentAttributes_Key_Norm') CREATE INDEX IX_ComponentAttributes_Key_Norm ON dbo.ComponentAttributes(AttributeKey, NormalizedValue);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Reels_ComponentId') CREATE INDEX IX_Reels_ComponentId ON dbo.Reels(ComponentId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Reels_WarehouseId') CREATE INDEX IX_Reels_WarehouseId ON dbo.Reels(WarehouseId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Reels_LocationId') CREATE INDEX IX_Reels_LocationId ON dbo.Reels(StorageLocationId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Reels_Status') CREATE INDEX IX_Reels_Status ON dbo.Reels(Status);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Reels_Expiration') CREATE INDEX IX_Reels_Expiration ON dbo.Reels(ExpirationDate);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ReelHistory_ReelId') CREATE INDEX IX_ReelHistory_ReelId ON dbo.ReelHistory(ReelId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_InventoryBalances_Component') CREATE INDEX IX_InventoryBalances_Component ON dbo.InventoryBalances(ComponentId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockMovements_Component_Date') CREATE INDEX IX_StockMovements_Component_Date ON dbo.StockMovements(ComponentId, CreatedAt);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockMovements_Type_Date') CREATE INDEX IX_StockMovements_Type_Date ON dbo.StockMovements(MovementType, CreatedAt);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockReservations_Ref') CREATE INDEX IX_StockReservations_Ref ON dbo.StockReservations(ReferenceType, ReferenceId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_BomItems_Revision') CREATE INDEX IX_BomItems_Revision ON dbo.BomItems(BomRevisionId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ProductionOrders_Status') CREATE INDEX IX_ProductionOrders_Status ON dbo.ProductionOrders(Status);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PurchaseOrders_Supplier_Status') CREATE INDEX IX_PurchaseOrders_Supplier_Status ON dbo.PurchaseOrders(SupplierId, Status);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Notifications_User_Read') CREATE INDEX IX_Notifications_User_Read ON dbo.Notifications(UserId, IsRead);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Components_Barcode') CREATE UNIQUE INDEX UX_Components_Barcode ON dbo.Components(Barcode) WHERE Barcode IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Reels_Barcode') CREATE UNIQUE INDEX UX_Reels_Barcode ON dbo.Reels(Barcode) WHERE Barcode IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_StockMovements_IdempotencyKey') CREATE UNIQUE INDEX UX_StockMovements_IdempotencyKey ON dbo.StockMovements(IdempotencyKey) WHERE IdempotencyKey IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_GoodsReceipts_IdempotencyKey') CREATE UNIQUE INDEX UX_GoodsReceipts_IdempotencyKey ON dbo.GoodsReceipts(IdempotencyKey) WHERE IdempotencyKey IS NOT NULL;

