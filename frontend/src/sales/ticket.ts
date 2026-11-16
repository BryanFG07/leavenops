import { toCents } from '../lib/money'
import type { Product } from './types'

export interface TicketLine {
  product: Product
  quantity: number
}

// Same rule as the server (section 5.1.1): wholesale uses the wholesale price where the product has one.
export function ticketTotals(lines: TicketLine[], wholesale: boolean) {
  const priced = lines.map((l) => {
    const unitCents = toCents(wholesale && l.product.wholesalePrice ? l.product.wholesalePrice : l.product.price)
    return { ...l, unitCents, amountCents: unitCents * l.quantity }
  })
  return {
    lines: priced,
    pieces: priced.reduce((sum, l) => sum + l.quantity, 0),
    subtotalCents: priced.reduce((sum, l) => sum + l.amountCents, 0),
  }
}
