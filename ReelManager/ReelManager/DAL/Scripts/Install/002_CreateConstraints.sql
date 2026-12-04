-- ReelManager 1.0.0 — MSSQL Constraints & Immutability Triggers (002_CreateConstraints.sql)
CREATE OR ALTER TRIGGER dbo.trg_stock_movements_immutable
ON dbo.StockMovements
INSTEAD OF UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    THROW 51001, 'StockMovements records are immutable and cannot be updated or deleted.', 1;
END;
GO
