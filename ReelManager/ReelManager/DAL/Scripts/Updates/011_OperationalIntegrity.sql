-- Backups larger than 2 GB overflowed the INTEGER size column.
DECLARE @constraint SYSNAME = (SELECT dc.name FROM sys.default_constraints dc
    JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
    WHERE dc.parent_object_id = OBJECT_ID(N'dbo.BackupHistory') AND c.name = N'FileSizeBytes');
IF @constraint IS NOT NULL
BEGIN
    DECLARE @drop NVARCHAR(400) = N'ALTER TABLE dbo.BackupHistory DROP CONSTRAINT ' + QUOTENAME(@constraint);
    EXEC sys.sp_executesql @drop;
END
ALTER TABLE dbo.BackupHistory ALTER COLUMN FileSizeBytes BIGINT NOT NULL;
ALTER TABLE dbo.BackupHistory ADD CONSTRAINT DF_BackupHistory_FileSizeBytes DEFAULT 0 FOR FileSizeBytes;
GO
-- Failed requests keep the catalog code so the health panel can link to its remedy.
IF COL_LENGTH('dbo.AuditLogs', 'ErrorCode') IS NULL
    ALTER TABLE dbo.AuditLogs ADD ErrorCode NVARCHAR(64) NULL;
IF COL_LENGTH('dbo.Notifications', 'Quantity') IS NULL
    ALTER TABLE dbo.Notifications ADD Quantity BIGINT NULL;
IF COL_LENGTH('dbo.Webhooks', 'SecretProtected') IS NULL
    ALTER TABLE dbo.Webhooks ADD SecretProtected NVARCHAR(MAX) NULL;
IF COL_LENGTH('dbo.WebhookDeliveries', 'NextAttemptAt') IS NULL
    ALTER TABLE dbo.WebhookDeliveries ADD NextAttemptAt DATETIME2 NULL, CreatedAt DATETIME2 NULL,
        DeliveryId UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_WebhookDeliveries_DeliveryId DEFAULT NEWID();
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditLogs_ErrorCode')
    CREATE INDEX IX_AuditLogs_ErrorCode ON dbo.AuditLogs(ErrorCode, CreatedAt) WHERE ErrorCode IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_WebhookDeliveries_Pending')
    CREATE INDEX IX_WebhookDeliveries_Pending ON dbo.WebhookDeliveries(NextAttemptAt) WHERE NextAttemptAt IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockMovements_CreatedAt')
    CREATE INDEX IX_StockMovements_CreatedAt ON dbo.StockMovements(CreatedAt) INCLUDE (MovementType, Quantity);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockReservations_Expiry')
    CREATE INDEX IX_StockReservations_Expiry ON dbo.StockReservations(ExpiresAt) WHERE ExpiresAt IS NOT NULL AND Status = N'Active';
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockReservations_Reel')
    CREATE INDEX IX_StockReservations_Reel ON dbo.StockReservations(ReelId, Status);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockMovements_Reel')
    CREATE INDEX IX_StockMovements_Reel ON dbo.StockMovements(ReelId, Id) INCLUDE (Quantity);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Components_UpdatedAt')
    CREATE INDEX IX_Components_UpdatedAt ON dbo.Components(UpdatedAt DESC, Id DESC) INCLUDE (Status);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Reels_UpdatedAt')
    CREATE INDEX IX_Reels_UpdatedAt ON dbo.Reels(UpdatedAt DESC, Id DESC) INCLUDE (Status);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Components_Name')
    CREATE INDEX IX_Components_Name ON dbo.Components(Name, Id) INCLUDE (Status);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Components_QrCode')
    CREATE INDEX IX_Components_QrCode ON dbo.Components(QrCode);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Reels_QrCode')
    CREATE INDEX IX_Reels_QrCode ON dbo.Reels(QrCode);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Components_Value')
    CREATE INDEX IX_Components_Value ON dbo.Components(PrimaryValueNormalized) INCLUDE (PrimaryUnit) WHERE PrimaryValueNormalized IS NOT NULL;
GO
-- One upper-case text per row with a binary collation. Searching six columns with a linguistic collation was ten times slower,
-- and dotted and dotless Turkish I did not match. SqlText.Matches folds the search term in the same way.
IF COL_LENGTH('dbo.Components', 'SearchText') IS NULL
    ALTER TABLE dbo.Components ADD SearchText AS TRANSLATE(UPPER(CONCAT(Name, NCHAR(10), ManufacturerPartNumber, NCHAR(10), Sku, NCHAR(10),
        InternalPartNumber, NCHAR(10), Barcode, NCHAR(10), CONVERT(NVARCHAR(3000), Description)) COLLATE Latin1_General_100_CI_AS),
        NCHAR(304) + NCHAR(305), N'II') COLLATE Latin1_General_100_BIN2 PERSISTED;
IF COL_LENGTH('dbo.Reels', 'SearchText') IS NULL
    ALTER TABLE dbo.Reels ADD SearchText AS TRANSLATE(UPPER(CONCAT(ReelCode, NCHAR(10), Barcode, NCHAR(10), LotNumber, NCHAR(10),
        BatchNumber, NCHAR(10), SerialNumber) COLLATE Latin1_General_100_CI_AS),
        NCHAR(304) + NCHAR(305), N'II') COLLATE Latin1_General_100_BIN2 PERSISTED;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Components_Search')
    CREATE INDEX IX_Components_Search ON dbo.Components(Status) INCLUDE (SearchText);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Reels_Search')
    CREATE INDEX IX_Reels_Search ON dbo.Reels(Status) INCLUDE (ComponentId, SearchText);
GO
-- Only one default warehouse is meaningful. Keep the oldest when earlier releases stored several.
UPDATE dbo.Warehouses SET IsDefault = 0
WHERE IsDefault = 1 AND Id <> (SELECT MIN(Id) FROM dbo.Warehouses WHERE IsDefault = 1);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Warehouses_Default')
    CREATE UNIQUE INDEX UX_Warehouses_Default ON dbo.Warehouses(IsDefault) WHERE IsDefault = 1;
GO
-- Every reel quantity belongs to exactly one bucket. Existing violations are left for a manual correction.
IF OBJECT_ID(N'dbo.CK_Reels_Balance', N'C') IS NULL AND NOT EXISTS (
    SELECT 1 FROM dbo.Reels
    WHERE CurrentQuantity <> CONVERT(BIGINT, AvailableQuantity) + ReservedQuantity + DamagedQuantity + QuarantineQuantity)
    ALTER TABLE dbo.Reels WITH CHECK ADD CONSTRAINT CK_Reels_Balance CHECK
        (CurrentQuantity = CONVERT(BIGINT, AvailableQuantity) + ReservedQuantity + DamagedQuantity + QuarantineQuantity);
GO
-- Floor life in hours per IPC/JEDEC J-STD-020 (<= 30 C / 60 % RH). MSL 6 always requires a bake once opened.
CREATE OR ALTER VIEW dbo.vw_ReelUsability AS
SELECT
    r.Id AS ReelId,
    m.FloorLifeHours,
    CAST(e.ExposureHours AS DECIMAL(18,2)) AS ExposureHours,
    CAST(CASE WHEN r.ExpirationDate < CONVERT(DATE, SYSUTCDATETIME()) THEN 1 ELSE 0 END AS BIT) AS IsExpired,
    CAST(CASE WHEN m.FloorLifeHours IS NOT NULL AND (r.OpenedDate IS NOT NULL OR r.MoistureExposureHours > 0)
              AND e.ExposureHours >= m.FloorLifeHours THEN 1 ELSE 0 END AS BIT) AS IsFloorLifeExceeded
FROM dbo.Reels r
CROSS APPLY (SELECT CASE REPLACE(REPLACE(LOWER(r.MslLevel), N'msl', N''), N' ', N'')
    WHEN N'2' THEN 8760 WHEN N'2a' THEN 672 WHEN N'3' THEN 168 WHEN N'4' THEN 72
    WHEN N'5' THEN 48 WHEN N'5a' THEN 24 WHEN N'6' THEN 0 END AS FloorLifeHours) m
CROSS APPLY (SELECT r.MoistureExposureHours +
    CASE WHEN r.OpenedDate IS NULL THEN 0 ELSE DATEDIFF(MINUTE, r.OpenedDate, SYSUTCDATETIME()) / 60.0 END AS ExposureHours) e;
GO
-- Expired or over-exposed material is stock, but it is not available stock.
CREATE OR ALTER VIEW dbo.vw_ComponentStockSummary AS
SELECT
    c.Id AS ComponentId,
    c.ComponentCode,
    c.Sku,
    c.ManufacturerPartNumber,
    c.Name,
    c.CategoryId,
    c.MinimumStock,
    c.ReorderLevel,
    c.UnitCost,
    c.Currency,
    COALESCE(SUM(CONVERT(BIGINT, r.CurrentQuantity)), 0) AS TotalQuantity,
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN r.Status = N'Active' AND u.IsExpired = 0 AND u.IsFloorLifeExceeded = 0
        THEN r.AvailableQuantity ELSE 0 END)), 0) AS AvailableQuantity,
    COALESCE(SUM(CONVERT(BIGINT, r.ReservedQuantity)), 0) AS ReservedQuantity,
    COALESCE(SUM(CONVERT(BIGINT, r.QuarantineQuantity)), 0) AS QuarantineQuantity,
    COALESCE(SUM(CONVERT(BIGINT, r.DamagedQuantity)), 0) AS DamagedQuantity,
    COUNT(CASE WHEN r.Status = N'Active' AND r.CurrentQuantity > 0 THEN 1 END) AS ActiveReelCount,
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN r.Status = N'Active' AND (u.IsExpired = 1 OR u.IsFloorLifeExceeded = 1)
        THEN r.AvailableQuantity ELSE 0 END)), 0) AS BlockedQuantity
FROM dbo.Components c
LEFT JOIN dbo.Reels r ON r.ComponentId = c.Id AND r.Status <> N'Archived'
LEFT JOIN dbo.vw_ReelUsability u ON u.ReelId = r.Id
GROUP BY c.Id, c.ComponentCode, c.Sku, c.ManufacturerPartNumber, c.Name, c.CategoryId, c.MinimumStock, c.ReorderLevel, c.UnitCost, c.Currency;
GO
EXEC sys.sp_refreshview N'dbo.vw_LowStockComponents';
GO
-- UTF-8 labels. ZPL renders Turkish characters only after ^CI28.
UPDATE dbo.LabelTemplates SET ZplTemplate = N'^XA^CI28' + SUBSTRING(ZplTemplate, 4, LEN(ZplTemplate))
WHERE ZplTemplate LIKE N'^XA%' AND ZplTemplate NOT LIKE N'%^CI28%';
GO
-- Splits were missing from the ledger, so movements could not be reconciled with reel balances.
INSERT INTO dbo.StockMovements (MovementNumber, ComponentId, ReelId, WarehouseId, StorageLocationId, MovementType, Quantity,
    QuantityBefore, QuantityAfter, UnitCost, Currency, ReferenceType, ReferenceId, Reason, PerformedBy, CreatedAt)
SELECT CONCAT(N'MOV-SPLIT-', s.Id, d.Suffix), r.ComponentId, r.Id, r.WarehouseId, NULL, d.MovementType, d.Sign * s.SplitQuantity,
    h.QuantityBefore, h.QuantityAfter, r.UnitCost, r.Currency, N'ReelSplit', s.Id, N'Ledger entry for an earlier reel split', s.PerformedBy, s.CreatedAt
FROM dbo.ReelSplits s
CROSS JOIN (VALUES (N'-A', N'SPLIT_OUT', -1), (N'-B', N'SPLIT_IN', 1)) d(Suffix, MovementType, Sign)
JOIN dbo.Reels r ON r.Id = CASE d.Sign WHEN -1 THEN s.ParentReelId ELSE s.ChildReelId END
JOIN dbo.ReelHistory h ON h.ReelId = r.Id AND h.EventType = d.MovementType AND h.ReferenceType = N'Reel'
    AND h.ReferenceId = CASE d.Sign WHEN -1 THEN s.ChildReelId ELSE s.ParentReelId END
WHERE NOT EXISTS (SELECT 1 FROM dbo.StockMovements m WHERE m.ReferenceType = N'ReelSplit' AND m.ReferenceId = s.Id);
