import { useEffect, useRef, useState, type FormEvent } from 'react'
import { ApiError } from '../lib/api'
import { Button } from '../components/Button'
import { TextField } from '../components/Field'
import { formatMoney } from '../lib/format'
import { errorMessage, generalError } from '../lib/messages'
import { centsToAmount, toCents } from '../lib/money'
import { useRecordSale } from './salesApi'
import { ticketTotals, type TicketLine } from './ticket'
import type { RecordSaleInput, Sale, SalePaymentInput } from './types'

type Mode = 'cash' | 'transfer' | 'mixed'

const QUICK_BILLS = [50, 100, 200, 500]

interface Props {
  lines: TicketLine[]
  wholesale: boolean
  onWholesaleChange: (value: boolean) => void
  onClose: () => void
  onDone: (sale: Sale) => void
}

export function CheckoutSheet({ lines, wholesale, onWholesaleChange, onClose, onDone }: Props) {
  const record = useRecordSale()
  // One key per checkout: a double tap or a retry after a network error never saves the sale twice.
  const [idempotencyKey] = useState(() => crypto.randomUUID())
  // Blocks a second tap before React re-renders the disabled button.
  const submitting = useRef(false)
  const [mode, setMode] = useState<Mode>('cash')
  const [received, setReceived] = useState('')
  const [cashPart, setCashPart] = useState('')
  const [reference, setReference] = useState('')
  const [discountOpen, setDiscountOpen] = useState(false)
  const [discount, setDiscount] = useState('')
  const [discountReason, setDiscountReason] = useState('')

  const totals = ticketTotals(lines, wholesale)
  const discountCents = discountOpen && discount.trim() !== '' ? toCents(discount) : 0
  const totalCents = totals.subtotalCents - (Number.isNaN(discountCents) ? 0 : discountCents)
  const cashDueCents = mode === 'cash' ? totalCents : mode === 'mixed' ? toCents(cashPart) : 0
  const transferCents = mode === 'transfer' ? totalCents : mode === 'mixed' ? totalCents - cashDueCents : 0
  const receivedCents = received.trim() === '' ? null : toCents(received)
  const changeCents = receivedCents === null || Number.isNaN(receivedCents) ? null : receivedCents - cashDueCents

  const problems: string[] = []
  if (Number.isNaN(discountCents)) problems.push('Escribe un descuento válido.')
  else if (discountCents > 0 && discountCents >= totals.subtotalCents) problems.push('El descuento debe ser menor que el subtotal.')
  else if (discountCents > 0 && discountReason.trim() === '') problems.push('Escribe el motivo del descuento.')
  if (mode === 'mixed' && (Number.isNaN(cashDueCents) || cashDueCents <= 0 || cashDueCents >= totalCents)) {
    problems.push('En pago mixto, el efectivo debe ser mayor que cero y menor que el total.')
  }
  if (mode !== 'transfer' && receivedCents !== null) {
    if (Number.isNaN(receivedCents)) problems.push('Escribe un número válido en recibido.')
    else if ((changeCents ?? 0) < 0) problems.push('El efectivo recibido no alcanza.')
  }

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') onClose() }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [onClose])

  function submit(event: FormEvent) {
    event.preventDefault()
    if (problems.length > 0 || submitting.current) return
    submitting.current = true

    const payments: SalePaymentInput[] = []
    if (cashDueCents > 0) {
      payments.push({ method: 'cash', amount: centsToAmount(cashDueCents), received: receivedCents === null ? null : centsToAmount(receivedCents), reference: null })
    }
    if (transferCents > 0) {
      payments.push({ method: 'transfer', amount: centsToAmount(transferCents), received: null, reference: reference.trim() || null })
    }
    const body: RecordSaleInput = {
      idempotencyKey,
      isWholesale: wholesale,
      items: lines.map((l) => ({ productId: l.product.id, quantity: l.quantity })),
      discount: discountCents > 0 ? centsToAmount(discountCents) : null,
      discountReason: discountCents > 0 ? discountReason.trim() : null,
      payments,
    }
    record.mutate(body, { onSuccess: onDone, onSettled: () => { submitting.current = false } })
  }

  const serverError = record.error ? saleError(record.error) : undefined

  return (
    <div className="fixed inset-0 z-30 flex items-end justify-center bg-ink/40 md:items-center" role="dialog" aria-modal="true" aria-label="Cobrar">
      <form onSubmit={submit} className="max-h-[92dvh] w-full max-w-md overflow-y-auto rounded-t-3xl bg-cream-50 p-5 md:rounded-3xl">
        <div className="flex items-start justify-between">
          <div>
            <p className="text-sm text-coffee-600">{totals.pieces} pzas{discountCents > 0 && <> · Subtotal {formatMoney(totals.subtotalCents / 100)}</>}</p>
            <p className="font-display text-4xl font-bold text-coffee-800">{formatMoney(totalCents / 100)}</p>
          </div>
          <button type="button" onClick={onClose} className="rounded-full px-3 py-1 text-coffee-600" aria-label="Cerrar cobro">✕</button>
        </div>

        <label className="mt-4 flex items-center justify-between rounded-xl bg-white px-4 py-3">
          <span>
            <span className="font-semibold text-coffee-800">Mayoreo</span>
            <span className="block text-sm text-coffee-500">Pedidos: precio de mayoreo donde exista.</span>
          </span>
          <input type="checkbox" role="switch" className="h-6 w-6 accent-coffee-800" checked={wholesale}
            onChange={(e) => onWholesaleChange(e.target.checked)} />
        </label>

        <div role="radiogroup" aria-label="Forma de pago" className="mt-4 grid grid-cols-3 gap-2">
          {([['cash', 'Efectivo'], ['transfer', 'Transferencia'], ['mixed', 'Mixto']] as const).map(([value, label]) => (
            <button key={value} type="button" role="radio" aria-checked={mode === value}
              onClick={() => { setMode(value); setReceived('') }}
              className={`min-h-12 rounded-xl text-sm font-semibold ${mode === value ? 'bg-coffee-800 text-cream-50' : 'bg-white text-coffee-700'}`}>
              {label}
            </button>
          ))}
        </div>

        <div className="mt-4 space-y-3">
          {mode === 'mixed' && (
            <>
              <TextField id="cash-part" label="Parte en efectivo" inputMode="decimal" autoComplete="off" value={cashPart}
                onChange={(e) => setCashPart(e.target.value)} />
              <p className="text-sm text-coffee-700">
                Transferencia: <strong>{transferCents > 0 && !Number.isNaN(transferCents) ? formatMoney(transferCents / 100) : '—'}</strong>
              </p>
            </>
          )}

          {mode !== 'transfer' && (
            <div>
              <TextField id="received" label="Recibido (opcional)" inputMode="decimal" autoComplete="off" value={received}
                onChange={(e) => setReceived(e.target.value)} />
              <div className="mt-2 flex flex-wrap gap-2">
                <button type="button" onClick={() => !Number.isNaN(cashDueCents) && setReceived(centsToAmount(cashDueCents))}
                  className="rounded-lg bg-white px-3 py-2 text-sm font-semibold text-coffee-800">Exacto</button>
                {QUICK_BILLS.map((bill) => (
                  <button key={bill} type="button" onClick={() => setReceived(String(bill))}
                    disabled={bill * 100 < cashDueCents}
                    className="rounded-lg bg-white px-3 py-2 text-sm font-semibold text-coffee-800 disabled:opacity-40">
                    ${bill}
                  </button>
                ))}
              </div>
              {changeCents !== null && changeCents >= 0 && (
                <p className="mt-3 text-coffee-800">
                  Cambio <span data-testid="change" className="font-display text-3xl font-bold">{formatMoney(changeCents / 100)}</span>
                </p>
              )}
            </div>
          )}

          {mode !== 'cash' && (
            <TextField id="reference" label="Referencia de transferencia (opcional)" autoComplete="off" value={reference}
              onChange={(e) => setReference(e.target.value)} maxLength={60} />
          )}

          {!discountOpen ? (
            <button type="button" onClick={() => setDiscountOpen(true)} className="text-sm font-semibold text-coffee-700 underline">
              Agregar descuento
            </button>
          ) : (
            <div className="grid grid-cols-[8rem_1fr] gap-2">
              <TextField id="discount" label="Descuento" inputMode="decimal" autoComplete="off" value={discount}
                onChange={(e) => setDiscount(e.target.value)} />
              <TextField id="discount-reason" label="Motivo" autoComplete="off" value={discountReason}
                onChange={(e) => setDiscountReason(e.target.value)} maxLength={300} />
            </div>
          )}
        </div>

        {problems.length > 0 && <p role="alert" className="mt-3 text-sm text-red-800">{problems[0]}</p>}
        {serverError && <p role="alert" className="mt-3 text-sm text-red-800">{serverError}</p>}

        <Button type="submit" className="mt-4 w-full text-lg" disabled={problems.length > 0 || record.isPending}>
          {record.isPending ? 'Guardando…' : `Confirmar ${formatMoney(totalCents / 100)}`}
        </Button>
      </form>
    </div>
  )
}

// The first problem the server reported, from any field (items[0].quantity, payments[1].received…).
function saleError(error: unknown): string {
  if (error instanceof ApiError) {
    if (error.code) return errorMessage(error.code)
    const first = Object.entries(error.fieldErrors).find(([, codes]) => codes.length > 0)
    if (first) {
      const [field, codes] = first
      if (field.startsWith('items') && codes[0] !== 'too_large') return 'Un producto cambió o se desactivó. Cierra y vuelve a intentar.'
      return errorMessage(codes[0])
    }
  }
  return generalError(error) ?? errorMessage(undefined)
}
