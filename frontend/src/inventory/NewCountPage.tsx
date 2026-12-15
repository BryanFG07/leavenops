import { useEffect, useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { Button } from '../components/Button'
import { TextField } from '../components/Field'
import { sanitizeNumber } from '../lib/validation'
import { businessToday } from '../lib/businessDate'
import { decimalInput, formatQuantity, toNumber, unitLabel } from '../lib/format'
import { errorMessage, fieldError, generalError } from '../lib/messages'
import { searchKey } from '../lib/search'
import { useInventory, useRecordCount } from './api'

interface CountDraft {
  idempotencyKey: string
  countedOn: string
  notes: string
  quantities: Record<string, string>
}

// The unfinished count stays on this phone only; storage may be unavailable, so it is optional.
const DRAFT_KEY = 'leavenops.countDraft.v1'

function loadDraft(): CountDraft | null {
  try {
    const raw = localStorage.getItem(DRAFT_KEY)
    return raw ? (JSON.parse(raw) as CountDraft) : null
  } catch {
    return null
  }
}

function storeDraft(draft: CountDraft | null) {
  try {
    if (draft) localStorage.setItem(DRAFT_KEY, JSON.stringify(draft))
    else localStorage.removeItem(DRAFT_KEY)
  } catch {
    // Ignore: the draft is a convenience.
  }
}

export function NewCountPage() {
  const navigate = useNavigate()
  const inventory = useInventory()
  const record = useRecordCount()
  const [draft, setDraft] = useState<CountDraft>(() => loadDraft() ?? {
    idempotencyKey: crypto.randomUUID(),
    countedOn: businessToday(),
    notes: '',
    quantities: {},
  })
  const [search, setSearch] = useState('')
  const [confirming, setConfirming] = useState(false)

  useEffect(() => storeDraft(draft), [draft])

  if (inventory.isPending) return <p className="text-coffee-600">Cargando…</p>
  if (!inventory.data) return <p className="text-red-800">No se pudo cargar el inventario.</p>

  const isOpening = !inventory.data.hasOpeningCount
  const items = inventory.data.items.filter((i) => i.isActive)
  const key = searchKey(search)
  const visible = items.filter((i) => searchKey(i.name).includes(key))
  const captured = items.filter((i) => (draft.quantities[i.ingredientId] ?? '').trim() !== '')
  // Every edit gets a new key: only an identical retry may be answered with the count saved earlier.
  const set = (patch: Partial<CountDraft>) => {
    setConfirming(false)
    setDraft((d) => ({ ...d, ...patch, idempotencyKey: crypto.randomUUID() }))
  }

  const onSubmit = (event: FormEvent) => {
    event.preventDefault()
    if (!confirming) {
      setConfirming(true)
      return
    }
    record.mutate(
      {
        idempotencyKey: draft.idempotencyKey,
        type: isOpening ? 'opening' : 'periodic',
        countedOn: isOpening ? draft.countedOn || null : businessToday(),
        notes: draft.notes,
        items: captured.map((i) => ({ ingredientId: i.ingredientId, countedQuantity: decimalInput(draft.quantities[i.ingredientId]) })),
      },
      {
        onSuccess: (count) => {
          storeDraft(null)
          navigate(`/inventario/conteos/${count.id}`, { replace: true })
        },
        onError: () => setConfirming(false),
      },
    )
  }

  const itemError = (ingredientId: string) => {
    const index = captured.findIndex((i) => i.ingredientId === ingredientId)
    return index < 0 ? undefined : fieldError(record.error, `items[${index}].countedQuantity`)
  }

  return (
    <form onSubmit={onSubmit} className="pb-28">
      <Link to="/inventario/conteos" className="text-sm text-coffee-600 underline-offset-4 hover:underline">← Conteos</Link>
      <h1 className="mt-2 font-display text-3xl font-bold text-coffee-800">{isOpening ? 'Conteo inicial' : 'Conteo periódico'}</h1>
      <p className="mt-1 text-coffee-700">
        {isOpening
          ? 'Se captura una sola vez. Las compras con fecha posterior al conteo entrarán solas al inventario.'
          : 'Captura solo lo que contaste. La diferencia contra lo esperado se registra como consumo o sobrante.'}
      </p>

      <section className="mt-4 grid gap-3 rounded-2xl border border-cream-200 bg-white p-4 sm:grid-cols-2">
        {/* Periodic counts compare against the stock right now, so they are always dated today. */}
        <TextField id="count-date" label="Fecha del conteo" type="date" required max={businessToday()} value={isOpening ? draft.countedOn : businessToday()}
          disabled={!isOpening} error={fieldError(record.error, 'countedOn')} onChange={(e) => set({ countedOn: e.target.value })} />
        <TextField id="count-notes" label="Notas (opcional)" maxLength={500} value={draft.notes} onChange={(e) => set({ notes: e.target.value })} />
      </section>

      <input type="search" aria-label="Buscar ingrediente" placeholder="Buscar ingrediente…" value={search}
        onChange={(e) => setSearch(e.target.value)}
        className="mt-4 w-full rounded-xl border border-cream-300 bg-white px-4 py-3 outline-none focus:border-coffee-500" />

      <ul className="mt-3 divide-y divide-cream-200 rounded-2xl border border-cream-200 bg-white">
        {visible.map((i) => {
          const value = draft.quantities[i.ingredientId] ?? ''
          const counted = toNumber(value)
          const difference = Number.isFinite(counted) ? counted - toNumber(i.currentStock) : null
          return (
            <li key={i.ingredientId} className="flex items-center justify-between gap-3 px-4 py-3">
              <div className="min-w-0">
                <label htmlFor={`count-${i.ingredientId}`} className="block truncate font-medium text-ink">{i.name}</label>
                {!isOpening && (
                  <p className="text-sm text-coffee-600">
                    Esperado {formatQuantity(i.currentStock, i.baseUnitCode)}
                    {difference !== null && difference !== 0 && (
                      <span className={difference < 0 ? 'text-red-800' : 'text-coffee-800'}>
                        {' · '}{difference > 0 ? '+' : ''}{formatQuantity(difference, i.baseUnitCode)}
                      </span>
                    )}
                  </p>
                )}
                {itemError(i.ingredientId) && <p className="text-sm text-red-800">{itemError(i.ingredientId)}</p>}
              </div>
              <div className="flex shrink-0 items-center gap-2">
                <input id={`count-${i.ingredientId}`} inputMode="decimal" value={value}
                  onChange={(e) => set({ quantities: { ...draft.quantities, [i.ingredientId]: sanitizeNumber(e.target.value, 3) } })}
                  autoComplete="off"
                  className="w-24 rounded-xl border border-cream-300 bg-white px-3 py-2 text-right outline-none focus:border-coffee-500" />
                <span className="w-8 text-sm text-coffee-600">{unitLabel(i.baseUnitCode)}</span>
              </div>
            </li>
          )
        })}
      </ul>

      {(generalError(record.error) || fieldError(record.error, 'items')) && (
        <p role="alert" className="mt-4 rounded-lg bg-red-50 px-3 py-2 text-sm text-red-800">
          {generalError(record.error) ?? errorMessage('count_needs_items')}
        </p>
      )}

      <div className="fixed inset-x-0 bottom-16 border-t border-cream-200 bg-cream-50/95 px-4 py-3 backdrop-blur md:bottom-0 md:left-60">
        <div className="mx-auto flex max-w-5xl items-center justify-between gap-4">
          <p className="text-sm text-coffee-800" data-testid="count-summary">
            {confirming
              ? `¿Guardar ${isOpening ? 'el conteo inicial' : 'el conteo'} con ${captured.length} ingredientes? No se puede editar después.`
              : `${captured.length} de ${items.length} capturados`}
          </p>
          <Button type="submit" disabled={record.isPending}>
            {record.isPending ? 'Guardando…' : confirming ? 'Sí, guardar' : 'Guardar conteo'}
          </Button>
        </div>
      </div>
    </form>
  )
}
