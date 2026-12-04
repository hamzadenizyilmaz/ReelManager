-- ReelManager 1.0.0 — Seed System Settings, Providers & Label Templates (006_SeedSystemSettings.sql)

INSERT INTO Settings (Category, SettingKey, SettingValue, IsSecret, UpdatedAt) VALUES
('General', 'app.name', 'ReelManager', 0, SYSUTCDATETIME()),
('General', 'app.url', 'http://localhost:5080', 0, SYSUTCDATETIME()),
('General', 'app.default_language', 'en', 0, SYSUTCDATETIME()),
('General', 'app.timezone', 'UTC', 0, SYSUTCDATETIME()),
('General', 'app.currency', 'USD', 0, SYSUTCDATETIME()),
('General', 'app.date_format', 'YYYY-MM-DD', 0, SYSUTCDATETIME()),
('Appearance', 'ui.default_theme', 'system', 0, SYSUTCDATETIME()),
('Appearance', 'ui.accent', 'forest', 0, SYSUTCDATETIME()),
('Inventory', 'inventory.stock_strategy', 'FEFO', 0, SYSUTCDATETIME()),
('Inventory', 'inventory.allow_negative_stock', 'false', 0, SYSUTCDATETIME()),
('Inventory', 'inventory.expiring_warning_days', '30', 0, SYSUTCDATETIME()),
('Components', 'components.sku_prefix', 'CMP', 0, SYSUTCDATETIME()),
('Components', 'components.reel_prefix', 'RL', 0, SYSUTCDATETIME()),
('Production', 'production.default_scrap_pct', '2.0', 0, SYSUTCDATETIME()),
('Production', 'production.order_prefix', 'PRD', 0, SYSUTCDATETIME()),
('Procurement', 'procurement.po_prefix', 'PO', 0, SYSUTCDATETIME()),
('Security', 'security.password_min_length', '10', 0, SYSUTCDATETIME()),
('Security', 'security.require_mfa_admins', 'false', 0, SYSUTCDATETIME()),
('Security', 'security.session_timeout_minutes', '480', 0, SYSUTCDATETIME()),
('Backup', 'backup.retention_days', '30', 0, SYSUTCDATETIME()),
('Updates', 'updates.channel', 'stable', 0, SYSUTCDATETIME());

INSERT INTO IntegrationProviders (Code, Name, ProviderType, BaseUrl, IsEnabled, Priority, RateLimitPerMinute, CacheTtlMinutes, CreatedAt, UpdatedAt) VALUES
('local', 'Local Database', 'ComponentSearch', NULL, 1, 1, 1000, 5, SYSUTCDATETIME(), SYSUTCDATETIME()),
('nexar', 'Nexar / Octopart', 'ComponentSearch', 'https://api.nexar.com/graphql', 0, 2, 30, 1440, SYSUTCDATETIME(), SYSUTCDATETIME()),
('digikey', 'DigiKey', 'ComponentSearch', 'https://api.digikey.com', 0, 3, 60, 1440, SYSUTCDATETIME(), SYSUTCDATETIME()),
('mouser', 'Mouser Electronics', 'ComponentSearch', 'https://api.mouser.com/api/v1/search/partnumber', 0, 4, 30, 1440, SYSUTCDATETIME(), SYSUTCDATETIME()),
('lcsc', 'LCSC Electronics', 'ComponentSearch', 'https://wmsc.lcsc.com', 0, 5, 30, 1440, SYSUTCDATETIME(), SYSUTCDATETIME()),
('farnell', 'Farnell / element14', 'ComponentSearch', 'https://api.element14.com/catalog/products', 0, 6, 30, 1440, SYSUTCDATETIME(), SYSUTCDATETIME()),
('rs', 'RS Components', 'ComponentSearch', 'https://api.rs-online.com', 0, 7, 30, 1440, SYSUTCDATETIME(), SYSUTCDATETIME()),
('custom', 'Custom REST Provider', 'ComponentSearch', '', 0, 8, 60, 60, SYSUTCDATETIME(), SYSUTCDATETIME());

INSERT INTO LabelTemplates (Name, TargetType, WidthMm, HeightMm, Dpi, TemplateJson, ZplTemplate, IsDefault, CreatedAt, UpdatedAt) VALUES
('Thermal 50x25mm Standard Reel', 'Reel', 50, 25, 203, '{"fields":["reelCode","mpn","name","quantity","location","lotNumber"],"qr":true,"barcode":false}', '^XA^FO16,16^BQN,2,4^FDQA,{{reelCode}}^FS^FO130,18^A0N,22,22^FD{{mpn}}^FS^FO130,48^A0N,18,18^FD{{reelCode}}^FS^FO130,74^A0N,18,18^FDQty: {{quantity}} | {{location}}^FS^FO130,100^A0N,16,16^FDLot: {{lotNumber}}^FS^XZ', 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('Thermal 58x40mm Component Detail', 'Component', 58, 40, 203, '{"fields":["sku","mpn","name","package","location"],"qr":true,"barcode":true}', '^XA^FO20,20^BQN,2,5^FDQA,{{sku}}^FS^FO150,24^A0N,24,24^FD{{mpn}}^FS^FO150,58^A0N,18,18^FD{{name}}^FS^FO150,90^A0N,18,18^FD{{sku}} | {{package}}^FS^XZ', 0, SYSUTCDATETIME(), SYSUTCDATETIME()),
('Storage Location 40x30mm QR', 'Location', 40, 30, 203, '{"fields":["code","name","warehouse"],"qr":true,"barcode":false}', '^XA^FO20,20^BQN,2,5^FDQA,{{code}}^FS^FO145,28^A0N,26,26^FD{{code}}^FS^FO145,66^A0N,18,18^FD{{name}}^FS^XZ', 0, SYSUTCDATETIME(), SYSUTCDATETIME());

INSERT INTO SystemVersions (Version, InstalledAt, Notes) VALUES
('1.0.0', SYSUTCDATETIME(), 'Initial ReelManager 1.0.0 schema installation');

