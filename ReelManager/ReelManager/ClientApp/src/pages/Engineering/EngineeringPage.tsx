import React, { useEffect, useState } from 'react';
import { Plus, Calculator, CheckCircle2, XCircle } from 'lucide-react';
import { api, ApiError } from '@/services/api';
import { useAppStore } from '@/stores/authStore';
import { Badge, Card, EmptyState, LoadingState, Modal, PageHeader } from '@/components/common/UI';

export default function EngineeringPage({ section }: { section: 'projects' | 'bom' | 'production' }) {
  const { pushToast } = useAppStore();
  const [rows, setRows] = useState<any[]>([]);
  const [projects, setProjects] = useState<any[]>([]);
  const [boms, setBoms] = useState<any[]>([]);
  const [warehouses, setWarehouses] = useState<any[]>([]);
  const [loading, setLoading] = useState(true);
  const [open, setOpen] = useState(false);

  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [projectId, setProjectId] = useState<number>(0);
  const [bomId, setBomId] = useState<number>(0);
  const [warehouseId, setWarehouseId] = useState<number>(0);
  const [plannedQty, setPlannedQty] = useState(10);
  const [bomAnalysis, setBomAnalysis] = useState<any | null>(null);

  const load = async () => {
    setLoading(true);
    try {
      const [projs, bomList, whs] = await Promise.all([
        api.get<any[]>('/api/projects'),
        api.get<any[]>('/api/bom'),
        api.get<any[]>('/api/warehouses')
      ]);
      setProjects(projs);
      setBoms(bomList);
      setWarehouses(whs);
      if (projs.length > 0 && projectId === 0) setProjectId(projs[0].id);
      if (bomList.length > 0 && bomId === 0) setBomId(bomList[0].id);
      if (whs.length > 0 && warehouseId === 0) setWarehouseId(whs[0].id);

      if (section === 'projects') setRows(projs);
      else if (section === 'bom') setRows(bomList);
      else setRows(await api.get<any[]>('/api/production/orders'));
    } finally { setLoading(false); }
  };

  useEffect(() => { load(); }, [section]);

  const onCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      if (section === 'projects') await api.post('/api/projects', { code, name });
      else if (section === 'bom') await api.post('/api/bom', { projectId, name, initialRevisionCode: 'Rev 1.0', items: [] });
      else await api.post('/api/production/orders', { projectId, bomId, warehouseId, plannedQuantity: plannedQty });
      pushToast('success', 'Created successfully.');
      setOpen(false); setCode(''); setName('');
      load();
    } catch (err) {
      pushToast('error', err instanceof ApiError ? err.message : 'Creation failed');
    }
  };

  const checkBom = async (id: number) => {
    try {
      const data = await api.get<any>(`/api/bom/${id}/requirements?quantity=10`);
      setBomAnalysis(data);
    } catch (err) {
      pushToast('error', err instanceof ApiError ? err.message : 'Failed to calculate BOM requirements');
    }
  };

  const completeOrder = async (id: number, planned: number) => {
    try {
      await api.post(`/api/production/orders/${id}/complete`, { completedQuantity: planned, failedQuantity: 0 });
      pushToast('success', 'Production order completed and stock consumed.');
      load();
    } catch (err) {
      pushToast('error', err instanceof ApiError ? err.message : 'Completion failed');
    }
  };

  const cancelOrder = async (id: number) => {
    await api.post(`/api/production/orders/${id}/cancel`);
    pushToast('info', 'Production order cancelled.');
    load();
  };

  return (
    <div className="space-y-6">
      <PageHeader
        title={section === 'projects' ? 'Engineering Projects' : section === 'bom' ? 'BOM Management' : 'Production Orders'}
        actions={<button type="button" className="rm-btn rm-btn-primary" onClick={() => setOpen(true)}><Plus className="w-4 h-4" /> Create New</button>}
      />
      <Card>
        {loading ? <LoadingState /> : rows.length === 0 ? <EmptyState title={`No ${section} found`} /> : (
          <div className="overflow-x-auto">
            <table className="rm-table">
              <thead><tr><th>Code / Order #</th><th>Name / Project</th><th>Revision / Qty</th><th>Status</th><th>Actions</th></tr></thead>
              <tbody>
                {rows.map((r) => (
                  <tr key={r.id}>
                    <td className="font-mono text-xs font-semibold">{r.code || r.orderNumber || `BOM-${r.id}`}</td>
                    <td className="font-medium">{r.name || `${r.projectName} (${r.bomName})`}</td>
                    <td className="text-xs">{r.currentRevision || r.activeRevisionCode || `${r.plannedQuantity} pcs ($${Number(r.estimatedCost || 0).toFixed(2)})`}</td>
                    <td><Badge tone={r.status === 'Completed' || r.status === 'Active' ? 'success' : r.status === 'Cancelled' ? 'danger' : 'warning'}>{r.status || `${r.lineCount} lines`}</Badge></td>
                    <td>
                      {section === 'bom' && (
                        <button type="button" className="rm-btn rm-btn-secondary !py-1 !px-2 text-xs" onClick={() => checkBom(r.id)}>
                          <Calculator className="w-3.5 h-3.5" /> Check (10 boards)
                        </button>
                      )}
                      {section === 'production' && r.status === 'Planned' && (
                        <div className="flex gap-1.5">
                          <button type="button" className="rm-btn rm-btn-primary !py-1 !px-2 text-xs" onClick={() => completeOrder(r.id, r.plannedQuantity)}><CheckCircle2 className="w-3.5 h-3.5" /> Complete</button>
                          <button type="button" className="rm-btn rm-btn-secondary !py-1 !px-2 text-xs" onClick={() => cancelOrder(r.id)}><XCircle className="w-3.5 h-3.5" /> Cancel</button>
                        </div>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>

      <Modal open={open} title={`Create ${section}`} onClose={() => setOpen(false)}>
        <form onSubmit={onCreate} className="space-y-3">
          {section === 'projects' && <div><label className="block text-xs font-semibold mb-1">Project Code *</label><input className="rm-input" value={code} onChange={(e) => setCode(e.target.value)} required /></div>}
          {(section === 'bom' || section === 'production') && (
            <div>
              <label className="block text-xs font-semibold mb-1">Project *</label>
              <select className="rm-input" value={projectId} onChange={(e) => setProjectId(Number(e.target.value))}>
                {projects.map((p) => <option key={p.id} value={p.id}>{p.code} — {p.name}</option>)}
              </select>
            </div>
          )}
          {section !== 'production' && <div><label className="block text-xs font-semibold mb-1">Name *</label><input className="rm-input" value={name} onChange={(e) => setName(e.target.value)} required /></div>}
          {section === 'production' && (
            <>
              <div>
                <label className="block text-xs font-semibold mb-1">BOM *</label>
                <select className="rm-input" value={bomId} onChange={(e) => setBomId(Number(e.target.value))}>
                  {boms.map((b) => <option key={b.id} value={b.id}>{b.name} ({b.activeRevisionCode})</option>)}
                </select>
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-semibold mb-1">Warehouse *</label>
                  <select className="rm-input" value={warehouseId} onChange={(e) => setWarehouseId(Number(e.target.value))}>
                    {warehouses.map((w) => <option key={w.id} value={w.id}>{w.name}</option>)}
                  </select>
                </div>
                <div><label className="block text-xs font-semibold mb-1">Board Qty *</label><input className="rm-input" type="number" min={1} value={plannedQty} onChange={(e) => setPlannedQty(Number(e.target.value))} required /></div>
              </div>
            </>
          )}
          <div className="flex justify-end gap-2">
            <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setOpen(false)}>Cancel</button>
            <button type="submit" className="rm-btn rm-btn-primary">Create</button>
          </div>
        </form>
      </Modal>

      <Modal open={!!bomAnalysis} title={`BOM Analysis — ${bomAnalysis?.bomName || ''}`} onClose={() => setBomAnalysis(null)} maxWidth="max-w-3xl">
        {bomAnalysis && (
          <div className="space-y-3 text-sm">
            <div className="flex flex-wrap gap-4">
              <span><strong>Boards:</strong> {bomAnalysis.boardQuantity}</span>
              <span><strong>Estimated Cost:</strong> ${Number(bomAnalysis.estimatedTotalCost).toFixed(2)}</span>
              <Badge tone={bomAnalysis.canBuild ? 'success' : 'warning'}>{bomAnalysis.canBuild ? 'Ready to Build' : 'Shortages Detected'}</Badge>
            </div>
            <div className="overflow-x-auto">
              <table className="rm-table">
                <thead><tr><th>RefDes</th><th>Part</th><th className="text-right">Req</th><th className="text-right">Avail</th><th className="text-right">Missing</th><th>Status</th></tr></thead>
                <tbody>
                  {bomAnalysis.lines.map((l: any) => (
                    <tr key={l.id}>
                      <td className="font-mono text-xs">{l.referenceDesignators}</td>
                      <td>{l.componentName}</td>
                      <td className="text-right tabular-nums">{l.requiredQuantity}</td>
                      <td className="text-right tabular-nums">{l.availableQuantity}</td>
                      <td className="text-right tabular-nums">{l.missingQuantity}</td>
                      <td><Badge tone={l.status === 'Available' ? 'success' : 'danger'}>{l.status}</Badge></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}
      </Modal>
    </div>
  );
}
