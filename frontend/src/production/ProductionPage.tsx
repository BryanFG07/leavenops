import { useState, type FormEvent } from 'react'
import { useCurrentUser } from '../auth/useAuth'
import { Button } from '../components/Button'
import { NumberField, SelectField, TextField } from '../components/Field'
import { businessToday } from '../lib/businessDate'
import { formatMoney, formatTime } from '../lib/format'
import { fieldError, generalError } from '../lib/messages'
import { SalesTabs } from '../sales/SalesTabs'
import {
  useProductMovements, useProductStock, useRecordProduction, useRecordWaste, useReverseProductMovement,
  wasteReasonLabels, type ProductMovement, type ProductStock, type WasteReason,
} from './productionApi'

type Form = 'production' | 'waste' | null

// Bread produced and waste (E5). Both roles record; the cashier reverses only their own entries of today.
export function ProductionPage() {
  const stock = useProductStock()
  const [form, setForm] = useState<Form>(null)
  const [saved, setSaved] = useState<string | null>(null)
  const [short, setShort] = useState<string[]>([])

  if (stock.isPending) return <><SalesTabs /><p className="text-coffee-600">Cargando…</p></>
  if (stock.isError) return <><SalesTabs /><p role="alert" className="text-red-800">{generalError(stock.error)}</p></>

  const items = stock.data.items
  const active = items.filter((i) => i.isActive)
  const toggle = (next: Form) => { setSaved(null); setShort([]); setForm(form === next ? null : next) }
  const done = (message: string, shortIngredients: string[] = []) => { setSaved(message); setShort(shortIngredients); setForm(null) }

  if (items.length === 0) {
    return (
      <div>
        <SalesTabs />
        <p className="rounded-2xl border border-dashed border-cream-300 bg-white p-6 text-center text-coffee-600">
          Ningún producto lleva existencia todavía. El administrador la activa en Productos con la casilla “Lleva existencia”.
        </p>
      </div>
    )
  }

  return (
    <div className="space-y-4">
      <SalesTabs />

      <div className="flex flex-wrap gap-2">
        <Button pressed={form === 'production'} onClick={() => toggle('production')} disabled={active.length === 0}>
          Registrar producción
        </Button>
        <Button pressed={form === 'waste'} onClick={() => toggle('waste')}>Registrar merma</Button>
      </div>

      {saved && <p role="status" className="rounded-xl bg-green-50 px-4 py-3 text-green-900">{saved}</p>}
      {short.length > 0 && (
        <p role="alert" className="rounded-xl bg-amber-50 px-4 py-3 text-amber-900">
          Según las recetas, quedaron en negativo: {short.join(', ')}. La producción sí se guardó; revisa el inventario o registra la compra.
        </p>
      )}
      {form === 'production' && <ProductionForm products={active} onDone={(s) => done('Producción guardada.', s)} />}
      {form === 'waste' && <WasteForm products={items} onDone={() => done('Merma registrada.')} />}

      <StockList items={items} />
      <TodayMovements />
    </div>
  )
}

function StockList({ items }: { items: ProductStock[] }) {
  return (
    <section aria-labelledby="stock-title" className="rounded-2xl border border-cream-200 bg-white">
      <h2 id="stock-title" className="border-b border-cream-100 px-4 py-3 font-semibold text-coffee-800">Existencias de pan</h2>
      <ul className="divide-y divide-cream-100">
        {items.map((i) => (
          <li key={i.productId} className="flex items-center justify-between gap-3 px-4 py-3">
            <div className="min-w-0">
              <p className="font-medium text-ink">
                {i.name}{!i.isActive && <span className="ml-2 text-sm font-normal text-coffee-500">(inactivo)</span>}
              </p>
              <p className="text-sm text-coffee-500">Hoy: producido {i.produced} · vendido {i.sold} · merma {i.waste}</p>
              {i.available < 0 && <p className="text-sm text-red-800">Se vendió más de lo registrado: revisa la producción registrada.</p>}
            </div>
            <p className={`shrink-0 text-right ${i.available < 0 ? 'text-red-800' : 'text-coffee-800'}`}>
              <span className="block text-2xl font-bold" data-testid={`available-${i.productId}`}>{i.available}</span>
              <span className="block text-xs">disponibles</span>
            </p>
          </li>
        ))}
      </ul>
    </section>
  )
}

// One field per product; only the ones with pieces are sent, in a single save.
function ProductionForm({ products, onDone }: { products: ProductStock[]; onDone: (shortIngredients: string[]) => void }) {
  const record = useRecordProduction()
  // A new key whenever the pieces change, so a corrected retry is not answered with an earlier save.
  const [key, setKey] = useState(() => crypto.randomUUID())
  const [pieces, setPieces] = useState<Record<string, string>>({})
  const [empty, setEmpty] = useState(false)
  const items = products
    .filter((p) => Number(pieces[p.productId]) > 0)
    .map((p) => ({ productId: p.productId, quantity: Number(pieces[p.productId]) }))

  // The API reports errors by position in the items sent, not in the list on screen.
  const errorFor = (productId: string) => {
    const sent = items.findIndex((i) => i.productId === productId)
    if (sent < 0) return undefined
    return fieldError(record.error, `items[${sent}].quantity`) ?? fieldError(record.error, `items[${sent}].productId`)
  }

  function submit(event: FormEvent) {
    event.preventDefault()
    setEmpty(items.length === 0)
    if (items.length === 0) return
    record.mutate({ idempotencyKey: key, items }, { onSuccess: (saved) => onDone(saved[0]?.shortIngredients ?? []) })
  }

  return (
    <form onSubmit={submit} aria-label="Registrar producción"
      className="space-y-3 rounded-2xl border border-cream-200 bg-white p-4">
      <p className="text-sm text-coffee-600">Piezas que salieron del horno hoy. Deja vacío lo que no hiciste.</p>
      <div className="grid grid-cols-2 gap-3 sm:grid-cols-3">
        {products.map((p) => (
          <NumberField key={p.productId} id={`pieces-${p.productId}`} label={p.name} decimals={0} max={9999}
            value={pieces[p.productId] ?? ''} error={errorFor(p.productId)}
            onChange={(e) => { setEmpty(false); setKey(crypto.randomUUID()); setPieces({ ...pieces, [p.productId]: e.target.value }) }} />
        ))}
      </div>
      {empty && <p role="alert" className="text-sm text-red-800">Captura las piezas de al menos un producto.</p>}
      {record.error && <p role="alert" className="text-sm text-red-800">{generalError(record.error) ?? 'Revisa los campos marcados.'}</p>}
      <Button type="submit" className="w-full sm:w-auto" disabled={record.isPending}>Guardar producción</Button>
    </form>
  )
}

function WasteForm({ products, onDone }: { products: ProductStock[]; onDone: () => void }) {
  const record = useRecordWaste()
  const [sent, setSent] = useState({ signature: '', key: '' })
  const [productId, setProductId] = useState('')
  const [quantity, setQuantity] = useState('')
  const [reason, setReason] = useState<WasteReason | null>(null)
  const [notes, setNotes] = useState('')
  const [missingReason, setMissingReason] = useState(false)

  function submit(event: FormEvent) {
    event.preventDefault()
    setMissingReason(reason === null)
    if (reason === null) return
    const body = { productId, quantity: Number(quantity), reason, notes: notes.trim() || null }
    // Same data, same key (a resend is not counted twice); changed data gets a new key.
    const signature = JSON.stringify(body)
    const idempotencyKey = signature === sent.signature ? sent.key : crypto.randomUUID()
    setSent({ signature, key: idempotencyKey })
    record.mutate({ idempotencyKey, ...body }, { onSuccess: onDone })
  }

  return (
    <form onSubmit={submit} aria-label="Registrar merma" className="space-y-3 rounded-2xl border border-cream-200 bg-white p-4">
      <div className="grid gap-3 sm:grid-cols-2">
        <SelectField id="waste-product" label="Producto" required value={productId}
          error={fieldError(record.error, 'productId')} onChange={(e) => setProductId(e.target.value)}>
          <option value="">Elige un producto</option>
          {products.map((p) => <option key={p.productId} value={p.productId}>{p.name} ({p.available} disponibles)</option>)}
        </SelectField>
        <NumberField id="waste-quantity" label="Piezas" decimals={0} max={9999} required value={quantity}
          error={fieldError(record.error, 'quantity')} onChange={(e) => setQuantity(e.target.value)} />
      </div>

      <fieldset>
        <legend className="mb-1.5 text-sm font-medium text-coffee-800">Motivo</legend>
        <div className="flex flex-wrap gap-2">
          {(Object.keys(wasteReasonLabels) as WasteReason[]).map((r) => (
            <button key={r} type="button" aria-pressed={reason === r} onClick={() => { setReason(r); setMissingReason(false) }}
              className={`rounded-full px-4 py-2 text-sm font-medium ${
                reason === r ? 'bg-coffee-800 text-cream-50' : 'bg-cream-100 text-coffee-700'
              }`}>
              {wasteReasonLabels[r]}
            </button>
          ))}
        </div>
        {(missingReason || fieldError(record.error, 'reason')) && (
          <p role="alert" className="mt-1 text-sm text-red-800">{fieldError(record.error, 'reason') ?? 'Elige el motivo.'}</p>
        )}
      </fieldset>

      <TextField id="waste-notes" label={reason === 'other' ? 'Nota' : 'Nota (opcional)'} required={reason === 'other'}
        maxLength={300} value={notes} error={fieldError(record.error, 'notes')} onChange={(e) => setNotes(e.target.value)} />

      {generalError(record.error) && <p role="alert" className="text-sm text-red-800">{generalError(record.error)}</p>}
      <Button type="submit" className="w-full sm:w-auto" disabled={record.isPending}>Guardar merma</Button>
    </form>
  )
}

const typeLabels: Record<string, string> = {
  production: 'Producción',
  waste: 'Merma',
  reversal: 'Reversa',
}

// Production, waste and their reversals recorded today. Sales show up in "Ventas de hoy".
function TodayMovements() {
  const movements = useProductMovements()
  const { data: user } = useCurrentUser()
  const reverse = useReverseProductMovement()
  const today = businessToday()
  const list = (movements.data ?? []).filter((m) => m.type in typeLabels).slice().reverse()

  const canReverse = (m: ProductMovement) =>
    (m.type === 'production' || m.type === 'waste') && !m.isReversed
    && (user?.role === 'admin' || (m.createdById === user?.id && m.businessDate === today))

  function undo(m: ProductMovement) {
    const what = m.type === 'production' ? 'esta producción' : 'esta merma'
    const ingredients = m.recipeVersion ? ' Los ingredientes de la receta regresan al inventario.' : ''
    if (window.confirm(`¿Revertir ${what} de ${Math.abs(m.quantity)} ${m.productName}? Las piezas se ajustan con un movimiento contrario.${ingredients}`)) {
      reverse.mutate(m.id)
    }
  }

  return (
    <section aria-labelledby="today-title" className="rounded-2xl border border-cream-200 bg-white">
      <h2 id="today-title" className="border-b border-cream-100 px-4 py-3 font-semibold text-coffee-800">Registrado hoy</h2>
      {reverse.error && <p role="alert" className="px-4 pt-3 text-sm text-red-800">{generalError(reverse.error)}</p>}
      {movements.isSuccess && list.length === 0 && <p className="px-4 py-3 text-sm text-coffee-500">Todavía no hay producción ni merma hoy.</p>}
      <ul className="divide-y divide-cream-100">
        {list.map((m) => (
          <li key={m.id} className={`flex items-center justify-between gap-3 px-4 py-3 ${m.isReversed ? 'opacity-60' : ''}`}>
            <div className="min-w-0">
              <p className="font-medium text-ink">
                {typeLabels[m.type]} · {m.productName}{' '}
                <span className={m.quantity < 0 ? 'text-red-800' : 'text-green-800'}>{m.quantity > 0 ? `+${m.quantity}` : m.quantity}</span>
              </p>
              <p className="text-sm text-coffee-500">
                {formatTime(m.createdAt)} · {m.createdByName}
                {m.wasteReason && ` · ${wasteReasonLabels[m.wasteReason]}`}
                {m.notes && ` · ${m.notes}`}
                {m.recipeVersion != null && ` · receta v${m.recipeVersion}`}
                {m.ingredientsCost != null && ` · ingredientes ${formatMoney(m.ingredientsCost)}`}
                {m.isReversed && ' · Revertido'}
              </p>
            </div>
            {canReverse(m) && (
              <button className="shrink-0 text-sm font-medium text-coffee-700 underline-offset-4 hover:underline"
                disabled={reverse.isPending} onClick={() => undo(m)}>
                Revertir
              </button>
            )}
          </li>
        ))}
      </ul>
    </section>
  )
}
