import type { Ingredient } from '../catalog/types'
import { formatMoney, unitLabel } from '../lib/format'
import type { PurchaseWarning } from './types'

export function warningText(warning: PurchaseWarning, ingredients: Ingredient[]): string {
  if (warning.code === 'possible_duplicate') {
    return `Ya existe la compra ${warning.folio} del mismo proveedor, en la misma fecha y por el mismo total. ¿No la estás capturando dos veces?`
  }
  const ingredient = ingredients.find((i) => i.id === warning.ingredientId)
  const unit = ingredient ? `/${unitLabel(ingredient.baseUnitCode)}` : ''
  return `${ingredient?.name ?? 'Producto'} (producto ${warning.lineNumber}): ¿seguro? Ahora cuesta ${formatMoney(warning.unitCost)}${unit} y la última vez costó ${formatMoney(warning.previousUnitCost)}${unit}.`
}
