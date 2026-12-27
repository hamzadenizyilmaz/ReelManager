import React, { useState } from 'react';
import { faPlus } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { api } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { useT } from '@/locales/i18n';
import { Card } from '@/components/common/Card';
import { PageHeader } from '@/components/common/PageHeader';
import { FormDialog, type Field, type Values } from '@/components/dialogs/FormDialog';
import { Action, DataTable, type Column } from './DataTable';

/** List, create, edit and delete for one simple record type. Columns and fields that refer to other rows receive the list on the screen, so they are never older than it. */
export function CrudPage<T extends { id: number }>({ title, subtitle, path, columns, fields, permission, defaults, toForm, toPayload, canDelete, actions, extra, name }: {
  title: string; subtitle?: string; path: string; columns: Column<T>[] | ((rows: T[]) => Column<T>[]); fields: (row: T | null, rows: T[]) => Field[]; permission: string; defaults?: Values;
  toForm?: (row: T) => Values; toPayload?: (values: Values, row: T | null) => Values; canDelete?: (row: T) => boolean; actions?: (row: T, reload: () => void) => React.ReactNode;
  extra?: (reload: () => void) => React.ReactNode; name: (row: T) => string;
}) {
  const t = useT();
  const { can, pushToast } = useAppStore();
  const list = useLoad<T[]>(path);
  const [editing, setEditing] = useState<T | 'new' | null>(null);
  const [removing, setRemoving] = useState<T | null>(null);
  const allowed = can(permission), rows = list.data ?? [];
  const row = editing === 'new' ? null : editing;
  return <div className="space-y-6">
    <PageHeader title={title} subtitle={subtitle} actions={<>{extra?.(list.reload)}{allowed && <button type="button" className="rm-btn rm-btn-primary" onClick={() => setEditing('new')}><Icon icon={faPlus} /> {t('Add')}</button>}</>} />
    <Card><DataTable caption={title} rows={list.data} loading={list.loading} error={list.error} retry={list.reload} columns={typeof columns === 'function' ? columns(rows) : columns} rowKey={r => r.id}
      actions={allowed || actions ? r => <>
        {actions?.(r, list.reload)}
        {allowed && <Action onClick={() => setEditing(r)}>{t('Edit')}</Action>}
        {allowed && canDelete?.(r) && <Action danger onClick={() => setRemoving(r)}>{t('Delete')}</Action>}
      </> : undefined} /></Card>
    <FormDialog open={editing !== null} title={row ? t('Edit {{name}}', { name: name(row) }) : t('Add') + ' · ' + title} fields={fields(row, rows)} submit={t('Save')}
      initial={row ? (toForm ? toForm(row) : row) : defaults} onClose={() => setEditing(null)}
      onSubmit={async values => {
        const body = toPayload ? toPayload(values, row) : values;
        if (row) await api.put(`${path.split('?')[0]}/${row.id}`, body); else await api.post(path.split('?')[0], body);
        pushToast('success', t('Saved.')); await list.reload();
      }} />
    <FormDialog open={removing !== null} title={t('Delete {{name}}?', { name: removing ? name(removing) : '' })} submit={t('Delete')} danger onClose={() => setRemoving(null)}
      onSubmit={async () => { await api.delete(`${path.split('?')[0]}/${removing!.id}`); pushToast('success', t('Deleted.')); await list.reload(); }}>
      <p>{t('This cannot be undone. Records that are in use are kept.')}</p>
    </FormDialog>
  </div>;
}
