export type ExpenseCategoryType = 'operating' | 'non_operating'
export type PaymentStatus = 'pending' | 'partial' | 'paid'
export type ExpensePaymentMethod = 'cash' | 'transfer' | 'card'
export type ExpenseKind = 'regular' | 'rest_day'

export interface ExpenseCategory {
  id: string
  name: string
  type: ExpenseCategoryType
  sortOrder: number
  isActive: boolean
  // The seeded wages category ("Sueldos"): only wages have "Pagar semana".
  isWages: boolean
}

export interface ExpensePayment {
  id: string
  paidOn: string
  amount: string
  method: ExpensePaymentMethod
  fromCashRegister: boolean
  createdByName: string
  createdAt: string
}

export interface Expense {
  id: string
  number: number
  folio: string
  incurredOn: string
  categoryId: string
  categoryName: string
  categoryType: ExpenseCategoryType
  description: string
  amount: string
  paidAmount: string
  balance: string
  paymentStatus: PaymentStatus
  personId: string | null
  payee: string | null
  supplierId: string | null
  supplierName: string | null
  kind: ExpenseKind
  fromCashMovement: boolean
  recurringExpenseId: string | null
  period: string | null
  notes: string | null
  status: 'confirmed' | 'cancelled'
  createdAt: string
  createdByName: string
  cancelledAt: string | null
  cancelledByName: string | null
  cancelReason: string | null
  payments: ExpensePayment[]
}

export interface ExpenseSummary {
  id: string
  folio: string
  incurredOn: string
  categoryName: string
  categoryType: ExpenseCategoryType
  description: string
  personId: string | null
  payee: string | null
  amount: string
  balance: string
  paymentStatus: PaymentStatus
  kind: ExpenseKind
  status: 'confirmed' | 'cancelled'
}

export interface PayeeBalance {
  personId: string
  payee: string
  owed: string
  pendingCount: number
  oldestIncurredOn: string
}

// A week (Monday to Sunday) with unpaid wages and no rest day yet.
export interface RestDayWeek {
  weekStart: string
  weekEnd: string
  daysWorked: number
  dailyRate: string | null
  suggestedRestDay: string | null
  inProgress: boolean
}

export interface PayeeWeeks {
  personId: string
  payee: string
  owed: string
  weeks: RestDayWeek[]
}

export interface PaymentInput {
  idempotencyKey: string
  amount: string | null
  paidOn: string | null
  method: ExpensePaymentMethod
  fromCashRegister: boolean
}

export const paymentStatusLabels: Record<PaymentStatus, string> = { pending: 'Por pagar', partial: 'Pagado en parte', paid: 'Pagado' }
export const expenseMethodLabels: Record<ExpensePaymentMethod, string> = { cash: 'Efectivo', transfer: 'Transferencia', card: 'Tarjeta' }
export const categoryTypeLabels: Record<ExpenseCategoryType, string> = { operating: 'Operativo', non_operating: 'No operativo' }
