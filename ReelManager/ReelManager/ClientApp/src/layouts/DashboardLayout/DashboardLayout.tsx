import React, { useState } from 'react';
import { NavLink, Outlet, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import {
  LayoutDashboard, Bell, Activity, Cpu, Disc3, FolderTree, Factory, Box,
  Warehouse, MapPin, ArrowLeftRight, BookmarkCheck, ClipboardCheck, AlertTriangle,
  Clock, ShieldAlert, FolderKanban, FileSpreadsheet, Cog, Truck, ShoppingCart,
  Search, ScanBarcode, Tag, FileBarChart, Plug, Users, KeyRound, ShieldCheck,
  HardDriveDownload, RefreshCw, Settings, HeartPulse, UserCircle, LogOut,
  Menu, X, Sun, Moon, Monitor, Globe
} from 'lucide-react';
import { useAppStore } from '@/stores/authStore';

interface NavItem {
  to: string;
  labelKey: string;
  icon: React.ReactNode;
  permission?: string;
}

interface NavGroup {
  titleKey: string;
  items: NavItem[];
}

const NAV_GROUPS: NavGroup[] = [
  {
    titleKey: 'nav.workspace',
    items: [
      { to: '/dashboard', labelKey: 'nav.dashboard', icon: <LayoutDashboard className="w-4 h-4" />, permission: 'dashboard.view' },
      { to: '/notifications', labelKey: 'nav.notifications', icon: <Bell className="w-4 h-4" /> },
      { to: '/activity', labelKey: 'nav.activity', icon: <Activity className="w-4 h-4" />, permission: 'dashboard.view' }
    ]
  },
  {
    titleKey: 'nav.componentsSection',
    items: [
      { to: '/components', labelKey: 'nav.allComponents', icon: <Cpu className="w-4 h-4" />, permission: 'components.view' },
      { to: '/reels', labelKey: 'nav.reels', icon: <Disc3 className="w-4 h-4" />, permission: 'reels.view' },
      { to: '/categories', labelKey: 'nav.categories', icon: <FolderTree className="w-4 h-4" />, permission: 'components.view' },
      { to: '/manufacturers', labelKey: 'nav.manufacturers', icon: <Factory className="w-4 h-4" />, permission: 'components.view' },
      { to: '/packages', labelKey: 'nav.packages', icon: <Box className="w-4 h-4" />, permission: 'components.view' }
    ]
  },
  {
    titleKey: 'nav.inventorySection',
    items: [
      { to: '/inventory', labelKey: 'nav.stockOverview', icon: <Box className="w-4 h-4" />, permission: 'inventory.view' },
      { to: '/warehouses', labelKey: 'nav.warehouses', icon: <Warehouse className="w-4 h-4" />, permission: 'inventory.view' },
      { to: '/locations', labelKey: 'nav.locations', icon: <MapPin className="w-4 h-4" />, permission: 'inventory.view' },
      { to: '/inventory/movements', labelKey: 'nav.stockMovements', icon: <ArrowLeftRight className="w-4 h-4" />, permission: 'inventory.view' },
      { to: '/inventory/reservations', labelKey: 'nav.reservations', icon: <BookmarkCheck className="w-4 h-4" />, permission: 'inventory.view' },
      { to: '/inventory/counts', labelKey: 'nav.stockCounts', icon: <ClipboardCheck className="w-4 h-4" />, permission: 'inventory.view' },
      { to: '/inventory/low-stock', labelKey: 'nav.lowStock', icon: <AlertTriangle className="w-4 h-4" />, permission: 'inventory.view' },
      { to: '/inventory/expiring', labelKey: 'nav.expiring', icon: <Clock className="w-4 h-4" />, permission: 'inventory.view' },
      { to: '/inventory/quarantine', labelKey: 'nav.quarantine', icon: <ShieldAlert className="w-4 h-4" />, permission: 'inventory.view' }
    ]
  },
  {
    titleKey: 'nav.engineeringSection',
    items: [
      { to: '/projects', labelKey: 'nav.projects', icon: <FolderKanban className="w-4 h-4" />, permission: 'projects.view' },
      { to: '/bom', labelKey: 'nav.bom', icon: <FileSpreadsheet className="w-4 h-4" />, permission: 'projects.view' },
      { to: '/production', labelKey: 'nav.productionOrders', icon: <Cog className="w-4 h-4" />, permission: 'production.view' }
    ]
  },
  {
    titleKey: 'nav.procurementSection',
    items: [
      { to: '/suppliers', labelKey: 'nav.suppliers', icon: <Truck className="w-4 h-4" />, permission: 'procurement.view' },
      { to: '/purchase-orders', labelKey: 'nav.purchaseOrders', icon: <ShoppingCart className="w-4 h-4" />, permission: 'procurement.view' }
    ]
  },
  {
    titleKey: 'nav.toolsSection',
    items: [
      { to: '/tools/finder', labelKey: 'nav.componentFinder', icon: <Search className="w-4 h-4" />, permission: 'integrations.view' },
      { to: '/tools/scanner', labelKey: 'nav.scanner', icon: <ScanBarcode className="w-4 h-4" />, permission: 'tools.barcode' },
      { to: '/tools/labels', labelKey: 'nav.labelStudio', icon: <Tag className="w-4 h-4" />, permission: 'tools.labels' },
      { to: '/reports', labelKey: 'nav.reports', icon: <FileBarChart className="w-4 h-4" />, permission: 'reports.view' },
      { to: '/tools/integrations', labelKey: 'nav.integrations', icon: <Plug className="w-4 h-4" />, permission: 'integrations.view' }
    ]
  },
  {
    titleKey: 'nav.adminSection',
    items: [
      { to: '/admin/users', labelKey: 'nav.users', icon: <Users className="w-4 h-4" />, permission: 'users.manage' },
      { to: '/admin/api-keys', labelKey: 'nav.apiKeys', icon: <KeyRound className="w-4 h-4" />, permission: 'apikeys.manage' },
      { to: '/admin/audit', labelKey: 'nav.auditLogs', icon: <ShieldCheck className="w-4 h-4" />, permission: 'audit.view' },
      { to: '/admin/backup', labelKey: 'nav.backup', icon: <HardDriveDownload className="w-4 h-4" />, permission: 'backup.manage' },
      { to: '/admin/updates', labelKey: 'nav.updates', icon: <RefreshCw className="w-4 h-4" />, permission: 'updates.manage' },
      { to: '/settings', labelKey: 'nav.settings', icon: <Settings className="w-4 h-4" />, permission: 'settings.manage' },
      { to: '/admin/health', labelKey: 'nav.systemHealth', icon: <HeartPulse className="w-4 h-4" />, permission: 'system.health' }
    ]
  }
];

export default function DashboardLayout() {
  const { t, i18n } = useTranslation();
  const navigate = useNavigate();
  const { user, can, logout, theme, setTheme } = useAppStore();
  const [mobileOpen, setMobileOpen] = useState(false);

  const toggleLanguage = () => {
    const next = i18n.language === 'tr' ? 'en' : 'tr';
    i18n.changeLanguage(next);
    localStorage.setItem('rm_lang', next);
  };

  const cycleTheme = () => {
    const next = theme === 'light' ? 'dark' : theme === 'dark' ? 'system' : 'light';
    setTheme(next);
  };

  const handleLogout = async () => {
    await logout();
    navigate('/login');
  };

  const renderNav = () => (
    <nav className="flex-1 overflow-y-auto px-3 py-4 space-y-5" aria-label="Main navigation">
      {NAV_GROUPS.map((group) => {
        const visible = group.items.filter((i) => !i.permission || can(i.permission));
        if (visible.length === 0) return null;
        return (
          <div key={group.titleKey}>
            <div className="px-3 mb-1.5 text-[11px] font-bold uppercase tracking-wider font-heading" style={{ color: 'var(--rm-muted)' }}>
              {t(group.titleKey)}
            </div>
            <div className="space-y-0.5">
              {visible.map((item) => (
                <NavLink
                  key={item.to}
                  to={item.to}
                  end={item.to === '/inventory' || item.to === '/components'}
                  onClick={() => setMobileOpen(false)}
                  className={({ isActive }) =>
                    `flex items-center gap-2.5 px-3 py-2 rounded-[9px] text-sm font-medium transition-colors ${
                      isActive ? 'font-semibold' : ''
                    }`
                  }
                  style={({ isActive }) =>
                    isActive
                      ? { background: 'var(--rm-rose)', color: 'var(--rm-active)' }
                      : { color: 'var(--rm-ink)' }
                  }
                >
                  {item.icon}
                  <span className="truncate">{t(item.labelKey)}</span>
                </NavLink>
              ))}
            </div>
          </div>
        );
      })}
    </nav>
  );

  return (
    <div className="min-h-screen flex" style={{ background: 'var(--rm-bg)' }}>
      {/* Desktop Sidebar */}
      <aside
        className="hidden lg:flex lg:flex-col w-64 shrink-0 border-r sticky top-0 h-screen"
        style={{ background: 'var(--rm-surface)', borderColor: 'var(--rm-line)' }}
      >
        <div className="h-16 px-5 flex items-center gap-2.5 border-b shrink-0" style={{ borderColor: 'var(--rm-line)' }}>
          <div className="w-8 h-8 rounded-lg flex items-center justify-center text-white font-heading font-extrabold text-sm" style={{ background: 'var(--rm-primary)' }}>
            RM
          </div>
          <div>
            <div className="font-heading font-bold text-sm leading-tight">ReelManager</div>
            <div className="text-[11px]" style={{ color: 'var(--rm-muted)' }}>v1.0.0 Open Source</div>
          </div>
        </div>
        {renderNav()}
        <div className="p-3 border-t shrink-0" style={{ borderColor: 'var(--rm-line)' }}>
          <NavLink
            to="/account"
            className="flex items-center gap-2.5 px-3 py-2 rounded-[9px] text-sm hover:opacity-85"
            style={{ background: 'var(--rm-hover)', color: 'var(--rm-ink)' }}
          >
            <UserCircle className="w-4 h-4 shrink-0" />
            <div className="min-w-0 flex-1">
              <div className="font-semibold text-xs truncate">{user?.firstName} {user?.lastName}</div>
              <div className="text-[11px] truncate" style={{ color: 'var(--rm-muted)' }}>{user?.email}</div>
            </div>
          </NavLink>
        </div>
      </aside>

      {/* Mobile Drawer */}
      {mobileOpen && (
        <div className="fixed inset-0 z-50 lg:hidden flex">
          <div className="fixed inset-0" style={{ background: 'rgba(24,26,47,0.55)' }} onClick={() => setMobileOpen(false)} />
          <aside className="relative w-72 max-w-[85vw] h-full flex flex-col z-10" style={{ background: 'var(--rm-surface)' }}>
            <div className="h-16 px-4 flex items-center justify-between border-b" style={{ borderColor: 'var(--rm-line)' }}>
              <span className="font-heading font-bold">ReelManager</span>
              <button type="button" onClick={() => setMobileOpen(false)} aria-label="Close navigation" className="p-1.5 rounded-lg" style={{ background: 'var(--rm-hover)' }}>
                <X className="w-4 h-4" />
              </button>
            </div>
            {renderNav()}
          </aside>
        </div>
      )}

      {/* Main Column */}
      <div className="flex-1 flex flex-col min-w-0">
        <header
          className="h-16 px-4 sm:px-6 flex items-center justify-between gap-3 border-b sticky top-0 z-30"
          style={{ background: 'var(--rm-surface)', borderColor: 'var(--rm-line)' }}
        >
          <div className="flex items-center gap-3">
            <button
              type="button"
              onClick={() => setMobileOpen(true)}
              aria-label="Open menu"
              className="lg:hidden p-2 rounded-lg"
              style={{ background: 'var(--rm-hover)' }}
            >
              <Menu className="w-5 h-5" />
            </button>
            <span className="text-xs font-medium hidden sm:inline" style={{ color: 'var(--rm-muted)' }}>
              {t('tagline')}
            </span>
          </div>

          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={toggleLanguage}
              className="rm-btn rm-btn-secondary !py-1.5 !px-2.5 text-xs"
              title="Switch Language"
            >
              <Globe className="w-3.5 h-3.5" />
              {i18n.language.toUpperCase()}
            </button>
            <button
              type="button"
              onClick={cycleTheme}
              className="rm-btn rm-btn-secondary !py-1.5 !px-2.5 text-xs"
              title={`Theme: ${theme}`}
            >
              {theme === 'light' ? <Sun className="w-3.5 h-3.5" /> : theme === 'dark' ? <Moon className="w-3.5 h-3.5" /> : <Monitor className="w-3.5 h-3.5" />}
            </button>
            <button
              type="button"
              onClick={handleLogout}
              className="rm-btn rm-btn-secondary !py-1.5 !px-2.5 text-xs"
            >
              <LogOut className="w-3.5 h-3.5" />
              <span className="hidden sm:inline">{t('nav.logout')}</span>
            </button>
          </div>
        </header>

        <main className="flex-1 p-4 sm:p-6 lg:p-8 max-w-[1640px] w-full mx-auto">
          <Outlet />
        </main>

        <footer className="px-6 py-3 border-t text-xs flex flex-wrap items-center justify-between gap-2" style={{ background: 'var(--rm-surface)', borderColor: 'var(--rm-line)', color: 'var(--rm-muted)' }}>
          <span>ReelManager 1.0.0 — Open Source (AGPL-3.0)</span>
          <a href="https://reelmanager.com.tr" target="_blank" rel="noreferrer" className="underline">reelmanager.com.tr</a>
        </footer>
      </div>
    </div>
  );
}
