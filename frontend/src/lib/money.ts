// Sale math in whole cents, so adding prices never drifts like binary floats do.
// The server recalculates everything; these figures are only what the screen shows.
export function toCents(value: string | number | null | undefined): number {
  if (value === null || value === undefined) return Number.NaN
  const text = typeof value === 'number' ? String(value) : value.trim().replace(',', '.')
  if (text === '' || !/^\d+(\.\d{0,2})?$/.test(text)) return Number.NaN
  return Math.round(Number(text) * 100)
}

// Cents back to the API format: 1250 -> "12.50".
export function centsToAmount(cents: number): string {
  return (cents / 100).toFixed(2)
}
