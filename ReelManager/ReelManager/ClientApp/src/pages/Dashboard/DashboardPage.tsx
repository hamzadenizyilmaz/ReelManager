import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { Cpu, Disc3, PackageCheck, AlertTriangle, DollarSign, FolderKanban, Cog, ShoppingCart, RefreshCw } from 'lucide-react';
import { api } from '@/services/api';
import { Badge, Card, EmptyState, LoadingState, PageHeader, StatCard } from '@/components/common/UI';

interface DashboardStats {
  totalComponents: number;
  totalInventoryQuantity: number;
  activeReels: number;
  availableStock: number;
  reservedStock: number;
  lowStockComponents: number;
  expiringStock: number;
  totalInventoryValue: number;
  activeProjects: number;
  activeProductionOrders: number;
  pendingPurchaseOrders: number;
  warehouseDistribution: { label: string; count: number; quantity: number; value: number }[];
  categoryDistribution: { label: string; count: number; quantity: number; value: number }[];
  monthlyStockMovements: { month: string; stockIn: number; stockOut: number }[];
  recentMovements: { id: number; movementNumber: string; movementType: string; componentName: string; mpn: string; quantity: number; warehouseName: string; createdAt: string }[];
  criticalAlerts: { alertType: string; severity: string; title: string; description: string; linkUrl: string }[];
}

export default function DashboardPage() {
  const navigate = useNavigate();
  const [stats, setStats] = useState<DashboardStats | null>(null);
  const [days, setDays] = useState(30);
  const [loading, setLoading] = useState(true);

  const load = async () => {
    setLoading(true);
    try {
      const data = await api.get<DashboardStats>(`/api/dashboard/statistics?days=${days}`);
      setStats(data);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => { load(); }, [days]);

  if (loading && !stats) return <LoadingState label="Loading live inventory analytics..." />;
  if (!stats) return <EmptyState title="Unable to load dashboard" />;

  return (
    <div className="space-y-6">
      <PageHeader
        title="Dashboard"
        subtitle="Real-time electronics component, physical reel, and production overview."
        actions={
          <>
            <select className="rm-input !w-auto text-sm" value={days} onChange={(e) => setDays(Number(e.target.value))}>
              <option value={7}>Last 7 Days</option>
              <option value={30}>Last 30 Days</option>
              <option value={90}>Last 90 Days</option>
            </select>
            <button type="button" className="rm-btn rm-btn-secondary" onClick={load}>
              <RefreshCw className="w-4 h-4" /> Refresh
            </button>
          </>
        }
      />

      {stats.criticalAlerts.length > 0 && (
        <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
          {stats.criticalAlerts.map((a) => (
            <div
              key={a.alertType}
              onClick={() => navigate(a.linkUrl)}
              className="rm-card p-4 cursor-pointer flex items-center justify-between gap-3"
              style={{ borderLeft: `4px solid ${a.severity === 'danger' ? 'var(--rm-danger)' : 'var(--rm-badge-warn-fg)'}` }}
            >
              <div>
                <div className="font-semibold text-sm">{a.title}</div>
                <div className="text-xs" style={{ color: 'var(--rm-muted)' }}>{a.description}</div>
              </div>
              <Badge tone={a.severity === 'danger' ? 'danger' : 'warning'}>{a.alertType}</Badge>
            </div>
          ))}
        </div>
      )}

      <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-4">
        <StatCard label="Total Components" value={stats.totalComponents.toLocaleString()} sublabel="Active Master Parts" icon={<Cpu className="w-4 h-4" />} onClick={() => navigate('/components')} />
        <StatCard label="Active Reels" value={stats.activeReels.toLocaleString()} sublabel={`${stats.totalInventoryQuantity.toLocaleString()} total pcs`} tone="success" icon={<Disc3 className="w-4 h-4" />} onClick={() => navigate('/reels')} />
        <StatCard label="Available / Reserved" value={stats.availableStock.toLocaleString()} sublabel={`${stats.reservedStock.toLocaleString()} reserved`} icon={<PackageCheck className="w-4 h-4" />} onClick={() => navigate('/inventory')} />
        <StatCard label="Inventory Value" value={`$${stats.totalInventoryValue.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`} sublabel={`${stats.lowStockComponents} low stock`} tone={stats.lowStockComponents > 0 ? 'warning' : 'success'} icon={<DollarSign className="w-4 h-4" />} onClick={() => navigate('/reports')} />
        <StatCard label="Low Stock Alerts" value={stats.lowStockComponents} sublabel={`${stats.expiringStock} expiring soon`} tone={stats.lowStockComponents > 0 ? 'danger' : 'success'} icon={<AlertTriangle className="w-4 h-4" />} onClick={() => navigate('/inventory/low-stock')} />
        <StatCard label="Active Projects" value={stats.activeProjects} sublabel="Engineering BOMs" icon={<FolderKanban className="w-4 h-4" />} onClick={() => navigate('/projects')} />
        <StatCard label="Production Orders" value={stats.activeProductionOrders} sublabel="Planned & In-Progress" icon={<Cog className="w-4 h-4" />} onClick={() => navigate('/production')} />
        <StatCard label="Pending POs" value={stats.pendingPurchaseOrders} sublabel="Procurement Queue" icon={<ShoppingCart className="w-4 h-4" />} onClick={() => navigate('/purchase-orders')} />
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
        <Card title="Warehouse Distribution" subtitle="Active reels and total units per warehouse">
          {stats.warehouseDistribution.length === 0 ? (
            <EmptyState title="No warehouses yet" />
          ) : (
            <div className="space-y-3">
              {stats.warehouseDistribution.map((w) => {
                const max = Math.max(1, ...stats.warehouseDistribution.map((x) => x.quantity));
                const pct = Math.round((w.quantity / max) * 100);
                return (
                  <div key={w.label}>
                    <div className="flex justify-between text-sm mb-1">
                      <span className="font-medium">{w.label}</span>
                      <span className="tabular-nums text-xs" style={{ color: 'var(--rm-muted)' }}>{w.count} reels • {w.quantity.toLocaleString()} pcs</span>
                    </div>
                    <div className="h-2 rounded-full overflow-hidden" style={{ background: 'var(--rm-hover)' }}>
                      <div className="h-full rounded-full" style={{ width: `${pct}%`, background: 'var(--rm-primary)' }} />
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </Card>

        <Card title="Category Distribution" subtitle="Top component categories by part count">
          {stats.categoryDistribution.length === 0 ? (
            <EmptyState title="No components categorized yet" description="Create your first electronic component to populate category distribution." />
          ) : (
            <div className="space-y-3">
              {stats.categoryDistribution.map((c) => {
                const max = Math.max(1, ...stats.categoryDistribution.map((x) => x.count));
                const pct = Math.round((c.count / max) * 100);
                return (
                  <div key={c.label}>
                    <div className="flex justify-between text-sm mb-1">
                      <span className="font-medium">{c.label}</span>
                      <span className="tabular-nums text-xs" style={{ color: 'var(--rm-muted)' }}>{c.count} parts • {c.quantity.toLocaleString()} pcs</span>
                    </div>
                    <div className="h-2 rounded-full overflow-hidden" style={{ background: 'var(--rm-hover)' }}>
                      <div className="h-full rounded-full" style={{ width: `${pct}%`, background: 'var(--rm-focus)' }} />
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </Card>
      </div>

      <Card title="Recent Stock Movements" subtitle="Immutable transaction ledger">
        {stats.recentMovements.length === 0 ? (
          <EmptyState title="No stock movements recorded yet" description="Receive a reel or execute a stock-in operation to see movements here." />
        ) : (
          <div className="overflow-x-auto">
            <table className="rm-table">
              <thead>
                <tr>
                  <th>Movement #</th>
                  <th>Type</th>
                  <th>Component</th>
                  <th>MPN</th>
                  <th>Warehouse</th>
                  <th className="text-right">Qty</th>
                  <th>Date</th>
                </tr>
              </thead>
              <tbody>
                {stats.recentMovements.map((m) => (
                  <tr key={m.id}>
                    <td className="font-mono text-xs">{m.movementNumber}</td>
                    <td><Badge tone={m.quantity >= 0 ? 'success' : 'warning'}>{m.movementType}</Badge></td>
                    <td className="font-medium">{m.componentName}</td>
                    <td className="font-mono text-xs">{m.mpn}</td>
                    <td>{m.warehouseName}</td>
                    <td className="text-right font-semibold tabular-nums">{m.quantity > 0 ? `+${m.quantity}` : m.quantity}</td>
                    <td className="text-xs" style={{ color: 'var(--rm-muted)' }}>{new Date(m.createdAt).toLocaleString()}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>
    </div>
  );
}
