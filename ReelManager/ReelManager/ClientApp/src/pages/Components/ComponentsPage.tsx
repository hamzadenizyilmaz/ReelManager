import React, { useEffect, useState } from 'react';
import { Plus, Download, Search, RefreshCw } from 'lucide-react';
import { api, ApiError } from '@/services/api';
import { useAppStore } from '@/stores/authStore';
import { Badge, Card, EmptyState, LoadingState, Modal, PageHeader, PermissionGuard } from '@/components/common/UI';

interface ComponentRow {
  id: number; sku: string; manufacturerPartNumber: string; name: string;
  categoryNameEn: string; manufacturerName?: string; packageName?: string;
  mountingType: string; minimumStock: number; unitCost: number; currency: string;
  totalQuantity: number; availableQuantity: number; reservedQuantity: number; activeReelCount: number;
  status: string;
}

export function ComponentsPage() {
  const { pushToast } = useAppStore();
  const [items, setItems] = useState<ComponentRow[]>([]);
  const [categories, setCategories] = useState<{ id: number; nameEn: string }[]>([]);
  const [manufacturers, setManufacturers] = useState<{ id: number; name: string }[]>([]);
  const [packages, setPackages] = useState<{ id: number; name: string }[]>([]);
  const [search, setSearch] = useState('');
  const [loading, setLoading] = useState(true);
  const [modalOpen, setModalOpen] = useState(false);

  const [mpn, setMpn] = useState('');
  const [name, setName] = useState('');
  const [categoryId, setCategoryId] = useState<number>(1);
  const [manufacturerId, setManufacturerId] = useState<string>('');
  const [packageId, setPackageId] = useState<string>('');
  const [mountingType, setMountingType] = useState('SMD');
  const [minimumStock, setMinimumStock] = useState(10);
  const [unitCost, setUnitCost] = useState(0.05);
  const [primaryValue, setPrimaryValue] = useState('');
  const [datasheetUrl, setDatasheetUrl] = useState('');

  const load = async () => {
    setLoading(true);
    try {
      const [paged, cats, mfrs, pkgs] = await Promise.all([
        api.get<{ items: ComponentRow[] }>(`/api/components?search=${encodeURIComponent(search)}&pageSize=100`),
        api.get<{ id: number; nameEn: string }[]>('/api/categories'),
        api.get<{ id: number; name: string }[]>('/api/manufacturers'),
        api.get<{ id: number; name: string }[]>('/api/packages')
      ]);
      setItems(paged.items);
      setCategories(cats);
      setManufacturers(mfrs);
      setPackages(pkgs);
      if (cats.length > 0 && categoryId === 1) setCategoryId(cats[0].id);
    } catch (e) {
      pushToast('error', e instanceof ApiError ? e.message : 'Failed to load components');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => { load(); }, []);

  const createComponent = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      await api.post('/api/components', {
        manufacturerPartNumber: mpn,
        name,
        categoryId,
        manufacturerId: manufacturerId ? Number(manufacturerId) : null,
        packageId: packageId ? Number(packageId) : null,
        mountingType,
        minimumStock,
        unitCost,
        currency: 'USD',
        primaryValue: primaryValue || null,
        datasheetUrl: datasheetUrl || null
      });
      pushToast('success', 'Component created.');
      setModalOpen(false);
      setMpn(''); setName(''); setPrimaryValue(''); setDatasheetUrl('');
      load();
    } catch (err) {
      pushToast('error', err instanceof ApiError ? err.message : 'Failed to create component');
    }
  };

  return (
    <div className="space-y-6">
      <PageHeader
        title="Component Master Data"
        subtitle="Manage electronic part specifications, categories, packages, and live aggregated stock."
        actions={
          <>
            <a href="/api/export/components?format=csv" className="rm-btn rm-btn-secondary"><Download className="w-4 h-4" /> CSV</a>
            <a href="/api/export/components?format=xlsx" className="rm-btn rm-btn-secondary"><Download className="w-4 h-4" /> Excel</a>
            <PermissionGuard permission="components.manage">
              <button type="button" className="rm-btn rm-btn-primary" onClick={() => setModalOpen(true)}>
                <Plus className="w-4 h-4" /> Add Component
              </button>
            </PermissionGuard>
          </>
        }
      />

      <Card>
        <div className="flex flex-wrap gap-2 mb-4">
          <div className="relative flex-1 min-w-[220px]">
            <Search className="w-4 h-4 absolute left-3 top-1/2 -translate-y-1/2" style={{ color: 'var(--rm-muted)' }} />
            <input className="rm-input !pl-9" placeholder="Search by MPN, SKU, Name, Barcode..." value={search} onChange={(e) => setSearch(e.target.value)} onKeyDown={(e) => e.key === 'Enter' && load()} />
          </div>
          <button type="button" className="rm-btn rm-btn-secondary" onClick={load}><RefreshCw className="w-4 h-4" /> Search</button>
        </div>

        {loading ? <LoadingState /> : items.length === 0 ? (
          <EmptyState title="No components found" description="Add your first electronic component to start tracking physical reels and BOMs." />
        ) : (
          <div className="overflow-x-auto">
            <table className="rm-table">
              <thead>
                <tr>
                  <th>SKU</th>
                  <th>MPN</th>
                  <th>Name</th>
                  <th>Category</th>
                  <th>Package</th>
                  <th className="text-right">Available</th>
                  <th className="text-right">Reels</th>
                  <th className="text-right">Unit Cost</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                {items.map((c) => (
                  <tr key={c.id}>
                    <td className="font-mono text-xs">{c.sku}</td>
                    <td className="font-mono font-semibold text-xs">{c.manufacturerPartNumber}</td>
                    <td className="font-medium">{c.name}</td>
                    <td>{c.categoryNameEn}</td>
                    <td>{c.packageName || c.mountingType}</td>
                    <td className="text-right font-semibold tabular-nums">
                      {c.availableQuantity.toLocaleString()}
                      {c.minimumStock > 0 && c.availableQuantity <= c.minimumStock && (
                        <span className="ml-1.5"><Badge tone="warning">Low</Badge></span>
                      )}
                    </td>
                    <td className="text-right tabular-nums">{c.activeReelCount}</td>
                    <td className="text-right tabular-nums">{c.currency} {c.unitCost.toFixed(4)}</td>
                    <td><Badge tone="success">{c.status}</Badge></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>

      <Modal open={modalOpen} title="Add Electronic Component" onClose={() => setModalOpen(false)}>
        <form onSubmit={createComponent} className="space-y-3">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div><label className="block text-xs font-semibold mb-1">Manufacturer Part Number (MPN) *</label><input className="rm-input" value={mpn} onChange={(e) => setMpn(e.target.value)} required /></div>
            <div><label className="block text-xs font-semibold mb-1">Component Name *</label><input className="rm-input" value={name} onChange={(e) => setName(e.target.value)} required /></div>
            <div>
              <label className="block text-xs font-semibold mb-1">Category *</label>
              <select className="rm-input" value={categoryId} onChange={(e) => setCategoryId(Number(e.target.value))}>
                {categories.map((c) => <option key={c.id} value={c.id}>{c.nameEn}</option>)}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold mb-1">Manufacturer</label>
              <select className="rm-input" value={manufacturerId} onChange={(e) => setManufacturerId(e.target.value)}>
                <option value="">-- Optional --</option>
                {manufacturers.map((m) => <option key={m.id} value={m.id}>{m.name}</option>)}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold mb-1">Package / Footprint</label>
              <select className="rm-input" value={packageId} onChange={(e) => setPackageId(e.target.value)}>
                <option value="">-- Optional --</option>
                {packages.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold mb-1">Mounting Type</label>
              <select className="rm-input" value={mountingType} onChange={(e) => setMountingType(e.target.value)}>
                <option value="SMD">SMD</option>
                <option value="THT">THT</option>
                <option value="Mechanical">Mechanical</option>
              </select>
            </div>
            <div><label className="block text-xs font-semibold mb-1">Primary Value (e.g. 10kΩ, 100nF)</label><input className="rm-input" value={primaryValue} onChange={(e) => setPrimaryValue(e.target.value)} /></div>
            <div><label className="block text-xs font-semibold mb-1">Minimum Stock Alert</label><input className="rm-input" type="number" min={0} value={minimumStock} onChange={(e) => setMinimumStock(Number(e.target.value))} /></div>
            <div><label className="block text-xs font-semibold mb-1">Unit Cost (USD)</label><input className="rm-input" type="number" step="0.0001" min={0} value={unitCost} onChange={(e) => setUnitCost(Number(e.target.value))} /></div>
            <div><label className="block text-xs font-semibold mb-1">Datasheet URL</label><input className="rm-input" type="url" value={datasheetUrl} onChange={(e) => setDatasheetUrl(e.target.value)} /></div>
          </div>
          <div className="flex justify-end gap-2 pt-3">
            <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setModalOpen(false)}>Cancel</button>
            <button type="submit" className="rm-btn rm-btn-primary">Create Component</button>
          </div>
        </form>
      </Modal>
    </div>
  );
}

export function MasterDataPage({ kind }: { kind: 'categories' | 'manufacturers' | 'packages' }) {
  const { pushToast } = useAppStore();
  const [rows, setRows] = useState<any[]>([]);
  const [loading, setLoading] = useState(true);
  const [open, setOpen] = useState(false);
  const [name, setName] = useState('');
  const [nameTr, setNameTr] = useState('');
  const [extra, setExtra] = useState('');

  const endpoint = `/api/${kind}`;
  const load = async () => {
    setLoading(true);
    try { setRows(await api.get<any[]>(endpoint)); } finally { setLoading(false); }
  };
  useEffect(() => { load(); }, [kind]);

  const onCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      const payload = kind === 'categories'
        ? { nameEn: name, nameTr: nameTr || name }
        : kind === 'manufacturers'
        ? { name, website: extra || null }
        : { name, footprint: extra || name, mountingType: 'SMD' };
      await api.post(endpoint, payload);
      pushToast('success', 'Created successfully.');
      setOpen(false); setName(''); setNameTr(''); setExtra('');
      load();
    } catch (err) {
      pushToast('error', err instanceof ApiError ? err.message : 'Save failed');
    }
  };

  return (
    <div className="space-y-6">
      <PageHeader
        title={kind === 'categories' ? 'Categories' : kind === 'manufacturers' ? 'Manufacturers' : 'Packages & Footprints'}
        actions={
          <PermissionGuard permission="components.manage">
            <button type="button" className="rm-btn rm-btn-primary" onClick={() => setOpen(true)}><Plus className="w-4 h-4" /> Add New</button>
          </PermissionGuard>
        }
      />
      <Card>
        {loading ? <LoadingState /> : (
          <div className="overflow-x-auto">
            <table className="rm-table">
              <thead>
                <tr>
                  <th>ID</th>
                  <th>Name</th>
                  <th>{kind === 'categories' ? 'Turkish Name' : kind === 'manufacturers' ? 'Website' : 'Footprint / Type'}</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((r) => (
                  <tr key={r.id}>
                    <td className="font-mono text-xs">{r.id}</td>
                    <td className="font-medium">{r.nameEn || r.name}</td>
                    <td>{r.nameTr || r.website || `${r.footprint || ''} (${r.mountingType || ''})`}</td>
                    <td><Badge tone={r.isActive ? 'success' : 'neutral'}>{r.isActive ? 'Active' : 'Inactive'}</Badge></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>
      <Modal open={open} title={`Add ${kind}`} onClose={() => setOpen(false)}>
        <form onSubmit={onCreate} className="space-y-3">
          <div><label className="block text-xs font-semibold mb-1">Name *</label><input className="rm-input" value={name} onChange={(e) => setName(e.target.value)} required /></div>
          {kind === 'categories' && <div><label className="block text-xs font-semibold mb-1">Turkish Name</label><input className="rm-input" value={nameTr} onChange={(e) => setNameTr(e.target.value)} /></div>}
          {kind !== 'categories' && <div><label className="block text-xs font-semibold mb-1">{kind === 'manufacturers' ? 'Website' : 'Footprint'}</label><input className="rm-input" value={extra} onChange={(e) => setExtra(e.target.value)} /></div>}
          <div className="flex justify-end gap-2 pt-2">
            <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setOpen(false)}>Cancel</button>
            <button type="submit" className="rm-btn rm-btn-primary">Save</button>
          </div>
        </form>
      </Modal>
    </div>
  );
}
