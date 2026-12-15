import { useState, type FormEvent } from 'react'
import { Button } from '../components/Button'
import { TextField } from '../components/Field'
import { fieldError, generalError } from '../lib/messages'
import { PurchasingTabs } from '../purchasing/PurchasingTabs'
import { useSaveSupplier, useSetActive, useSuppliers } from './api'
import type { Supplier } from './types'

export function SuppliersPage() {
  const suppliers = useSuppliers()
  const setActive = useSetActive('suppliers')
  const [editing, setEditing] = useState<Supplier | 'new' | null>(null)

  return (
    <div>
      <PurchasingTabs />

      <Button onClick={() => setEditing(editing === 'new' ? null : 'new')} variant={editing === 'new' ? 'ghost' : 'primary'}>
        {editing === 'new' ? 'Cerrar' : '+ Nuevo proveedor'}
      </Button>

      {editing && (
        <section className="mt-4 rounded-2xl border border-cream-200 bg-white p-5">
          <h2 className="mb-4 text-lg font-semibold text-coffee-800">
            {editing === 'new' ? 'Nuevo proveedor' : `Editar ${editing.name}`}
          </h2>
          <SupplierForm key={editing === 'new' ? 'new' : editing.id} supplier={editing === 'new' ? undefined : editing}
            onDone={() => setEditing(null)} />
        </section>
      )}

      <section className="mt-4 overflow-hidden rounded-2xl border border-cream-200 bg-white">
        {suppliers.isPending && <p className="p-4 text-coffee-600">Cargando…</p>}
        {suppliers.isError && <p className="p-4 text-red-800">No se pudo cargar la lista.</p>}
        {suppliers.data?.length === 0 && <p className="p-4 text-coffee-600">Aún no hay proveedores.</p>}
        <ul className="divide-y divide-cream-200">
          {suppliers.data?.map((s) => (
            <li key={s.id} className={`flex items-center justify-between gap-4 px-4 py-3 ${s.isActive ? '' : 'opacity-60'}`}>
              <div className="min-w-0">
                <p className="truncate font-medium text-ink">
                  {s.name}
                  {!s.isActive && <span className="ml-2 text-sm font-normal text-coffee-500">(inactivo)</span>}
                </p>
                <p className="truncate text-sm text-coffee-600">{[s.phone, s.notes].filter(Boolean).join(' · ') || '—'}</p>
              </div>
              <div className="flex shrink-0 gap-3 text-sm">
                <button className="text-coffee-700 underline-offset-4 hover:underline" onClick={() => setEditing(s)}>Editar</button>
                <button className="text-coffee-700 underline-offset-4 hover:underline"
                  onClick={() => setActive.mutate({ id: s.id, isActive: !s.isActive })}>
                  {s.isActive ? 'Desactivar' : 'Activar'}
                </button>
              </div>
            </li>
          ))}
        </ul>
      </section>
    </div>
  )
}

function SupplierForm({ supplier, onDone }: { supplier?: Supplier; onDone: () => void }) {
  const save = useSaveSupplier()
  const [form, setForm] = useState({ name: supplier?.name ?? '', phone: supplier?.phone ?? '', notes: supplier?.notes ?? '' })

  const onSubmit = (event: FormEvent) => {
    event.preventDefault()
    save.mutate({ id: supplier?.id, ...form }, { onSuccess: onDone })
  }

  return (
    <form onSubmit={onSubmit} className="grid gap-4 sm:grid-cols-2">
      <TextField id="supplier-name" label="Nombre" value={form.name} required maxLength={100} error={fieldError(save.error, 'name')}
        onChange={(e) => setForm({ ...form, name: e.target.value })} />
      <TextField id="supplier-phone" label="Teléfono (opcional)" type="tel" inputMode="tel" maxLength={30} pattern="[0-9 +()-]*" value={form.phone}
        error={fieldError(save.error, 'phone')} onChange={(e) => setForm({ ...form, phone: e.target.value })} />
      <div className="sm:col-span-2">
        <TextField id="supplier-notes" label="Notas (opcional)" value={form.notes} maxLength={500} error={fieldError(save.error, 'notes')}
          onChange={(e) => setForm({ ...form, notes: e.target.value })} />
      </div>
      {generalError(save.error) && (
        <p role="alert" className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-800 sm:col-span-2">{generalError(save.error)}</p>
      )}
      <div className="sm:col-span-2">
        <Button type="submit" disabled={save.isPending}>{save.isPending ? 'Guardando…' : 'Guardar'}</Button>
      </div>
    </form>
  )
}
