import React, { Suspense, lazy, useEffect } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { useAppStore } from '@/stores/authStore';
import { LoadingState, ToastHost } from '@/components/common/UI';
import DashboardLayout from '@/layouts/DashboardLayout/DashboardLayout';

const InstallerPage = lazy(() => import('@/pages/Installer/InstallerPage'));
const LoginPage = lazy(() => import('@/pages/Auth/LoginPage'));
const DashboardPage = lazy(() => import('@/pages/Dashboard/DashboardPage'));
const ComponentsPage = lazy(() => import('@/pages/Components/ComponentsPage').then((m) => ({ default: m.ComponentsPage })));
const MasterDataPage = lazy(() => import('@/pages/Components/ComponentsPage').then((m) => ({ default: m.MasterDataPage })));
const ReelsPage = lazy(() => import('@/pages/Reels/ReelsPage'));
const InventoryOverviewPage = lazy(() => import('@/pages/Inventory/InventoryPage').then((m) => ({ default: m.InventoryOverviewPage })));
const WarehousesAndLocationsPage = lazy(() => import('@/pages/Inventory/InventoryPage').then((m) => ({ default: m.WarehousesAndLocationsPage })));
const EngineeringPage = lazy(() => import('@/pages/Engineering/EngineeringPage'));
const ProcurementPage = lazy(() => import('@/pages/Procurement/ProcurementPage'));
const ToolsPage = lazy(() => import('@/pages/Tools/ToolsPage'));
const AdminPage = lazy(() => import('@/pages/Administration/AdminPage'));

function ProtectedShell() {
  const { installed, user, loadingAuth } = useAppStore();
  if (loadingAuth) return <div className="min-h-screen flex items-center justify-center"><LoadingState label="Initializing ReelManager..." /></div>;
  if (installed === false) return <Navigate to="/install" replace />;
  if (!user) return <Navigate to="/login" replace />;
  return <DashboardLayout />;
}

export default function App() {
  const checkBootstrap = useAppStore((s) => s.checkBootstrap);

  useEffect(() => {
    checkBootstrap();
    const onUnauthorized = () => useAppStore.getState().setUser(null);
    window.addEventListener('rm:unauthorized', onUnauthorized);
    return () => window.removeEventListener('rm:unauthorized', onUnauthorized);
  }, [checkBootstrap]);

  return (
    <BrowserRouter>
      <ToastHost />
      <Suspense fallback={<div className="min-h-screen flex items-center justify-center"><LoadingState /></div>}>
        <Routes>
          <Route path="/install" element={<InstallerPage />} />
          <Route path="/login" element={<LoginPage />} />

          <Route element={<ProtectedShell />}>
            <Route index element={<Navigate to="/dashboard" replace />} />
            <Route path="/dashboard" element={<DashboardPage />} />
            <Route path="/notifications" element={<AdminPage section="notifications" />} />
            <Route path="/activity" element={<AdminPage section="activity" />} />

            <Route path="/components" element={<ComponentsPage />} />
            <Route path="/reels" element={<ReelsPage />} />
            <Route path="/categories" element={<MasterDataPage kind="categories" />} />
            <Route path="/manufacturers" element={<MasterDataPage kind="manufacturers" />} />
            <Route path="/packages" element={<MasterDataPage kind="packages" />} />

            <Route path="/inventory" element={<InventoryOverviewPage />} />
            <Route path="/warehouses" element={<WarehousesAndLocationsPage mode="warehouses" />} />
            <Route path="/locations" element={<WarehousesAndLocationsPage mode="locations" />} />
            <Route path="/inventory/movements" element={<WarehousesAndLocationsPage mode="movements" />} />
            <Route path="/inventory/reservations" element={<WarehousesAndLocationsPage mode="reservations" />} />
            <Route path="/inventory/counts" element={<WarehousesAndLocationsPage mode="counts" />} />
            <Route path="/inventory/low-stock" element={<InventoryOverviewPage lowStockOnly />} />
            <Route path="/inventory/expiring" element={<ReelsPage filterMode="expiring" />} />
            <Route path="/inventory/quarantine" element={<ReelsPage filterMode="quarantine" />} />

            <Route path="/projects" element={<EngineeringPage section="projects" />} />
            <Route path="/bom" element={<EngineeringPage section="bom" />} />
            <Route path="/production" element={<EngineeringPage section="production" />} />

            <Route path="/suppliers" element={<ProcurementPage section="suppliers" />} />
            <Route path="/purchase-orders" element={<ProcurementPage section="purchase-orders" />} />

            <Route path="/tools/finder" element={<ToolsPage section="finder" />} />
            <Route path="/tools/scanner" element={<ToolsPage section="scanner" />} />
            <Route path="/tools/labels" element={<ToolsPage section="labels" />} />
            <Route path="/reports" element={<ToolsPage section="reports" />} />
            <Route path="/tools/integrations" element={<ToolsPage section="integrations" />} />

            <Route path="/admin/users" element={<AdminPage section="users" />} />
            <Route path="/admin/api-keys" element={<AdminPage section="api-keys" />} />
            <Route path="/admin/audit" element={<AdminPage section="audit" />} />
            <Route path="/admin/backup" element={<AdminPage section="backup" />} />
            <Route path="/admin/updates" element={<AdminPage section="updates" />} />
            <Route path="/settings" element={<AdminPage section="settings" />} />
            <Route path="/admin/health" element={<AdminPage section="health" />} />
            <Route path="/account" element={<AdminPage section="account" />} />
          </Route>

          <Route path="*" element={<Navigate to="/dashboard" replace />} />
        </Routes>
      </Suspense>
    </BrowserRouter>
  );
}
