import { useState, type FormEvent } from 'react'
import { Button } from '../components/Button'
import { SelectField, TextField } from '../components/Field'
import { fieldError, generalError } from '../lib/messages'
import { useCancelPurchase, useUpdatePurchase } from './api'
import { paymentMethodLabels, paymentMethods, type PaymentMethod, type Purchase } from './types'

export function PurchaseActions({ purchase }: { purchase: Purchase }) {
  const [open, setOpen] = useState<'correct' | 'cancel' | null>(null)

  return (
    <section className="rounded-2xl border border-cream-200 bg-white p-4">
      <div className="flex flex-wrap gap-2">
        <Button pressed={open === 'correct'} onClick={() => setOpen(open === 'correct' ? null : 'correct')}>
          Corregir forma de pago o notas
        </Button>
        <Button pressed={open === 'cancel'} className="text-red-800" onClick={() => setOpen(open === 'cancel' ? null : 'cancel')}>
          Cancelar compra
        </Button>
      </div>
      {open === 'correct' && <CorrectForm purchase={purchase} onDone={() => setOpen(null)} />}
      {open === 'cancel' && <CancelForm purchase={purchase} onDone={() => setOpen(null)} />}
    </section>
  )
}

function CorrectForm({ purchase, onDone }: { purchase: Purchase; onDone: () => void }) {
  const update = useUpdatePurchase(purchase.id)
  const [paymentMethod, setPaymentMethod] = useState<PaymentMethod>(purchase.paymentMethod)
  const [notes, setNotes] = useState(purchase.notes ?? '')

  const onSubmit = (event: FormEvent) => {
    event.preventDefault()
    update.mutate({ paymentMethod, notes }, { onSuccess: onDone })
  }

  return (
    <form onSubmit={onSubmit} className="mt-4 grid gap-3 border-t border-cream-200 pt-4 sm:grid-cols-2">
      <SelectField id="correct-payment" label="Forma de pago" value={paymentMethod}
        error={fieldError(update.error, 'paymentMethod')} onChange={(e) => setPaymentMethod(e.target.value as PaymentMethod)}>
        {paymentMethods.map((m) => <option key={m} value={m}>{paymentMethodLabels[m]}</option>)}
      </SelectField>
      <TextField id="correct-notes" label="Notas" maxLength={500} value={notes} error={fieldError(update.error, 'notes')}
        onChange={(e) => setNotes(e.target.value)} />
      {generalError(update.error) && <p role="alert" className="text-sm text-red-800 sm:col-span-2">{generalError(update.error)}</p>}
      <div className="sm:col-span-2">
        <Button type="submit" disabled={update.isPending}>Guardar corrección</Button>
      </div>
    </form>
  )
}

function CancelForm({ purchase, onDone }: { purchase: Purchase; onDone: () => void }) {
  const cancel = useCancelPurchase(purchase.id)
  const [reason, setReason] = useState('')
  const [confirming, setConfirming] = useState(false)

  const onSubmit = (event: FormEvent) => {
    event.preventDefault()
    if (!confirming) {
      setConfirming(true)
      return
    }
    cancel.mutate(reason, { onSuccess: onDone, onError: () => setConfirming(false) })
  }

  return (
    <form onSubmit={onSubmit} className="mt-4 space-y-3 border-t border-cream-200 pt-4">
      <p className="text-sm text-coffee-700">
        La compra no se borra: queda visible como cancelada y el último costo de sus ingredientes se recalcula.
        Si había un error, captúrala de nuevo.
      </p>
      <TextField id="cancel-reason" label="Motivo" required maxLength={300} value={reason} error={fieldError(cancel.error, 'reason')}
        onChange={(e) => { setReason(e.target.value); setConfirming(false) }} />
      {generalError(cancel.error) && <p role="alert" className="text-sm text-red-800">{generalError(cancel.error)}</p>}
      <Button type="submit" disabled={cancel.isPending} className={confirming ? 'bg-red-800 hover:bg-red-700' : ''}>
        {confirming ? `Sí, cancelar ${purchase.folio}` : 'Cancelar compra'}
      </Button>
    </form>
  )
}
