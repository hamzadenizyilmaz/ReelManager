import React, { useEffect, useState } from 'react';
import { Search, Download, ScanBarcode, Tag } from 'lucide-react';
import { api, ApiError } from '@/services/api';
import { useAppStore } from '@/stores/authStore';
import { Badge, Card, EmptyState, PageHeader } from '@/components/common/UI';

export default function ToolsPage({ section }: { section: 'finder' | 'scanner' | 'labels' | 'reports' | 'integrations' }) {
  const { pushToast } = useAppStore();
  const [query, setQuery] = useState('');
  const [result, setResult] = useState<any | null>(null);
  const [templates, setTemplates] = useState<any[]>([]);
  const [providers, setProviders] = useState<any[]>([]);
  const [reportType, setReportType] = useState('valuation');

  useEffect(() => {
    setResult(null);
    if (section === 'labels') api.get<any[]>('/api/labels/templates').then(setTemplates).catch(() => {});
    if (section === 'integrations') api.get<any[]>('/api/integrations').then(setProviders).catch(() => {});
    if (section === 'reports') api.get<any>(`/api/reports/${reportType}`).then(setResult).catch(() => {});
  }, [section, reportType]);

  const runSearch = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      if (section === 'finder') setResult(await api.get<any>(`/api/component-search?q=${encodeURIComponent(query)}`));
      else if (section === 'scanner') setResult(await api.get<any>(`/api/barcode/lookup?code=${encodeURIComponent(query)}`));
    } catch (err) {
      pushToast('error', err instanceof ApiError ? err.message : 'Lookup failed');
    }
  };

  return (
    <div className="space-y-6">
      <PageHeader
        title={
          section === 'finder' ? 'Component Finder'
          : section === 'scanner' ? 'Barcode & QR Scanner'
          : section === 'labels' ? 'Label Studio'
          : section === 'reports' ? 'Reports & Export Center'
          : 'External Integrations'
        }
        actions={section === 'reports' && (
          <>
            <a href="/api/export/components?format=csv" className="rm-btn rm-btn-secondary"><Download className="w-4 h-4" /> CSV</a>
            <a href="/api/export/components?format=xlsx" className="rm-btn rm-btn-secondary"><Download className="w-4 h-4" /> XLSX</a>
            <a href="/api/export/components?format=json" className="rm-btn rm-btn-secondary"><Download className="w-4 h-4" /> JSON</a>
          </>
        )}
      />

      {(section === 'finder' || section === 'scanner') && (
        <Card title={section === 'finder' ? 'Search Local & Configured Providers' : 'Scan USB/Keyboard Wedge Barcode or QR Code'}>
          <form onSubmit={runSearch} className="flex gap-2 mb-4">
            <input
              className="rm-input flex-1"
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              placeholder={section === 'finder' ? 'Enter MPN (e.g. STM32F405RGT6, RC0603FR-0710KL)...' : 'Scan or type Reel ID, SKU, Barcode, or Location Code...'}
              required
            />
            <button type="submit" className="rm-btn rm-btn-primary">
              {section === 'finder' ? <Search className="w-4 h-4" /> : <ScanBarcode className="w-4 h-4" />} Lookup
            </button>
          </form>
          {result && (
            <pre className="p-4 rounded-lg text-xs overflow-x-auto font-mono" style={{ background: 'var(--rm-bg)', border: '1px solid var(--rm-line)' }}>
              {JSON.stringify(result, null, 2)}
            </pre>
          )}
        </Card>
      )}

      {section === 'labels' && (
        <Card title="Thermal & Zebra ZPL Label Templates">
          <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
            {templates.map((t) => (
              <div key={t.id} className="p-4 rounded-xl border space-y-2" style={{ borderColor: 'var(--rm-line)', background: 'var(--rm-bg)' }}>
                <div className="flex items-center justify-between">
                  <span className="font-semibold text-sm flex items-center gap-1.5"><Tag className="w-4 h-4" /> {t.name}</span>
                  <Badge tone="success">{t.targetType}</Badge>
                </div>
                <div className="text-xs" style={{ color: 'var(--rm-muted)' }}>{t.widthMm}mm × {t.heightMm}mm • {t.dpi} DPI</div>
                <pre className="p-2 rounded text-[11px] overflow-x-auto font-mono" style={{ background: 'var(--rm-surface)' }}>{t.zplTemplate}</pre>
              </div>
            ))}
          </div>
        </Card>
      )}

      {section === 'reports' && (
        <Card
          title="Enterprise Reports"
          actions={
            <select className="rm-input !w-auto text-sm" value={reportType} onChange={(e) => setReportType(e.target.value)}>
              <option value="valuation">Inventory Valuation by Warehouse</option>
              <option value="summary">Component Stock Summary</option>
              <option value="low-stock">Low Stock Report</option>
              <option value="expiring">Expiring Reels Report</option>
            </select>
          }
        >
          {!result?.rows || result.rows.length === 0 ? <EmptyState title="No report rows" /> : (
            <pre className="p-4 rounded-lg text-xs overflow-x-auto font-mono" style={{ background: 'var(--rm-bg)', border: '1px solid var(--rm-line)' }}>
              {JSON.stringify(result.rows, null, 2)}
            </pre>
          )}
        </Card>
      )}

      {section === 'integrations' && (
        <Card title="Component Data Providers" subtitle="Provider API secrets are stored exclusively on the server.">
          <div className="overflow-x-auto">
            <table className="rm-table">
              <thead><tr><th>Code</th><th>Provider</th><th>Endpoint</th><th>Priority</th><th>Rate Limit</th><th>Status</th></tr></thead>
              <tbody>
                {providers.map((p) => (
                  <tr key={p.id}>
                    <td className="font-mono text-xs font-semibold">{p.code}</td>
                    <td className="font-medium">{p.name}</td>
                    <td className="text-xs font-mono">{p.baseUrl || 'Internal DB'}</td>
                    <td className="tabular-nums">{p.priority}</td>
                    <td className="tabular-nums">{p.rateLimitPerMinute}/min</td>
                    <td><Badge tone={p.isEnabled ? 'success' : 'neutral'}>{p.isEnabled ? 'Enabled' : 'Disabled'}</Badge></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Card>
      )}
    </div>
  );
}
