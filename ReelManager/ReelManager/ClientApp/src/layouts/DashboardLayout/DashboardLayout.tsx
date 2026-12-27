import React, { useCallback, useEffect, useState } from 'react';
import { NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom';
import { faArrowsRotate, faBan, faBarcode, faBars, faBell, faBookmark, faBoxesStacked, faCartShopping, faChartColumn, faCircleQuestion, faCircleUser, faClipboardCheck, faClockRotateLeft, faCompactDisc, faCube, faDatabase, faDesktop, faDiagramProject, faDroplet, faFolderTree, faGear, faGears, faGlobe, faHeartPulse, faHourglassHalf, faIndustry, faKey, faLaptop, faListCheck, faListOl, faLocationDot, faMagnifyingGlass, faMicrochip, faMoon, faPlug, faRightFromBracket, faRightLeft, faShareNodes, faSun, faTableColumns, faTag, faTriangleExclamation, faTruck, faUserShield, faUsers, faWarehouse, faXmark } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import type { IconDefinition } from '@fortawesome/fontawesome-svg-core';
import { useAppStore } from '@/stores/authStore';
import { api, ApiError, describe } from '@/services/api';
import { connectLive } from '@/services/live';
import { k, useT } from '@/locales/i18n';
import { ErrorBoundary } from '@/components/common/UI';

type Item = [to: string, label: string, icon: IconDefinition, permission?: string];
const NAV: [title: string, items: Item[]][] = [
  [k('Workspace'), [
    ['/dashboard', k('Dashboard'), faTableColumns, 'dashboard.view'],
    ['/notifications', k('Notifications'), faBell],
    ['/activity', k('Recent activity'), faClockRotateLeft, 'dashboard.view']]],
  [k('Components'), [
    ['/components', k('All components'), faMicrochip, 'components.view'],
    ['/reels', k('Reels'), faCompactDisc, 'reels.view'],
    ['/categories', k('Categories'), faFolderTree, 'components.view'],
    ['/manufacturers', k('Manufacturers'), faIndustry, 'components.view'],
    ['/packages', k('Packages'), faCube, 'components.view']]],
  [k('Inventory'), [
    ['/inventory', k('Stock overview'), faBoxesStacked, 'inventory.view'],
    ['/warehouses', k('Warehouses'), faWarehouse, 'inventory.view'],
    ['/locations', k('Storage locations'), faLocationDot, 'inventory.view'],
    ['/inventory/movements', k('Stock movements'), faRightLeft, 'inventory.view'],
    ['/inventory/reservations', k('Reservations'), faBookmark, 'inventory.view'],
    ['/inventory/counts', k('Stock counts'), faClipboardCheck, 'inventory.view'],
    ['/inventory/low-stock', k('Low stock'), faTriangleExclamation, 'inventory.view'],
    ['/inventory/expiring', k('Expiring stock'), faHourglassHalf, 'reels.view'],
    ['/inventory/moisture', k('Moisture alerts'), faDroplet, 'reels.view'],
    ['/inventory/quarantine', k('Quarantine'), faBan, 'reels.view']]],
  [k('Engineering'), [
    ['/projects', k('Projects'), faDiagramProject, 'projects.view'],
    ['/bom', k('Bills of materials'), faListOl, 'projects.view'],
    ['/production', k('Production orders'), faGears, 'production.view']]],
  [k('Procurement'), [
    ['/suppliers', k('Suppliers'), faTruck, 'procurement.view'],
    ['/purchase-orders', k('Purchase orders'), faCartShopping, 'procurement.view']]],
  [k('Tools'), [
    ['/tools/finder', k('Component finder'), faMagnifyingGlass, 'integrations.view'],
    ['/tools/scanner', k('Barcode scanner'), faBarcode, 'tools.barcode'],
    ['/tools/labels', k('Labels'), faTag, 'tools.labels'],
    ['/reports', k('Reports'), faChartColumn, 'reports.view'],
    ['/tools/integrations', k('Integrations'), faPlug, 'integrations.view']]],
  [k('Administration'), [
    ['/admin/health', k('System health'), faHeartPulse, 'system.health'],
    ['/admin/users', k('Users'), faUsers, 'users.manage'],
    ['/admin/sessions', k('Sessions'), faLaptop, 'users.manage'],
    ['/admin/roles', k('Roles and permissions'), faUserShield, 'roles.manage'],
    ['/admin/api-keys', k('API keys'), faKey, 'apikeys.manage'],
    ['/admin/webhooks', k('Webhooks'), faShareNodes, 'webhooks.manage'],
    ['/admin/audit', k('Audit log'), faListCheck, 'audit.view'],
    ['/admin/backup', k('Backup and restore'), faDatabase, 'backup.manage'],
    ['/admin/updates', k('Updates'), faArrowsRotate, 'updates.manage'],
    ['/settings', k('Settings'), faGear, 'settings.manage'],
    ['/admin/errors', k('Error codes'), faCircleQuestion]]]
];
const THEMES = { light: [faSun, k('Light')], dark: [faMoon, k('Dark')], system: [faDesktop, k('System')] } as const;

export default function DashboardLayout() {
  const t = useT();
  const navigate = useNavigate();
  const { pathname } = useLocation();
  const { user, can, logout, theme, savePreferences, pushToast } = useAppStore();
  const [menu, setMenu] = useState(false);
  const [unread, setUnread] = useState(0);
  const language = document.documentElement.lang === 'tr' ? 'tr' : 'en';

  const count = useCallback(() => {
    api.get<{ isRead: boolean }[]>('/api/notifications').then(list => setUnread(list.filter(n => !n.isRead).length)).catch(() => undefined);
  }, []);
  useEffect(() => {
    count();
    window.addEventListener('rm:changed', count);
    const stop = connectLive();
    return () => { window.removeEventListener('rm:changed', count); stop(); };
  }, [count]);
  useEffect(() => {
    setMenu(false);
    const current = NAV.flatMap(([, items]) => items).find(([to]) => to === pathname);
    document.title = (current ? t(current[1]) + ' · ' : '') + 'ReelManager';
  }, [pathname, t]);
  useEffect(() => {
    if (!menu) return;
    const close = (e: KeyboardEvent) => { if (e.key === 'Escape') setMenu(false); };
    window.addEventListener('keydown', close);
    return () => window.removeEventListener('keydown', close);
  }, [menu]);

  const prefer = (nextLanguage: 'en' | 'tr', nextTheme: keyof typeof THEMES) =>
    savePreferences(nextLanguage, nextTheme).catch(error => pushToast('error', describe(error)));
  const signOut = async () => {
    try { await logout(); navigate('/login'); } catch (error) { pushToast('error', describe(error)); }
  };
  const [themeIcon, themeName] = THEMES[theme];

  const nav = <nav className="flex-1 overflow-y-auto px-2 py-3 space-y-4" aria-label={t('Main navigation')}>
    {NAV.map(([title, items]) => {
      const visible = items.filter(([, , , permission]) => !permission || can(permission));
      return visible.length > 0 && <div key={title}>
        <div className="px-3 mb-1 text-xs" style={{ color: 'var(--rm-muted)' }}>{t(title)}</div>
        {visible.map(([to, label, icon]) => <NavLink key={to} to={to} end className="flex items-center gap-2.5 px-3 py-1.5 rounded text-sm"
          style={({ isActive }) => isActive ? { background: 'var(--rm-rose)', color: 'var(--rm-active)', fontWeight: 600 } : undefined}>
          <Icon icon={icon} className="shrink-0" /><span className="flex-1">{t(label)}</span>
          {to === '/notifications' && unread > 0 && <span className="text-xs font-semibold px-1.5 rounded-[3px]" style={{ background: 'var(--rm-badge-danger-bg)', color: 'var(--rm-badge-danger-fg)' }}>{unread}</span>}
        </NavLink>)}
      </div>;
    })}
  </nav>;
  const brand = <div className="flex items-center gap-2.5">
    <img src="/logo.svg" alt="" className="w-7 h-7" />
    <span><span className="block font-semibold text-sm leading-tight">ReelManager</span><span className="text-xs" style={{ color: 'var(--rm-muted)' }}>{__APP_VERSION__}</span></span>
  </div>;

  return <div className="min-h-screen flex" style={{ background: 'var(--rm-bg)' }}>
    <a href="#content" className="sr-only focus:not-sr-only focus:fixed focus:z-[70] focus:top-2 focus:left-2 rm-btn rm-btn-primary">{t('Skip to content')}</a>
    <aside className="hidden lg:flex lg:flex-col w-64 shrink-0 border-r sticky top-0 h-screen" style={{ background: 'var(--rm-surface)', borderColor: 'var(--rm-line)' }}>
      <div className="h-14 px-5 flex items-center border-b shrink-0" style={{ borderColor: 'var(--rm-line)' }}>{brand}</div>
      {nav}
      <div className="p-3 border-t shrink-0" style={{ borderColor: 'var(--rm-line)' }}>
        <NavLink to="/account" className="flex items-center gap-2.5 px-3 py-1.5 rounded">
          <Icon icon={faCircleUser} className="shrink-0" />
          <span className="min-w-0"><span className="block text-sm truncate">{user?.firstName} {user?.lastName}</span><span className="block text-xs truncate" style={{ color: 'var(--rm-muted)' }}>{user?.email}</span></span>
        </NavLink>
      </div>
    </aside>
    {menu && <div className="fixed inset-0 z-40 lg:hidden flex">
      <button type="button" tabIndex={-1} aria-hidden="true" className="absolute inset-0" style={{ background: 'rgba(24,26,47,0.55)' }} onClick={() => setMenu(false)} />
      <aside className="relative w-72 max-w-[85vw] h-full flex flex-col" style={{ background: 'var(--rm-surface)' }}>
        <div className="h-14 px-4 flex items-center justify-between border-b" style={{ borderColor: 'var(--rm-line)' }}>{brand}
          <button type="button" autoFocus onClick={() => setMenu(false)} aria-label={t('Close menu')} className="rm-icon-btn"><Icon icon={faXmark} /></button></div>
        {nav}
        <NavLink to="/account" className="p-4 border-t text-sm font-semibold" style={{ borderColor: 'var(--rm-line)' }}>{t('Account and security')}</NavLink>
      </aside>
    </div>}
    <div className="flex-1 flex flex-col min-w-0">
      <header className="h-14 px-4 sm:px-6 flex items-center justify-between gap-3 border-b sticky top-0 z-30" style={{ background: 'var(--rm-surface)', borderColor: 'var(--rm-line)' }}>
        <div className="flex items-center gap-3">
          <button type="button" onClick={() => setMenu(true)} aria-label={t('Open menu')} className="lg:hidden rm-icon-btn"><Icon icon={faBars} /></button>
        </div>
        <div className="flex items-center gap-2">
          <button type="button" onClick={() => prefer(language === 'tr' ? 'en' : 'tr', theme)} className="rm-btn rm-btn-secondary rm-btn-small" title={t('Change language')}>
            <Icon icon={faGlobe} /><span className="sr-only">{t('Change language')}</span>{language.toUpperCase()}</button>
          <button type="button" onClick={() => prefer(language, theme === 'light' ? 'dark' : theme === 'dark' ? 'system' : 'light')} className="rm-btn rm-btn-secondary rm-btn-small"
            aria-label={t('Theme: {{name}}', { name: t(themeName) })} title={t('Theme: {{name}}', { name: t(themeName) })}><Icon icon={themeIcon} /></button>
          <button type="button" onClick={signOut} className="rm-btn rm-btn-secondary rm-btn-small" aria-label={t('Sign out')}><Icon icon={faRightFromBracket} /><span className="hidden sm:inline">{t('Sign out')}</span></button>
        </div>
      </header>
      <main id="content" tabIndex={-1} className="flex-1 p-4 sm:p-6 max-w-[1640px] w-full">
        <ErrorBoundary key={pathname} message={describe(new ApiError(0, 'RENDER_FAILED'))} retry={t('Reload')}><Outlet /></ErrorBoundary>
      </main>
    </div>
  </div>;
}
