// The API sends money, costs and quantities as strings; these helpers only format them for display.
const money = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })
const quantity = new Intl.NumberFormat('es-MX', { maximumFractionDigits: 3 })
const longDate = new Intl.DateTimeFormat('es-MX', { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' })

export function toNumber(value: string | number | null | undefined): number {
  if (value === null || value === undefined || value === '') return Number.NaN
  return typeof value === 'number' ? value : Number(value)
}

export function formatMoney(value: string | number | null | undefined): string {
  const n = toNumber(value)
  return Number.isFinite(n) ? money.format(n) : '—'
}

export function formatQuantity(value: string | number | null | undefined, unitCode?: string): string {
  const n = toNumber(value)
  if (!Number.isFinite(n)) return '—'
  return unitCode ? `${quantity.format(n)} ${unitLabel(unitCode)}` : quantity.format(n)
}

// Dates come as "yyyy-MM-dd" (local business date), so they are formatted without time zone shifts.
export function formatDate(value: string | null | undefined): string {
  if (!value) return '—'
  const [y, m, d] = value.split('-').map(Number)
  return longDate.format(new Date(Date.UTC(y, m - 1, d)))
}

const unitLabels: Record<string, string> = { kg: 'kg', g: 'g', l: 'L', ml: 'ml', pc: 'pza' }

export function unitLabel(code: string): string {
  return unitLabels[code] ?? code
}
