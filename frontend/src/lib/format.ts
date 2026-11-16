// The API sends money, costs and quantities as strings; these helpers only format them for display.
const money = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })
const quantity = new Intl.NumberFormat('es-MX', { maximumFractionDigits: 3 })
const time = new Intl.DateTimeFormat('es-MX', { hour: 'numeric', minute: '2-digit', timeZone: 'America/Monterrey' })
const longDate = new Intl.DateTimeFormat('es-MX', { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' })

export function toNumber(value: string | number | null | undefined): number {
  if (value === null || value === undefined) return Number.NaN
  if (typeof value === 'number') return value
  const text = normalizeDecimal(value)
  return text === '' ? Number.NaN : Number(text)
}

// What the user types in a number field, ready for the API: "2,5" -> "2.5", "" -> null.
// The API only accepts "." as the decimal separator.
export function decimalInput(value: string): string | null {
  const text = normalizeDecimal(value)
  return text === '' ? null : text
}

function normalizeDecimal(value: string): string {
  return value.trim().replace(',', '.')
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

// Time of day of a UTC timestamp, in the business time zone.
export function formatTime(value: string | null | undefined): string {
  return value ? time.format(new Date(value)) : '—'
}
