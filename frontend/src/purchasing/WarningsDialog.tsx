import type { Ingredient } from '../catalog/types'
import { Button } from '../components/Button'
import type { PurchaseWarning } from './types'
import { warningText } from './warningText'

export function WarningsDialog({
  warnings,
  ingredients,
  saving,
  onConfirm,
  onReview,
}: {
  warnings: PurchaseWarning[]
  ingredients: Ingredient[]
  saving: boolean
  onConfirm: () => void
  onReview: () => void
}) {
  return (
    <div className="fixed inset-0 z-20 flex items-end justify-center bg-ink/40 p-4 sm:items-center">
      <div role="alertdialog" aria-modal="true" aria-labelledby="warnings-title"
        className="w-full max-w-md rounded-2xl bg-white p-5 shadow-xl">
        <h2 id="warnings-title" className="text-lg font-semibold text-coffee-800">Revisa antes de guardar</h2>
        <ul className="mt-3 space-y-2 text-sm text-coffee-800">
          {warnings.map((w, index) => <li key={index} className="rounded-lg bg-cream-100 p-3">{warningText(w, ingredients)}</li>)}
        </ul>
        <div className="mt-4 flex flex-col gap-2 sm:flex-row-reverse">
          <Button type="button" onClick={onConfirm} disabled={saving}>{saving ? 'Guardando…' : 'Guardar de todos modos'}</Button>
          <Button type="button" variant="ghost" onClick={onReview}>Revisar</Button>
        </div>
      </div>
    </div>
  )
}
