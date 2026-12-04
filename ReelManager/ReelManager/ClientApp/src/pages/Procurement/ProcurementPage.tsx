import React, { useEffect, useState } from 'react';
import { Plus } from 'lucide-react';
import { api, ApiError } from '@/services/api';
import { useAppStore } from '@/stores/authStore';
import { Badge, Card, EmptyState, LoadingState, Modal, PageHeader } from '@/components/common/UI';

export default function ProcurementPage({ section }: { section: 'suppliers' | 'purchase-orders' }) {
  const { pushToast } = useAppStore();
  const [rows, setRows] = useState<any[]>([]);
  const [suppliers, setSuppliers] = useState<any[]>([]);
  const [components, setComponents] = useState<any[]>([]);
  const [loading, setLoading] = useState(true);
  const [open, setOpen] = useState(false);

  const [name, setName] = useState('');
  const [website, setWebsite] = useState('');
  const [email, setEmail] = useState('');
  const [supplierId, setSupplierId] = useState(0);
  const [componentId, setComponentId] = useState(0);
  const [warehouseId, setWarehouseId] = useState(0);
  const [qty, setQty] = useState(500);
  const [unitPrice, setUnitPrice] = useState(0.05);

  const load = async () => {
    setLoading(true);
    try {
      const [sups, comps, whs] = await Promise.all([
        api.get<any[]>('/api/suppliers'),
        api.get<{ items: any[] }>('/api/components?pageSize=200'),
        api.get<any[]>('/api/warehouses')
      ]);
      setSuppliers(sups);
      setComponents(comps.items);
      if (sups.length > 0 && supplierId === 0) setSupplierId(sups[0].id);
      if (comps.items.length > 0 && componentId === 0) setComponentId(comps.items[0].id);
      if (whs.length > 0 && warehouseId === 0) setWarehouseId(whs[0].id);

      setRows(section === 'suppliers' ? sups : await api.get<any[]>('/api/purchase-orders'));
    } finally { setLoading(false); }
  };

  useEffect(() => { load(); }, [section]);

  const onCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      if (section === 'suppliers') {
        await api.post('/api/suppliers', { name, website: website || null, contactEmail: email || null });
      } else {
        await api.post('/api/purchase-orders', {
          supplierId,
          warehouseId: warehouseId || null,
          currency: 'USD',
          items: [{ componentId, orderedQuantity: qty, unitPrice }]
        });
      }
      pushToast('success', 'Saved successfully.');
      setOpen(false); setName(''); setWebsite(''); setEmail('');
      load();
    } catch (err) {
      pushToast('error', err instanceof ApiError ? err.message : 'Save failed');
    }
  };

  return (
    <div className="space-y-6">
      <PageHeader
        title={section === 'suppliers' ? 'Suppliers' : 'Purchase Orders'}
        actions={<button type="button" className="rm-btn rm-btn-primary" onClick={() => setOpen(true)}><Plus className="w-4 h-4" /> Add New</button>}
      />
      <Card>
        {loading ? <LoadingState /> : rows.length === 0 ? <EmptyState title={`No ${section} found`} /> : (
          <div className="overflow-x-auto">
            <table className="rm-table">
              <thead><tr><th>Code / Order #</th><th>Name / Supplier</th><th>Contact / Total</th><th>Status</th></tr></thead>
              <tbody>
                {rows.map((r) => (
                  <tr key={r.id}>
                    <td className="font-mono text-xs font-semibold">{r.code || r.orderNumber}</td>
                    <td className="font-medium">{r.name || r.supplierName}</td>
                    <td className="text-xs tabular-nums">{r.contactEmail || r.website || `${r.currency} ${Number(r.totalAmount || 0).toFixed(2)} (${r.itemCount} items)`}</td>
                    <td><Badge tone="success">{r.status || (r.isActive ? 'Active' : 'Inactive')}</Badge></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>

      <Modal open={open} title={section === 'suppliers' ? 'Add Supplier' : 'Create Purchase Order'} onClose={() => setOpen(false)}>
        <form onSubmit={onCreate} className="space-y-3">
          {section === 'suppliers' ? (
            <>
              <div><label className="block text-xs font-semibold mb-1">Supplier Name *</label><input className="rm-input" value={name} onChange={(e) => setName(e.target.value)} required /></div>
              <div><label className="block text-xs font-semibold mb-1">Website</label><input className="rm-input" type="url" value={website} onChange={(e) => setWebsite(e.target.value)} /></div>
              <div><label className="block text-xs font-semibold mb-1">Contact Email</label><input className="rm-input" type="email" value={email} onChange={(e) => setEmail(e.target.value)} /></div>
            </>
          ) : (
            <>
              <div><label className="block text-xs font-semibold mb-1">Supplier *</label><select className="rm-input" value={supplierId} onChange={(e) => setSupplierId(Number(e.target.value))}>{suppliers.map((s) => <option key={s.id} value={s.id}>{s.name}</option>)}</select></div>
              <div><label className="block text-xs font-semibold mb-1">Component *</label><select className="rm-input" value={componentId} onChange={(e) => setComponentId(Number(e.target.value))}>{components.map((c) => <option key={c.id} value={c.id}>{c.manufacturerPartNumber} — {c.name}</option>)}</select></div>
              <div className="grid grid-cols-2 gap-3">
                <div><label className="block text-xs font-semibold mb-1">Quantity *</label><input className="rm-input" type="number" min={1} value={qty} onChange={(e) => setQty(Number(e.target.value))} required /></div>
                <div><label className="block text-xs font-semibold mb-1">Unit Price (USD)</label><input className="rm-input" type="number" step="0.0001" min={0} value={unitPrice} onChange={(e) => setUnitPrice(Number(e.target.value))} required /></div>
              </div>
            </>
          )}
          <div className="flex justify-end gap-2">
            <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setOpen(false)}>Cancel</button>
            <button type="submit" className="rm-btn rm-btn-primary">Save</button>
          </div>
        </form>
      </Modal>
    </div>
  );
}
