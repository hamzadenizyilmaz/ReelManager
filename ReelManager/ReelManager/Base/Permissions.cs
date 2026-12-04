namespace ReelManager.Base;

/// <summary>
/// Authoritative RBAC permission keys enforced across API controllers, services, and frontend PermissionGuard.
/// </summary>
public static class Permissions
{
    public const string DashboardView = "dashboard.view";

    public const string ComponentsView = "components.view";
    public const string ComponentsManage = "components.manage";
    public const string ComponentsDelete = "components.delete";

    public const string ReelsView = "reels.view";
    public const string ReelsManage = "reels.manage";
    public const string ReelsSplit = "reels.split";

    public const string InventoryView = "inventory.view";
    public const string InventoryOperate = "inventory.operate";
    public const string InventoryCount = "inventory.count";
    public const string WarehousesManage = "warehouses.manage";

    public const string ProjectsView = "projects.view";
    public const string ProjectsManage = "projects.manage";
    public const string BomManage = "bom.manage";

    public const string ProductionView = "production.view";
    public const string ProductionManage = "production.manage";

    public const string ProcurementView = "procurement.view";
    public const string ProcurementManage = "procurement.manage";

    public const string ToolsBarcode = "tools.barcode";
    public const string ToolsLabels = "tools.labels";
    public const string ToolsImport = "tools.import";
    public const string ToolsExport = "tools.export";
    public const string ReportsView = "reports.view";

    public const string IntegrationsView = "integrations.view";
    public const string IntegrationsManage = "integrations.manage";

    public const string UsersManage = "users.manage";
    public const string RolesManage = "roles.manage";
    public const string ApiKeysManage = "apikeys.manage";
    public const string WebhooksManage = "webhooks.manage";
    public const string AuditView = "audit.view";
    public const string SettingsManage = "settings.manage";
    public const string BackupManage = "backup.manage";
    public const string UpdatesManage = "updates.manage";
    public const string SystemHealthView = "system.health";
    public const string MigrationRun = "migration.run";

    public static readonly IReadOnlyList<(string Code, string Module, string Description)> All = new[]
    {
        (DashboardView, "Workspace", "View dashboard analytics and activity"),
        (ComponentsView, "Components", "View components, categories, manufacturers, packages, datasheets"),
        (ComponentsManage, "Components", "Create and edit components and master data"),
        (ComponentsDelete, "Components", "Archive or delete components and master data"),
        (ReelsView, "Reels", "View physical reels, lots, and traceability history"),
        (ReelsManage, "Reels", "Create, receive, update, transfer, quarantine, and scrap reels"),
        (ReelsSplit, "Reels", "Split physical reels into child reels"),
        (InventoryView, "Inventory", "View warehouses, locations, balances, and stock movements"),
        (InventoryOperate, "Inventory", "Execute stock in, out, transfer, adjust, and reservation operations"),
        (InventoryCount, "Inventory", "Create and reconcile physical stock counts"),
        (WarehousesManage, "Inventory", "Create and edit warehouses and storage locations"),
        (ProjectsView, "Engineering", "View engineering projects, PCB files, and BOMs"),
        (ProjectsManage, "Engineering", "Create and edit engineering projects and PCB files"),
        (BomManage, "Engineering", "Create, revise, import, reserve, and edit BOMs"),
        (ProductionView, "Production", "View production orders, planning, and pick lists"),
        (ProductionManage, "Production", "Create, start, consume, complete, and cancel production orders"),
        (ProcurementView, "Procurement", "View suppliers, purchase orders, and price history"),
        (ProcurementManage, "Procurement", "Manage suppliers, purchase orders, and goods receipts"),
        (ToolsBarcode, "Tools", "Use barcode and QR scanner lookups"),
        (ToolsLabels, "Tools", "Design label templates and generate ZPL/PDF labels"),
        (ToolsImport, "Tools", "Import components and BOM files"),
        (ToolsExport, "Tools", "Export components, BOMs, and reports"),
        (ReportsView, "Reports", "Generate and view inventory, valuation, and audit reports"),
        (IntegrationsView, "Integrations", "Search external component providers"),
        (IntegrationsManage, "Integrations", "Configure external provider credentials and settings"),
        (UsersManage, "Administration", "Manage user accounts and lockouts"),
        (RolesManage, "Administration", "Manage roles and permission assignments"),
        (ApiKeysManage, "Administration", "Create and revoke scoped API keys"),
        (WebhooksManage, "Administration", "Configure outbound webhooks and view deliveries"),
        (AuditView, "Administration", "View audit and security event logs"),
        (SettingsManage, "Administration", "View and modify system settings"),
        (BackupManage, "Administration", "Create, download, validate, and restore backups"),
        (UpdatesManage, "Administration", "Check and manage application updates"),
        (SystemHealthView, "Administration", "View system diagnostics and health status"),
        (MigrationRun, "Administration", "Run legacy ReelManager v2.x database migrations")
    };
}
