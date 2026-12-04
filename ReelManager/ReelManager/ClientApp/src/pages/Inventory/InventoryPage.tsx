import React, { useEffect, useState } from 'react';
import { Plus, ArrowDownToLine, ArrowUpFromLine } from 'lucide-react';
import { api, ApiError } from '@/services/api';
import { useAppStore } from '@/stores/authStore';
import { Badge, Card, EmptyState, LoadingState, Modal, PageHeader, PermissionGuard } from '@/components/common/UI';

export function InventoryOverviewPage({ lowStockOnly = false }: { lowStockOnly?: boolean }) {
  const { pushToast } = useAppStore();
  const [rows, setRows] = useState<any[]>([]);
  const [warehouses, setWarehouses] = useState<{ id: number; name: string }[]>([]);
  const [loading, setLoading] = useState(true);
  const [opModal, setOpModal] = useState<'in' | 'out' | null>(null);
  const [selectedCompId, setSelectedCompId] = useState<number>(0);
  const [warehouseId, setWarehouseId] = useState<number>(0);
  const [quantity, setQuantity] = useState(50);
  const [reason, setReason] = useState('');

  const load = async () => {
    setLoading(true);
    try {
      const [summary, whs] = await Promise.all([
        api.get<any[]>('/api/inventory/summary'),
        api.get<{ id: number; name: string }[]>('/api/warehouses')
      ]);
      const filtered = lowStockOnly ? summary.filter((x) => x.minimumStock > 0 && x.availableQuantity <= x.minimumStock) : summary;
      setRows(filtered);
      setWarehouses(whs);
      if (whs.length > 0 && warehouseId === 0) setWarehouseId(whs[0].id);
      if (summary.length > 0 && selectedCompId === 0) setSelectedCompId(summary[0].componentId);
    } finally { setLoading(false); }
  };

  useEffect(() => { load(); }, [lowStockOnly]);

  const executeOp = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!opModal) return;
    try {
      await api.post(`/api/stock/${opModal}`, {
        componentId: selectedCompId,
        warehouseId,
        quantity,
        reason: reason || (opModal === 'in' ? 'Manual Stock In' : 'Manual Stock Out'),
        idempotencyKey: `ui-${Date.now()}-${Math.random().toString(36).slice(2)}`
      });
      pushToast('success', `Stock ${opModal.toUpperCase()} completed.`);
      setOpModal(null); setReason('');
      load();
    } catch (err) {
      pushToast('error', err instanceof ApiError ? err.message : 'Stock operation failed');
    }
  };

  return (
    <div className="space-y-6">
      <PageHeader
        title={lowStockOnly ? 'Low Stock Alerts' : 'Inventory Stock Overview'}
        subtitle="Real-time aggregated balances across all warehouses and physical reels."
        actions={
          <PermissionGuard permission="inventory.operate">
            <button type="button" className="rm-btn rm-btn-primary" onClick={() => setOpModal('in')}><ArrowDownToLine className="w-4 h-4" /> Stock In</button>
            <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setOpModal('out')}><ArrowUpFromLine className="w-4 h-4" /> Stock Out</button>
          </PermissionGuard>
        }
      />
      <Card>
        {loading ? <LoadingState /> : rows.length === 0 ? <EmptyState title="No inventory items found" /> : (
          <div className="overflow-x-auto">
            <table className="rm-table">
              <thead><tr><th>SKU</th><th>MPN</th><th>Component</th><th className="text-right">Total</th><th className="text-right">Available</th><th className="text-right">Reserved</th><th className="text-right">Min Stock</th><th className="text-right">Reels</th></tr></thead>
              <tbody>
                {rows.map((r) => (
                  <tr key={r.componentId}>
                    <td className="font-mono text-xs">{r.sku}</td>
                    <td className="font-mono text-xs font-semibold">{r.manufacturerPartNumber}</td>
                    <td className="font-medium">{r.name}</td>
                    <td className="text-right tabular-nums">{r.totalQuantity}</td>
                    <td className="text-right tabular-nums font-semibold">{r.availableQuantity}</td>
                    <td className="text-right tabular-nums">{r.reservedQuantity}</td>
                    <td className="text-right tabular-nums">{r.minimumStock}</td>
                    <td className="text-right tabular-nums">{r.reelCount}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>

      <Modal open={!!opModal} title={opModal === 'in' ? 'Stock In (Transactional)' : 'Stock Out (FEFO Transactional)'} onClose={() => setOpModal(null)}>
        <form onSubmit={executeOp} className="space-y-3">
          <div>
            <label className="block text-xs font-semibold mb-1">Component</label>
            <select className="rm-input" value={selectedCompId} onChange={(e) => setSelectedCompId(Number(e.target.value))}>
              {rows.map((r) => <option key={r.componentId} value={r.componentId}>{r.manufacturerPartNumber} — {r.name}</option>)}
            </select>
          </div>
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-semibold mb-1">Warehouse</label>
              <select className="rm-input" value={warehouseId} onChange={(e) => setWarehouseId(Number(e.target.value))}>
                {warehouses.map((w) => <option key={w.id} value={w.id}>{w.name}</option>)}
              </select>
            </div>
            <div><label className="block text-xs font-semibold mb-1">Quantity</label><input className="rm-input" type="number" min={1} value={quantity} onChange={(e) => setQuantity(Number(e.target.value))} required /></div>
          </div>
          <div><label className="block text-xs font-semibold mb-1">Reason</label><input className="rm-input" value={reason} onChange={(e) => setReason(e.target.value)} placeholder="e.g. Lab replenishment / Prototype build" /></div>
          <div className="flex justify-end gap-2 pt-2">
            <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setOpModal(null)}>Cancel</button>
            <button type="submit" className="rm-btn rm-btn-primary">Confirm</button>
          </div>
        </form>
      </Modal>
    </div>
  );
}

export function WarehousesAndLocationsPage({ mode }: { mode: 'warehouses' | 'locations' | 'movements' | 'reservations' | 'counts' }) {
  const { pushToast } = useAppStore();
  const [rows, setRows] = useState<any[]>([]);
  const [warehouses, setWarehouses] = useState<{ id: number; name: string }[]>([]);
  const [loading, setLoading] = useState(true);
  const [open, setOpen] = useState(false);
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [whId, setWhId] = useState<number>(1);

  const load = async () => {
    setLoading(true);
    try {
      const whs = await api.get<{ id: number; name: string }[]>('/api/warehouses');
      setWarehouses(whs);
      if (whs.length > 0) setWhId(whs[0].id);

      const url = mode === 'warehouses' ? '/api/warehouses'
        : mode === 'locations' ? '/api/locations'
        : mode === 'movements' ? '/api/stock/movements'
        : mode === 'reservations' ? '/api/stock/reservations'
        : '/api/stock/counts';
      setRows(await api.get<any[]>(url));
    } finally { setLoading(false); }
  };

  useEffect(() => { load(); }, [mode]);

  const onCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      if (mode === 'warehouses') await api.post('/api/warehouses', { code, name });
      else if (mode === 'locations') await api.post('/api/locations', { warehouseId: whId, code, name });
      else if (mode === 'counts') await api.post('/api/stock/counts', { warehouseId: whId, notes: name });
      pushToast('success', 'Saved successfully.');
      setOpen(false); setCode(''); setName('');
      load();
    } catch (err) {
      pushToast('error', err instanceof ApiError ? err.message : 'Operation failed');
    }
  };

  const releaseRes = async (id: number) => {
    await api.post(`/api/stock/reservations/${id}/release`);
    pushToast('success', 'Reservation released.');
    load();
  };

  return (
    <div className="space-y-6">
      <PageHeader
        title={mode === 'warehouses' ? 'Warehouses' : mode === 'locations' ? 'Storage Locations' : mode === 'movements' ? 'Stock Movements Ledger' : mode === 'reservations' ? 'Stock Reservations' : 'Physical Stock Counts'}
        actions={
          (mode === 'warehouses' || mode === 'locations' || mode === 'counts') && (
            <button type="button" className="rm-btn rm-btn-primary" onClick={() => setOpen(true)}><Plus className="w-4 h-4" /> Create New</button>
          )
        }
      />
      <Card>
        {loading ? <LoadingState /> : rows.length === 0 ? <EmptyState title="No records found" /> : (
          <div className="overflow-x-auto">
            <table className="rm-table">
              <thead>
                <tr>
                  <th>Code / Ref</th>
                  <th>Details</th>
                  <th>Warehouse / Status</th>
                  <th>Meta</th>
                  {mode === 'reservations' && <th>Actions</th>}
                </tr>
              </thead>
              <tbody>
                {rows.map((r) => (
                  <tr key={r.id}>
                    <td className="font-mono text-xs font-semibold">{r.code || r.movementNumber || r.reservationCode || r.countNumber}</td>
                    <td className="font-medium">{r.name || r.componentName || r.notes || '-'}</td>
                    <td><Badge tone="success">{r.warehouseName || r.status || (r.isDefault ? 'Default' : 'Active')}</Badge></td>
                    <td className="text-xs tabular-nums">{r.quantity !== undefined ? `Qty: ${r.quantity}` : r.locationCount !== undefined ? `${r.locationCount} locations, ${r.reelCount} reels` : r.itemCount !== undefined ? `${r.itemCount} items` : r.locationType || ''}</td>
                    {mode === 'reservations' && (
                      <td>
                        {r.status === 'Active' && (
                          <button type="button" className="rm-btn rm-btn-secondary !py-1 !px-2 text-xs" onClick={() => releaseRes(r.id)}>Release</button>
                        )}
                      </td>
                    )}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>
      <Modal open={open} title={`Create ${mode}`} onClose={() => setOpen(false)}>
        <form onSubmit={onCreate} className="space-y-3">
          {(mode === 'locations' || mode === 'counts') && (
            <div>
              <label className="block text-xs font-semibold mb-1">Warehouse</label>
              <select className="rm-input" value={whId} onChange={(e) => setWhId(Number(e.target.value))}>
                {warehouses.map((w) => <option key={w.id} value={w.id}>{w.name}</option>)}
              </select>
            </div>
          )}
          {mode !== 'counts' && <div><label className="block text-xs font-semibold mb-1">Code *</label><input className="rm-input" value={code} onChange={(e) => setCode(e.target.value)} required /></div>}
          <div><label className="block text-xs font-semibold mb-1">{mode === 'counts' ? 'Notes' : 'Name *'}</label><input className="rm-input" value={name} onChange={(e) => setName(e.target.value)} required={mode !== 'counts'} /></div>
          <div className="flex justify-end gap-2">
            <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setOpen(false)}>Cancel</button>
            <button type="submit" className="rm-btn rm-btn-primary">Create</button>
          </div>
        </form>
      </Modal>
    </div>
  );
}
