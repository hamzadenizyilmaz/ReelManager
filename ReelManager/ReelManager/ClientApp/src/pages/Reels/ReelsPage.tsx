import React, { useEffect, useState } from 'react';
import { Plus, Scissors, Tag, ShieldAlert, RefreshCw } from 'lucide-react';
import { api, ApiError } from '@/services/api';
import { useAppStore } from '@/stores/authStore';
import { Badge, Card, EmptyState, LoadingState, Modal, PageHeader, PermissionGuard } from '@/components/common/UI';

interface ReelRow {
  id: number; reelCode: string; componentName: string; componentMpn: string; stockForm: string;
  lotNumber?: string; mslLevel?: string; currentQuantity: number; availableQuantity: number;
  reservedQuantity: number; quarantineQuantity: number; warehouseName: string; locationCode?: string;
  status: string; isLegacyInventory: boolean;
}

export default function ReelsPage({ filterMode }: { filterMode?: 'expiring' | 'quarantine' }) {
  const { pushToast } = useAppStore();
  const [reels, setReels] = useState<ReelRow[]>([]);
  const [components, setComponents] = useState<{ id: number; name: string; manufacturerPartNumber: string }[]>([]);
  const [warehouses, setWarehouses] = useState<{ id: number; name: string }[]>([]);
  const [loading, setLoading] = useState(true);

  const [createOpen, setCreateOpen] = useState(false);
  const [componentId, setComponentId] = useState<number>(0);
  const [warehouseId, setWarehouseId] = useState<number>(0);
  const [stockForm, setStockForm] = useState('Reel');
  const [initialQuantity, setInitialQuantity] = useState(1000);
  const [lotNumber, setLotNumber] = useState('');
  const [mslLevel, setMslLevel] = useState('MSL 1');
  const [unitCost, setUnitCost] = useState(0.05);

  const [splitTarget, setSplitTarget] = useState<ReelRow | null>(null);
  const [splitQty, setSplitQty] = useState(100);
  const [zplPreview, setZplPreview] = useState<string | null>(null);

  const load = async () => {
    setLoading(true);
    try {
      const qs = filterMode === 'expiring' ? '&expiringOnly=true' : filterMode === 'quarantine' ? '&quarantineOnly=true' : '';
      const [r, c, w] = await Promise.all([
        api.get<{ items: ReelRow[] }>(`/api/reels?pageSize=100${qs}`),
        api.get<{ items: { id: number; name: string; manufacturerPartNumber: string }[] }>('/api/components?pageSize=200'),
        api.get<{ id: number; name: string }[]>('/api/warehouses')
      ]);
      setReels(r.items);
      setComponents(c.items);
      setWarehouses(w);
      if (c.items.length > 0 && componentId === 0) setComponentId(c.items[0].id);
      if (w.length > 0 && warehouseId === 0) setWarehouseId(w[0].id);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => { load(); }, [filterMode]);

  const createReel = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      await api.post('/api/reels', { componentId, warehouseId, stockForm, initialQuantity, lotNumber: lotNumber || null, mslLevel, unitCost, currency: 'USD' });
      pushToast('success', 'Physical reel created.');
      setCreateOpen(false);
      load();
    } catch (err) {
      pushToast('error', err instanceof ApiError ? err.message : 'Failed to create reel');
    }
  };

  const doSplit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!splitTarget) return;
    try {
      await api.post(`/api/reels/${splitTarget.id}/split`, { splitQuantity: splitQty });
      pushToast('success', 'Reel split completed with parent traceability.');
      setSplitTarget(null);
      load();
    } catch (err) {
      pushToast('error', err instanceof ApiError ? err.message : 'Split failed');
    }
  };

  const toggleQuarantine = async (reel: ReelRow) => {
    const next = reel.status === 'Quarantine' ? 'Active' : 'Quarantine';
    try {
      await api.post(`/api/reels/${reel.id}/status?status=${next}`);
      pushToast('success', `Reel moved to ${next}.`);
      load();
    } catch (err) {
      pushToast('error', err instanceof ApiError ? err.message : 'Status update failed');
    }
  };

  const showZpl = async (reelId: number) => {
    try {
      const res = await api.get<{ zpl: string }>(`/api/labels/zpl/reel/${reelId}`);
      setZplPreview(res.zpl);
    } catch (err) {
      pushToast('error', err instanceof ApiError ? err.message : 'ZPL generation failed');
    }
  };

  return (
    <div className="space-y-6">
      <PageHeader
        title={filterMode === 'expiring' ? 'Expiring Stock (30 Days)' : filterMode === 'quarantine' ? 'Quarantine Stock' : 'Physical Reel Management'}
        subtitle="Track individual reels, cut tapes, trays, lots, MSL exposure, and split traceability."
        actions={
          <>
            <button type="button" className="rm-btn rm-btn-secondary" onClick={load}><RefreshCw className="w-4 h-4" /> Refresh</button>
            <PermissionGuard permission="reels.manage">
              <button type="button" className="rm-btn rm-btn-primary" onClick={() => setCreateOpen(true)}><Plus className="w-4 h-4" /> Receive Reel</button>
            </PermissionGuard>
          </>
        }
      />

      <Card>
        {loading ? <LoadingState /> : reels.length === 0 ? (
          <EmptyState title="No physical reels found" description="Create or receive a reel from Procurement to begin lot-level tracking." />
        ) : (
          <div className="overflow-x-auto">
            <table className="rm-table">
              <thead>
                <tr>
                  <th>Reel ID</th>
                  <th>Component / MPN</th>
                  <th>Form</th>
                  <th>Lot / MSL</th>
                  <th>Warehouse</th>
                  <th className="text-right">Current</th>
                  <th className="text-right">Available</th>
                  <th>Status</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {reels.map((r) => (
                  <tr key={r.id}>
                    <td className="font-mono font-semibold text-xs">{r.reelCode}</td>
                    <td>
                      <div className="font-medium">{r.componentName}</div>
                      <div className="text-xs font-mono" style={{ color: 'var(--rm-muted)' }}>{r.componentMpn}</div>
                    </td>
                    <td>{r.stockForm}</td>
                    <td className="text-xs">{r.lotNumber || '-'} • {r.mslLevel || '-'}</td>
                    <td>{r.warehouseName} {r.locationCode ? `(${r.locationCode})` : ''}</td>
                    <td className="text-right tabular-nums font-semibold">{r.currentQuantity.toLocaleString()}</td>
                    <td className="text-right tabular-nums">{r.availableQuantity.toLocaleString()}</td>
                    <td><Badge tone={r.status === 'Active' ? 'success' : r.status === 'Quarantine' ? 'danger' : 'warning'}>{r.status}</Badge></td>
                    <td>
                      <div className="flex items-center gap-1.5">
                        <PermissionGuard permission="reels.split">
                          <button type="button" className="rm-btn rm-btn-secondary !py-1 !px-2 text-xs" title="Split Reel" disabled={r.availableQuantity < 2} onClick={() => { setSplitTarget(r); setSplitQty(Math.floor(r.availableQuantity / 2)); }}>
                            <Scissors className="w-3.5 h-3.5" />
                          </button>
                        </PermissionGuard>
                        <button type="button" className="rm-btn rm-btn-secondary !py-1 !px-2 text-xs" title="ZPL Label" onClick={() => showZpl(r.id)}>
                          <Tag className="w-3.5 h-3.5" />
                        </button>
                        <PermissionGuard permission="reels.manage">
                          <button type="button" className="rm-btn rm-btn-secondary !py-1 !px-2 text-xs" title="Toggle Quarantine" onClick={() => toggleQuarantine(r)}>
                            <ShieldAlert className="w-3.5 h-3.5" />
                          </button>
                        </PermissionGuard>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>

      <Modal open={createOpen} title="Receive / Create Physical Reel" onClose={() => setCreateOpen(false)}>
        <form onSubmit={createReel} className="space-y-3">
          <div>
            <label className="block text-xs font-semibold mb-1">Component *</label>
            <select className="rm-input" value={componentId} onChange={(e) => setComponentId(Number(e.target.value))} required>
              {components.map((c) => <option key={c.id} value={c.id}>{c.manufacturerPartNumber} — {c.name}</option>)}
            </select>
          </div>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-semibold mb-1">Warehouse *</label>
              <select className="rm-input" value={warehouseId} onChange={(e) => setWarehouseId(Number(e.target.value))} required>
                {warehouses.map((w) => <option key={w.id} value={w.id}>{w.name}</option>)}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold mb-1">Stock Form</label>
              <select className="rm-input" value={stockForm} onChange={(e) => setStockForm(e.target.value)}>
                <option value="Reel">Reel</option><option value="CutTape">Cut Tape</option><option value="Tray">Tray</option>
                <option value="Tube">Tube</option><option value="Bag">Bag</option><option value="Box">Box</option><option value="Loose">Loose</option>
              </select>
            </div>
            <div><label className="block text-xs font-semibold mb-1">Initial Quantity *</label><input className="rm-input" type="number" min={1} value={initialQuantity} onChange={(e) => setInitialQuantity(Number(e.target.value))} required /></div>
            <div><label className="block text-xs font-semibold mb-1">Unit Cost (USD)</label><input className="rm-input" type="number" step="0.0001" min={0} value={unitCost} onChange={(e) => setUnitCost(Number(e.target.value))} /></div>
            <div><label className="block text-xs font-semibold mb-1">Lot Number</label><input className="rm-input" value={lotNumber} onChange={(e) => setLotNumber(e.target.value)} /></div>
            <div><label className="block text-xs font-semibold mb-1">MSL Level</label><input className="rm-input" value={mslLevel} onChange={(e) => setMslLevel(e.target.value)} /></div>
          </div>
          <div className="flex justify-end gap-2 pt-2">
            <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setCreateOpen(false)}>Cancel</button>
            <button type="submit" className="rm-btn rm-btn-primary">Create Reel</button>
          </div>
        </form>
      </Modal>

      <Modal open={!!splitTarget} title={`Split Reel ${splitTarget?.reelCode || ''}`} onClose={() => setSplitTarget(null)}>
        <form onSubmit={doSplit} className="space-y-3">
          <p className="text-sm" style={{ color: 'var(--rm-muted)' }}>
            Available on parent reel: <strong>{splitTarget?.availableQuantity}</strong> pcs. Splitting creates a traced child reel without increasing total inventory.
          </p>
          <div>
            <label className="block text-xs font-semibold mb-1">Quantity to Split into Child Reel</label>
            <input className="rm-input" type="number" min={1} max={(splitTarget?.availableQuantity || 2) - 1} value={splitQty} onChange={(e) => setSplitQty(Number(e.target.value))} required />
          </div>
          <div className="flex justify-end gap-2">
            <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setSplitTarget(null)}>Cancel</button>
            <button type="submit" className="rm-btn rm-btn-primary">Split Reel</button>
          </div>
        </form>
      </Modal>

      <Modal open={!!zplPreview} title="Zebra ZPL Thermal Label" onClose={() => setZplPreview(null)}>
        <pre className="p-3 rounded-lg text-xs overflow-x-auto font-mono" style={{ background: 'var(--rm-bg)', border: '1px solid var(--rm-line)' }}>{zplPreview}</pre>
      </Modal>
    </div>
  );
}
