import { Suspense, lazy, useEffect } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { useAppStore } from '@/stores/authStore';
import { useT } from '@/locales/i18n';
import { LoadingState, ToastHost } from '@/components/common/UI';
import { ChangePassword } from '@/pages/Auth/ChangePassword';
import DashboardLayout from '@/layouts/DashboardLayout/DashboardLayout';

const InstallerPage = lazy(() => import('@/pages/Installer/InstallerPage'));
const LoginPage = lazy(() => import('@/pages/Auth/LoginPage'));
const DashboardPage = lazy(() => import('@/pages/Dashboard/DashboardPage'));
const ComponentsPage = lazy(() => import('@/pages/Components/ComponentsPage'));
const MasterDataPage = lazy(() => import('@/pages/Components/MasterDataPage'));
const ReelsPage = lazy(() => import('@/pages/Reels/ReelsPage'));
const StockPage = lazy(() => import('@/pages/Inventory/StockPage'));
const PlacesPage = lazy(() => import('@/pages/Inventory/PlacesPage'));
const LedgerPage = lazy(() => import('@/pages/Inventory/LedgerPage'));
const CountsPage = lazy(() => import('@/pages/Inventory/CountsPage'));
const ProjectsPage = lazy(() => import('@/pages/Engineering/ProjectsPage'));
const BomPage = lazy(() => import('@/pages/Engineering/BomPage'));
const ProductionPage = lazy(() => import('@/pages/Engineering/ProductionPage'));
const SuppliersPage = lazy(() => import('@/pages/Procurement/SuppliersPage'));
const OrdersPage = lazy(() => import('@/pages/Procurement/OrdersPage'));
const LookupPage = lazy(() => import('@/pages/Tools/LookupPage'));
const LabelsPage = lazy(() => import('@/pages/Tools/LabelsPage'));
const ReportsPage = lazy(() => import('@/pages/Tools/ReportsPage'));
const IntegrationsPage = lazy(() => import('@/pages/Tools/IntegrationsPage'));
const UsersPage = lazy(() => import('@/pages/Administration/UsersPage'));
const RolesPage = lazy(() => import('@/pages/Administration/RolesPage'));
const AccessPage = lazy(() => import('@/pages/Administration/AccessPage'));
const WebhooksPage = lazy(() => import('@/pages/Administration/WebhooksPage'));
const AuditPage = lazy(() => import('@/pages/Administration/AuditPage'));
const BackupPage = lazy(() => import('@/pages/Administration/BackupPage'));
const SettingsPage = lazy(() => import('@/pages/Administration/SettingsPage'));
const HealthPage = lazy(() => import('@/pages/Administration/HealthPage'));
const ErrorsPage = lazy(() => import('@/pages/Administration/ErrorsPage'));
const AccountPage = lazy(() => import('@/pages/Administration/AccountPage'));
const InboxPage = lazy(() => import('@/pages/Administration/InboxPage'));

function ProtectedShell() {
  const t = useT();
  const { installed, user, loadingAuth, checkBootstrap } = useAppStore();
  if (loadingAuth) return <div className="min-h-screen flex items-center justify-center"><LoadingState /></div>;
  if (installed === null) return <main className="p-8 text-center" role="alert">
    <p>{t('The server cannot be reached. Check your connection.')}</p>
    <button type="button" className="rm-btn rm-btn-primary mt-4" onClick={() => void checkBootstrap()}>{t('Try again')}</button>
  </main>;
  if (!installed) return <Navigate to="/install" replace />;
  if (!user) return <Navigate to="/login" replace />;
  return user.mustChangePassword ? <ChangePassword /> : <DashboardLayout />;
}

/** Hides pages the role cannot use. The server checks the same permission on every request. */
function Guard({ need, children }: { need: string; children: React.ReactNode }) {
  const t = useT();
  const can = useAppStore(s => s.can);
  return can(need) ? children : <p role="alert" className="py-16 text-center">{t('You do not have permission to open this page.')}</p>;
}

function NotFound() {
  const t = useT();
  return <p role="alert" className="py-16 text-center">{t('This page does not exist.')}</p>;
}

function Home() {
  const can = useAppStore(s => s.can);
  return <Navigate to={can('dashboard.view') ? '/dashboard' : '/notifications'} replace />;
}

export default function App() {
  const checkBootstrap = useAppStore((s) => s.checkBootstrap);
  useEffect(() => {
    void checkBootstrap();
    const onUnauthorized = () => useAppStore.getState().setUser(null);
    window.addEventListener('rm:unauthorized', onUnauthorized);
    return () => window.removeEventListener('rm:unauthorized', onUnauthorized);
  }, [checkBootstrap]);

  const page = (path: string, need: string, element: React.ReactNode) => <Route path={path} element={<Guard need={need}>{element}</Guard>} />;
  return <BrowserRouter>
    <ToastHost />
    <Suspense fallback={<div className="min-h-[50vh] flex items-center justify-center"><LoadingState /></div>}>
      <Routes>
        <Route path="/install" element={<InstallerPage />} />
        <Route path="/login" element={<LoginPage />} />
        <Route element={<ProtectedShell />}>
          <Route index element={<Home />} />
          {page('/dashboard', 'dashboard.view', <DashboardPage />)}
          <Route path="/notifications" element={<InboxPage key="n" kind="notifications" />} />
          {page('/activity', 'dashboard.view', <InboxPage key="a" kind="activity" />)}
          {page('/components', 'components.view', <ComponentsPage />)}
          {page('/reels', 'reels.view', <ReelsPage key="all" />)}
          {page('/categories', 'components.view', <MasterDataPage key="c" kind="categories" />)}
          {page('/manufacturers', 'components.view', <MasterDataPage key="m" kind="manufacturers" />)}
          {page('/packages', 'components.view', <MasterDataPage key="p" kind="packages" />)}
          {page('/inventory', 'inventory.view', <StockPage key="all" />)}
          {page('/inventory/low-stock', 'inventory.view', <StockPage key="low" lowStockOnly />)}
          {page('/warehouses', 'inventory.view', <PlacesPage key="w" kind="warehouses" />)}
          {page('/locations', 'inventory.view', <PlacesPage key="l" kind="locations" />)}
          {page('/inventory/movements', 'inventory.view', <LedgerPage key="m" kind="movements" />)}
          {page('/inventory/reservations', 'inventory.view', <LedgerPage key="r" kind="reservations" />)}
          {page('/inventory/counts', 'inventory.view', <CountsPage />)}
          {page('/inventory/expiring', 'reels.view', <ReelsPage key="expiring" filterMode="expiring" />)}
          {page('/inventory/moisture', 'reels.view', <ReelsPage key="moisture" filterMode="moisture" />)}
          {page('/inventory/quarantine', 'reels.view', <ReelsPage key="quarantine" filterMode="quarantine" />)}
          {page('/projects', 'projects.view', <ProjectsPage />)}
          {page('/bom', 'projects.view', <BomPage />)}
          {page('/production', 'production.view', <ProductionPage />)}
          {page('/suppliers', 'procurement.view', <SuppliersPage />)}
          {page('/purchase-orders', 'procurement.view', <OrdersPage />)}
          {page('/tools/finder', 'integrations.view', <LookupPage key="f" kind="finder" />)}
          {page('/tools/scanner', 'tools.barcode', <LookupPage key="s" kind="scanner" />)}
          {page('/tools/labels', 'tools.labels', <LabelsPage />)}
          {page('/reports', 'reports.view', <ReportsPage />)}
          {page('/tools/integrations', 'integrations.view', <IntegrationsPage />)}
          {page('/admin/users', 'users.manage', <UsersPage />)}
          {page('/admin/sessions', 'users.manage', <AccessPage key="s" kind="sessions" />)}
          {page('/admin/roles', 'roles.manage', <RolesPage />)}
          {page('/admin/api-keys', 'apikeys.manage', <AccessPage key="k" kind="api-keys" />)}
          {page('/admin/webhooks', 'webhooks.manage', <WebhooksPage />)}
          {page('/admin/audit', 'audit.view', <AuditPage />)}
          {page('/admin/backup', 'backup.manage', <BackupPage />)}
          {page('/admin/updates', 'updates.manage', <HealthPage key="u" kind="updates" />)}
          {page('/admin/health', 'system.health', <HealthPage key="h" kind="health" />)}
          {page('/settings', 'settings.manage', <SettingsPage />)}
          <Route path="/admin/errors" element={<ErrorsPage />} />
          <Route path="/account" element={<AccountPage />} />
          <Route path="*" element={<NotFound />} />
        </Route>
      </Routes>
    </Suspense>
  </BrowserRouter>;
}
