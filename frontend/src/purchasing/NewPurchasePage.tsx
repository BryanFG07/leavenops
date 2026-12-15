import { useEffect, useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { useCreatePackage, useIngredients, useSuppliers, useUnits } from '../catalog/api'
import { Button } from '../components/Button'
import { SelectField, TextField } from '../components/Field'
import { ApiError } from '../lib/api'
import { businessToday } from '../lib/businessDate'
import { decimalInput, formatMoney } from '../lib/format'
import { errorMessage, fieldError, generalError } from '../lib/messages'
import { useRecordPurchase } from './api'
import {
  clearDraft,
  emptyLine,
  hasContent,
  loadDraft,
  loadLastSupplierId,
  newKey,
  saveDraft,
  saveLastSupplierId,
  type LineDraft,
  type PurchaseDraft,
} from './draft'
import { LineEditor } from './LineEditor'
import { linesTotal } from './lineMath'
import { paymentMethodLabels, paymentMethods, type PurchaseWarning } from './types'
import { WarningsDialog } from './WarningsDialog'

function freshDraft(): PurchaseDraft {
  return {
    idempotencyKey: newKey(),
    purchasedOn: businessToday(),
    supplierId: loadLastSupplierId(),
    paymentMethod: 'cash',
    notes: '',
    lines: [emptyLine()],
  }
}

export function NewPurchasePage() {
  const navigate = useNavigate()
  const ingredients = useIngredients()
  const suppliers = useSuppliers()
  const units = useUnits()
  const record = useRecordPurchase()
  const createPackage = useCreatePackage()

  const [pending, setPending] = useState<PurchaseDraft | null>(() => {
    const saved = loadDraft()
    return saved && hasContent(saved) ? saved : null
  })
  const [draft, setDraft] = useState<PurchaseDraft>(freshDraft)
  const [warnings, setWarnings] = useState<PurchaseWarning[] | null>(null)

  useEffect(() => {
    if (!pending) saveDraft(draft)
  }, [draft, pending])

  const activeSuppliers = suppliers.data?.filter((s) => s.isActive || s.id === draft.supplierId) ?? []
  const supplierId = activeSuppliers.some((s) => s.id === draft.supplierId) ? draft.supplierId : ''
  // Any edit gets a new idempotency key: only an identical retry may be answered with the purchase
  // saved earlier, so a save whose response was lost never swallows later corrections.
  const set = (patch: Partial<PurchaseDraft>) => setDraft((d) => ({ ...d, ...patch, idempotencyKey: newKey() }))
  const setLine = (index: number, line: LineDraft) =>
    setDraft((d) => ({ ...d, idempotencyKey: newKey(), lines: d.lines.map((l, i) => (i === index ? line : l)) }))
  const total = linesTotal(draft.lines)
  const filledLines = draft.lines.filter((l) => l.ingredientId).length

  const submit = (event: FormEvent) => {
    event.preventDefault()
    save(false)
  }

  const save = (acknowledgeWarnings: boolean) => {
    setWarnings(null)
    record.mutate(
      {
        idempotencyKey: draft.idempotencyKey,
        purchasedOn: draft.purchasedOn || null,
        supplierId: supplierId || null,
        paymentMethod: draft.paymentMethod,
        notes: draft.notes,
        acknowledgeWarnings,
        items: draft.lines.map((l) => ({
          ingredientId: l.ingredientId || null,
          packageId: l.packageId,
          packageName: l.packageName,
          brand: l.brand,
          packageSize: l.isBulk ? '1' : decimalInput(l.packageSize),
          unitId: l.unitId || null,
          isBulk: l.isBulk,
          packageCount: decimalInput(l.packageCount),
          amount: decimalInput(l.amount),
        })),
      },
      {
        onSuccess: async ({ purchase, created }) => {
          // Presentations are offered only for a purchase saved just now, never for a replayed one.
          const toSave = created ? draft.lines.filter((l) => l.savePackage && !l.packageId && !l.isBulk && l.ingredientId) : []
          await Promise.allSettled(toSave.map((l) => createPackage.mutateAsync({
            ingredientId: l.ingredientId,
            name: l.packageName,
            brand: l.brand,
            size: decimalInput(l.packageSize) ?? '',
            unitId: l.unitId,
            isBulk: false,
          })))
          clearDraft()
          saveLastSupplierId(supplierId)
          navigate(`/compras/${purchase.id}`, { replace: true })
        },
        onError: (error) => {
          if (error instanceof ApiError && error.code === 'confirmation_required') {
            setWarnings((error.body as { warnings: PurchaseWarning[] }).warnings)
          }
        },
      },
    )
  }

  const lineError = (index: number) => (field: string) => fieldError(record.error, `items[${index}].${field}`)
  const needsConfirmation = record.error instanceof ApiError && record.error.code === 'confirmation_required'
  const general = needsConfirmation ? undefined : generalError(record.error)
  const hasFieldErrors = record.error instanceof ApiError && Object.keys(record.error.fieldErrors).length > 0

  if (ingredients.isPending || suppliers.isPending || units.isPending) {
    return <p className="text-coffee-600">Cargando…</p>
  }

  return (
    <form onSubmit={submit} className="pb-28">
      <Link to="/compras" className="text-sm text-coffee-600 underline-offset-4 hover:underline">← Compras</Link>
      <h1 className="mt-2 font-display text-3xl font-bold text-coffee-800">Nueva compra</h1>

      {pending && (
        <div role="status" className="mt-4 flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-cream-100 p-4">
          <p className="text-coffee-800">Tienes una compra sin terminar en este teléfono.</p>
          <div className="flex gap-2">
            <Button type="button" onClick={() => { setDraft(pending); setPending(null) }}>Continuar</Button>
            <Button type="button" variant="ghost" onClick={() => { clearDraft(); setPending(null) }}>Descartar</Button>
          </div>
        </div>
      )}

      <section className="mt-4 grid gap-3 rounded-2xl border border-cream-200 bg-white p-4 sm:grid-cols-3">
        <TextField id="purchase-date" label="Fecha" type="date" required max={businessToday()} value={draft.purchasedOn}
          error={fieldError(record.error, 'purchasedOn')} onChange={(e) => set({ purchasedOn: e.target.value })} />
        <SelectField id="purchase-supplier" label="Proveedor" required value={supplierId}
          error={fieldError(record.error, 'supplierId')} onChange={(e) => set({ supplierId: e.target.value })}>
          <option value="">Elige…</option>
          {activeSuppliers.map((s) => <option key={s.id} value={s.id}>{s.name}</option>)}
        </SelectField>
        <SelectField id="purchase-payment" label="Forma de pago" value={draft.paymentMethod}
          error={fieldError(record.error, 'paymentMethod')}
          onChange={(e) => set({ paymentMethod: e.target.value as PurchaseDraft['paymentMethod'] })}>
          {paymentMethods.map((m) => <option key={m} value={m}>{paymentMethodLabels[m]}</option>)}
        </SelectField>
      </section>

      <div className="mt-4 space-y-3">
        {draft.lines.map((line, index) => (
          <LineEditor key={line.key} index={index} line={line} ingredients={ingredients.data ?? []} units={units.data ?? []}
            errorFor={lineError(index)} onChange={(l) => setLine(index, l)}
            onRemove={() => set({ lines: draft.lines.length > 1 ? draft.lines.filter((_, i) => i !== index) : [emptyLine()] })} />
        ))}
        {fieldError(record.error, 'items') && <p className="text-sm text-red-800">{fieldError(record.error, 'items')}</p>}
        <Button type="button" variant="ghost" className="w-full border border-dashed border-cream-300"
          onClick={() => set({ lines: [...draft.lines, emptyLine()] })}>
          + Agregar producto
        </Button>
      </div>

      <div className="mt-4">
        <TextField id="purchase-notes" label="Notas (opcional)" maxLength={500} value={draft.notes} error={fieldError(record.error, 'notes')}
          onChange={(e) => set({ notes: e.target.value })} />
      </div>

      {(general || hasFieldErrors) && (
        <p role="alert" className="mt-4 rounded-lg bg-red-50 px-3 py-2 text-sm text-red-800">
          {general ?? errorMessage('review_fields')}
        </p>
      )}

      {warnings && (
        <WarningsDialog warnings={warnings} ingredients={ingredients.data ?? []} saving={record.isPending}
          onConfirm={() => save(true)} onReview={() => setWarnings(null)} />
      )}

      <div className="fixed inset-x-0 bottom-16 border-t border-cream-200 bg-cream-50/95 px-4 py-3 backdrop-blur md:bottom-0 md:left-60">
        <div className="mx-auto flex max-w-5xl items-center justify-between gap-4">
          <p className="text-coffee-800" data-testid="purchase-summary">
            {filledLines} {filledLines === 1 ? 'producto' : 'productos'} · <strong>{formatMoney(total)}</strong>
          </p>
          <Button type="submit" disabled={record.isPending}>{record.isPending ? 'Guardando…' : 'Guardar compra'}</Button>
        </div>
      </div>
    </form>
  )
}
