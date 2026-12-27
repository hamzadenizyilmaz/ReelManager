-- Existing movements keep their original keys. Never infer request identity from partial records.
IF COL_LENGTH('dbo.StockMovements', 'RequestHash') IS NULL
    ALTER TABLE dbo.StockMovements ADD RequestHash CHAR(64) NULL;
IF COL_LENGTH('dbo.GoodsReceipts', 'RequestHash') IS NULL
    ALTER TABLE dbo.GoodsReceipts ADD RequestHash CHAR(64) NULL;
GO
IF OBJECT_ID(N'dbo.PasswordResetTokens', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PasswordResetTokens (
        UserId BIGINT PRIMARY KEY REFERENCES dbo.Users(Id),
        TokenHash CHAR(64) NOT NULL UNIQUE,
        ExpiresAt DATETIME2 NOT NULL
    );
END
GO
-- Avoid 32-bit overflow across multiple reels.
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
    COALESCE(SUM(CONVERT(BIGINT, CASE WHEN r.Status = N'Active' THEN r.AvailableQuantity ELSE 0 END)), 0) AS AvailableQuantity,
    COALESCE(SUM(CONVERT(BIGINT, r.ReservedQuantity)), 0) AS ReservedQuantity,
    COALESCE(SUM(CONVERT(BIGINT, r.QuarantineQuantity)), 0) AS QuarantineQuantity,
    COALESCE(SUM(CONVERT(BIGINT, r.DamagedQuantity)), 0) AS DamagedQuantity,
    COUNT(CASE WHEN r.Status = N'Active' AND r.CurrentQuantity > 0 THEN 1 END) AS ActiveReelCount
FROM dbo.Components c
LEFT JOIN dbo.Reels r ON r.ComponentId = c.Id AND r.Status <> N'Archived'
GROUP BY c.Id, c.ComponentCode, c.Sku, c.ManufacturerPartNumber, c.Name, c.CategoryId, c.MinimumStock, c.ReorderLevel, c.UnitCost, c.Currency;
GO
