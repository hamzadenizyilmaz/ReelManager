-- ReelManager 1.0.0 — Seed Permissions & System Roles (005_SeedPermissions.sql)

INSERT INTO Permissions (Code, Module, Description) VALUES
('dashboard.view', 'Workspace', 'View dashboard analytics and activity'),
('components.view', 'Components', 'View components, categories, manufacturers, packages, datasheets'),
('components.manage', 'Components', 'Create and edit components and master data'),
('components.delete', 'Components', 'Archive or delete components and master data'),
('reels.view', 'Reels', 'View physical reels, lots, and traceability history'),
('reels.manage', 'Reels', 'Create, receive, update, transfer, quarantine, and scrap reels'),
('reels.split', 'Reels', 'Split physical reels into child reels'),
('inventory.view', 'Inventory', 'View warehouses, locations, balances, and stock movements'),
('inventory.operate', 'Inventory', 'Execute stock in, out, transfer, adjust, and reservation operations'),
('inventory.count', 'Inventory', 'Create and reconcile physical stock counts'),
('warehouses.manage', 'Inventory', 'Create and edit warehouses and storage locations'),
('projects.view', 'Engineering', 'View engineering projects, PCB files, and BOMs'),
('projects.manage', 'Engineering', 'Create and edit engineering projects and PCB files'),
('bom.manage', 'Engineering', 'Create, revise, import, reserve, and edit BOMs'),
('production.view', 'Production', 'View production orders, planning, and pick lists'),
('production.manage', 'Production', 'Create, start, consume, complete, and cancel production orders'),
('procurement.view', 'Procurement', 'View suppliers, purchase orders, and price history'),
('procurement.manage', 'Procurement', 'Manage suppliers, purchase orders, and goods receipts'),
('tools.barcode', 'Tools', 'Use barcode and QR scanner lookups'),
('tools.labels', 'Tools', 'Design label templates and generate ZPL/PDF labels'),
('tools.import', 'Tools', 'Import components and BOM files'),
('tools.export', 'Tools', 'Export components, BOMs, and reports'),
('reports.view', 'Reports', 'Generate and view inventory, valuation, and audit reports'),
('integrations.view', 'Integrations', 'Search external component providers'),
('integrations.manage', 'Integrations', 'Configure external provider credentials and settings'),
('users.manage', 'Administration', 'Manage user accounts and lockouts'),
('roles.manage', 'Administration', 'Manage roles and permission assignments'),
('apikeys.manage', 'Administration', 'Create and revoke scoped API keys'),
('webhooks.manage', 'Administration', 'Configure outbound webhooks and view deliveries'),
('audit.view', 'Administration', 'View audit and security event logs'),
('settings.manage', 'Administration', 'View and modify system settings'),
('backup.manage', 'Administration', 'Create, download, validate, and restore backups'),
('updates.manage', 'Administration', 'Check and manage application updates'),
('system.health', 'Administration', 'View system diagnostics and health status'),
('migration.run', 'Administration', 'Run legacy ReelManager v2.x database migrations');

INSERT INTO Roles (Name, DisplayName, Description, IsSystem, CreatedAt, UpdatedAt) VALUES
('SuperAdmin', 'Super Administrator', 'Full unrestricted system access', 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('Admin', 'Administrator', 'System and operational administration', 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('Engineer', 'Electronics Engineer', 'Components, BOMs, Projects, and Production planning', 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('Operator', 'Warehouse Operator', 'Reels, Stock operations, Goods receipts, Labels', 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('Viewer', 'Read-Only Viewer', 'Read-only access to inventory and engineering views', 1, SYSUTCDATETIME(), SYSUTCDATETIME());

-- SuperAdmin & Admin get all permissions
INSERT INTO RolePermissions (RoleId, PermissionId)
SELECT r.Id, p.Id FROM Roles r CROSS JOIN Permissions p WHERE r.Name IN ('SuperAdmin', 'Admin');

-- Engineer permissions
INSERT INTO RolePermissions (RoleId, PermissionId)
SELECT r.Id, p.Id FROM Roles r JOIN Permissions p ON p.Code IN (
    'dashboard.view','components.view','components.manage','reels.view','inventory.view',
    'projects.view','projects.manage','bom.manage','production.view','production.manage',
    'procurement.view','tools.barcode','tools.labels','tools.import','tools.export','reports.view','integrations.view'
) WHERE r.Name = 'Engineer';

-- Operator permissions
INSERT INTO RolePermissions (RoleId, PermissionId)
SELECT r.Id, p.Id FROM Roles r JOIN Permissions p ON p.Code IN (
    'dashboard.view','components.view','reels.view','reels.manage','reels.split',
    'inventory.view','inventory.operate','inventory.count','production.view','procurement.view',
    'procurement.manage','tools.barcode','tools.labels','reports.view'
) WHERE r.Name = 'Operator';

-- Viewer permissions
INSERT INTO RolePermissions (RoleId, PermissionId)
SELECT r.Id, p.Id FROM Roles r JOIN Permissions p ON p.Code IN (
    'dashboard.view','components.view','reels.view','inventory.view','projects.view','production.view','procurement.view','reports.view'
) WHERE r.Name = 'Viewer';

