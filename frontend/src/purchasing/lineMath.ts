import type { Unit } from '../catalog/types'
import { toNumber } from '../lib/format'

export interface LineFigures {
  baseQuantity: number
  unitCost: number
  packagePrice: number
}

// Instant figures shown while capturing. Display only: the backend recalculates everything on save.
export function lineFigures(
  line: { packageCount: string; packageSize: string; amount: string; unitId: string },
  units: Unit[],
  baseUnitId: string,
): LineFigures | null {
  const unit = units.find((u) => u.id === line.unitId)
  const base = units.find((u) => u.id === baseUnitId)
  const count = toNumber(line.packageCount)
  const size = toNumber(line.packageSize)
  const amount = toNumber(line.amount)
  if (!unit || !base || unit.dimension !== base.dimension) return null
  if (!(count > 0) || !(size > 0) || !(amount > 0)) return null

  const baseQuantity = (count * size * toNumber(unit.factorToBase)) / toNumber(base.factorToBase)
  return { baseQuantity, unitCost: amount / baseQuantity, packagePrice: amount / count }
}

export function linesTotal(lines: { amount: string }[]): number {
  return lines.reduce((sum, line) => {
    const amount = toNumber(line.amount)
    return Number.isFinite(amount) ? sum + amount : sum
  }, 0)
}
