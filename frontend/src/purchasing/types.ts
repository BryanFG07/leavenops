export type PaymentMethod = 'cash' | 'transfer' | 'card'
export type PurchaseStatus = 'confirmed' | 'cancelled'

export interface PurchaseItem {
  id: string
  lineNumber: number
  ingredientId: string
  ingredientName: string
  baseUnitCode: string
  packageId: string | null
  brand: string | null
  packageName: string
  packageSize: string
  unitId: string
  unitCode: string
  isBulk: boolean
  packageCount: string
  amount: string
  baseQuantity: string
  unitCost: string
  packagePrice: string
}

export interface Purchase {
  id: string
  number: number
  folio: string
  purchasedOn: string
  supplierId: string
  supplierName: string
  paymentMethod: PaymentMethod
  total: string
  status: PurchaseStatus
  notes: string | null
  createdAt: string
  createdByName: string
  cancelledAt: string | null
  cancelledByName: string | null
  cancelReason: string | null
  items: PurchaseItem[]
}

export interface PurchaseSummary {
  id: string
  number: number
  folio: string
  purchasedOn: string
  supplierId: string
  supplierName: string
  paymentMethod: PaymentMethod
  total: string
  status: PurchaseStatus
  itemCount: number
}

export interface PurchaseList {
  items: PurchaseSummary[]
  page: number
  pageSize: number
  totalCount: number
  periodTotal: string
}

export interface PurchaseWarning {
  code: 'price_change' | 'possible_duplicate'
  lineNumber: number | null
  ingredientId: string | null
  previousUnitCost: string | null
  unitCost: string | null
  purchaseId: string | null
  folio: string | null
}

export const paymentMethodLabels: Record<PaymentMethod, string> = {
  cash: 'Efectivo',
  transfer: 'Transferencia',
  card: 'Tarjeta',
}

export const paymentMethods = Object.keys(paymentMethodLabels) as PaymentMethod[]
