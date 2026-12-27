-- Keep 14 integer digits and preserve sub-pF measurements. Existing rounded values
-- cannot be reconstructed without the original unit and must be re-imported.
ALTER TABLE dbo.Components ALTER COLUMN PrimaryValueNormalized DECIMAL(32,18) NULL;
DROP INDEX IF EXISTS IX_ComponentAttributes_Key_Norm ON dbo.ComponentAttributes;
ALTER TABLE dbo.ComponentAttributes ALTER COLUMN NumericValue DECIMAL(32,18) NULL;
ALTER TABLE dbo.ComponentAttributes ALTER COLUMN NormalizedValue DECIMAL(32,18) NULL;
CREATE INDEX IX_ComponentAttributes_Key_Norm ON dbo.ComponentAttributes(AttributeKey, NormalizedValue);
EXEC sys.sp_refreshview N'dbo.vw_LowStockComponents';
