import { useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router'
import { Button } from '../components/Button'
import { SelectField, TextField } from '../components/Field'
import { decimalInput, formatDate, formatMoney, formatQuantity, toNumber, unitLabel } from '../lib/format'
import { fieldError, generalError } from '../lib/messages'
import { movementLabels, useInventory, useMovements, useRecordMovement, useReverseMovement, type Movement } from './api'
import { InventoryTabs } from './InventoryTabs'

export function IngredientStockPage() {
  const { id = '' } = useParams()
  const inventory = useInventory()
  const movements = useMovements(id)
  const stock = inventory.data?.items.find((i) => i.ingredientId === id)

  return (
    <div>
      <InventoryTabs />
      <Link to="/inventario" className="text-sm text-coffee-600 underline-offset-4 hover:underline">← Existencias</Link>
      {inventory.isPending && <p className="mt-4 text-coffee-600">Cargando…</p>}
      {inventory.data && !stock && <p className="mt-4 text-coffee-600">Este ingrediente no lleva inventario.</p>}
      {stock && (
        <div className="mt-3 space-y-4">
          <section className="rounded-2xl border border-cream-200 bg-white p-5">
            <h2 className="text-2xl font-semibold text-coffee-800">{stock.name}</h2>
            <dl className="mt-3 grid grid-cols-3 gap-3 text-sm">
              <div><dt className="text-coffee-500">Existencia</dt><dd className="font-semibold">{formatQuantity(stock.currentStock, stock.baseUnitCode)}</dd></div>
              <div><dt className="text-coffee-500">Costo promedio</dt><dd className="font-semibold">{stock.averageCost ? `${formatMoney(stock.averageCost)}/${unitLabel(stock.baseUnitCode)}` : 'Sin costo'}</dd></div>
              <div><dt className="text-coffee-500">Valor</dt><dd className="font-semibold">{formatMoney(stock.stockValue)}</dd></div>
            </dl>
          </section>

          {inventory.data?.hasOpeningCount && <ManualMovementForm ingredientId={id} unitCode={stock.baseUnitCode} />}

          <section className="rounded-2xl border border-cream-200 bg-white p-5">
            <h2 className="text-lg font-semibold text-coffee-800">Movimientos</h2>
            {movements.data?.length === 0 && <p className="mt-2 text-sm text-coffee-600">Sin movimientos todavía.</p>}
            <ul className="mt-2 divide-y divide-cream-200">
              {movements.data?.map((m) => <MovementRow key={m.id} movement={m} unitCode={stock.baseUnitCode} />)}
            </ul>
          </section>
        </div>
      )}
    </div>
  )
}

function MovementRow({ movement: m, unitCode }: { movement: Movement; unitCode: string }) {
  const [reversing, setReversing] = useState(false)
  const [reason, setReason] = useState('')
  const reverse = useReverseMovement()
  const quantity = toNumber(m.quantity)
  const canReverse = m.sourceType === 'manual' && m.type !== 'reversal' && !m.isReversed

  return (
    <li className="py-3">
      <div className="flex items-start justify-between gap-3">
        <div className={`min-w-0 ${m.isReversed ? 'line-through opacity-60' : ''}`}>
          <p className="font-medium text-ink">{movementLabels[m.type]}{m.reference && ` · ${m.reference}`}</p>
          <p className="text-sm text-coffee-600">{formatDate(m.occurredOn)} · {m.createdByName}{m.reason && ` · ${m.reason}`}</p>
        </div>
        <div className="shrink-0 text-right text-sm">
          <p className={`font-semibold ${quantity < 0 ? 'text-red-800' : 'text-coffee-800'}`}>
            {quantity > 0 ? '+' : ''}{formatQuantity(m.quantity, unitCode)}
          </p>
          <p className="text-coffee-500">{formatMoney(m.totalCost)}</p>
        </div>
      </div>
      {canReverse && !reversing && (
        <button className="mt-1 text-sm text-coffee-600 underline-offset-4 hover:underline" onClick={() => setReversing(true)}>
          Revertir
        </button>
      )}
      {reversing && (
        <form className="mt-2 flex flex-col gap-2 sm:flex-row sm:items-end"
          onSubmit={(e) => { e.preventDefault(); reverse.mutate({ id: m.id, reason }, { onSuccess: () => setReversing(false) }) }}>
          <div className="flex-1">
            <TextField id={`reverse-${m.id}`} label="Motivo de la reversa" required maxLength={300} value={reason}
              error={fieldError(reverse.error, 'reason') ?? generalError(reverse.error)} onChange={(e) => setReason(e.target.value)} />
          </div>
          <Button type="submit" variant="ghost" disabled={reverse.isPending}>Revertir movimiento</Button>
        </form>
      )}
    </li>
  )
}

function ManualMovementForm({ ingredientId, unitCode }: { ingredientId: string; unitCode: string }) {
  const record = useRecordMovement()
  const empty = { type: 'waste' as 'waste' | 'adjustment', quantity: '', reason: '' }
  const [form, setForm] = useState(empty)

  const onSubmit = (event: FormEvent) => {
    event.preventDefault()
    record.mutate({ ingredientId, type: form.type, quantity: decimalInput(form.quantity), reason: form.reason },
      { onSuccess: () => setForm(empty) })
  }

  return (
    <section className="rounded-2xl border border-cream-200 bg-white p-5">
      <h2 className="text-lg font-semibold text-coffee-800">Registrar merma o ajuste</h2>
      <form onSubmit={onSubmit} className="mt-3 grid gap-3 sm:grid-cols-3">
        <SelectField id="movement-type" label="Tipo" value={form.type}
          onChange={(e) => setForm({ ...form, type: e.target.value as typeof form.type })}>
          <option value="waste">Merma (se perdió)</option>
          <option value="adjustment">Ajuste (+ o −)</option>
        </SelectField>
        <TextField id="movement-quantity" label={`Cantidad (${unitLabel(unitCode)})`} inputMode="decimal" required autoComplete="off"
          pattern={form.type === 'adjustment' ? '-?\\d+([.,]\\d{1,3})?' : '\\d+([.,]\\d{1,3})?'}
          placeholder={form.type === 'adjustment' ? 'Ej. -0.5 o 2' : 'Ej. 0.5'} value={form.quantity}
          error={fieldError(record.error, 'quantity')} onChange={(e) => setForm({ ...form, quantity: e.target.value })} />
        <TextField id="movement-reason" label="Motivo" required maxLength={300} value={form.reason} error={fieldError(record.error, 'reason')}
          onChange={(e) => setForm({ ...form, reason: e.target.value })} />
        {generalError(record.error) && <p role="alert" className="text-sm text-red-800 sm:col-span-3">{generalError(record.error)}</p>}
        <div className="sm:col-span-3">
          <Button type="submit" disabled={record.isPending}>Guardar movimiento</Button>
        </div>
      </form>
    </section>
  )
}
