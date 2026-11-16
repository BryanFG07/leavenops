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
  cashSales: string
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
