export type PriceType = 'retail' | 'wholesale'

export interface ProductCategory {
  id: string
  name: string
  sortOrder: number
  isActive: boolean
}

export interface Product {
  id: string
  name: string
  categoryId: string
  categoryName: string
  price: string
  wholesalePrice: string | null
  sortOrder: number
  isActive: boolean
  // "Lleva existencia": finished bread kept as available stock (E5). May be negative.
  tracksStock: boolean
  currentStock: number
}

export interface PriceHistoryEntry {
  type: PriceType
  price: string | null
  effectiveFrom: string
  changedByName: string
}

export type PaymentMethod = 'cash' | 'transfer'

export interface CashSession {
  id: string
  number: number
  folio: string
  businessDate: string
  status: 'open' | 'closed'
  openedAt: string
  openedByName: string
  openingAmount: string
  salesCount: number
  // null for the cashier while the register is open (blind count).
  cashSales: string | null
  transferSales: string
  withdrawals: string
  deposits: string
  closedAt: string | null
  closedByName: string | null
  expectedCash: string | null
  countedCash: string | null
  difference: string | null
  notes: string | null
}

export interface SalePaymentInput {
  method: PaymentMethod
  amount: string
  received: string | null
  reference: string | null
}

export interface RecordSaleInput {
  idempotencyKey: string
  isWholesale: boolean
  items: { productId: string; quantity: number }[]
  discount: string | null
  discountReason: string | null
  payments: SalePaymentInput[]
}

export interface Sale {
  id: string
  number: number
  folio: string
  cashSessionId: string
  soldAt: string
  businessDate: string
  isWholesale: boolean
  subtotal: string
  discount: string
  discountReason: string | null
  total: string
  status: 'confirmed' | 'cancelled'
  createdByName: string
  cancelledAt: string | null
  cancelledByName: string | null
  cancelReason: string | null
  items: { lineNumber: number; productId: string; productName: string; priceType: PriceType; unitPrice: string; quantity: number; amount: string }[]
  payments: { method: PaymentMethod; amount: string; received: string | null; change: string | null; reference: string | null }[]
}

export interface SaleSummary {
  id: string
  folio: string
  soldAt: string
  businessDate: string
  isWholesale: boolean
  total: string
  status: 'confirmed' | 'cancelled'
  pieces: number
  methods: PaymentMethod[]
  createdByName: string
}

export const paymentMethodLabels: Record<PaymentMethod, string> = { cash: 'Efectivo', transfer: 'Transferencia' }

export type CashMovementType = 'withdrawal' | 'deposit'

export interface CashMovement {
  id: string
  type: CashMovementType
  amount: string
  reason: string
  createdAt: string
  createdByName: string
  // Admin only: the expense recorded for this movement.
  expenseId?: string | null
}

export interface LateCancellation {
  saleId: string
  folio: string
  total: string
  cashAmount: string
  cancelledAt: string
  cancelledByName: string
  reason: string
}

export interface CashSessionDetail {
  session: CashSession
  movements: CashMovement[]
  lateCancellations: LateCancellation[]
}

export type ReportGroupBy = 'day' | 'product' | 'method'

export interface SalesReport {
  from: string
  to: string
  groupBy: ReportGroupBy
  salesCount: number
  total: string
  retailTotal: string
  wholesaleTotal: string
  cancelledCount: number
  rows: { key: string; label: string; salesCount: number; pieces: number; amount: string; retailAmount: string; wholesaleAmount: string }[]
}

export const movementTypeLabels: Record<CashMovementType, string> = { withdrawal: 'Retiro', deposit: 'Ingreso' }
