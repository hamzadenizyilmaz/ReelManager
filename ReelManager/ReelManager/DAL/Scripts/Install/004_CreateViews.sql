-- ReelManager 1.0.0 — MSSQL Analytical Views (004_CreateViews.sql)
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
    COALESCE(SUM(r.CurrentQuantity), 0) AS TotalQuantity,
    COALESCE(SUM(r.AvailableQuantity), 0) AS AvailableQuantity,
    COALESCE(SUM(r.ReservedQuantity), 0) AS ReservedQuantity,
    COALESCE(SUM(r.QuarantineQuantity), 0) AS QuarantineQuantity,
    COALESCE(SUM(r.DamagedQuantity), 0) AS DamagedQuantity,
    COUNT(CASE WHEN r.Status = N'Active' AND r.CurrentQuantity > 0 THEN 1 END) AS ActiveReelCount
FROM dbo.Components c
LEFT JOIN dbo.Reels r ON r.ComponentId = c.Id AND r.Status <> N'Archived'
GROUP BY c.Id, c.ComponentCode, c.Sku, c.ManufacturerPartNumber, c.Name, c.CategoryId, c.MinimumStock, c.ReorderLevel, c.UnitCost, c.Currency;
GO

CREATE OR ALTER VIEW dbo.vw_LowStockComponents AS
SELECT * FROM dbo.vw_ComponentStockSummary
WHERE MinimumStock > 0 AND AvailableQuantity <= MinimumStock;
GO
