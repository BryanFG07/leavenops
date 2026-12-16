import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { Expense, ExpenseCategory, ExpenseCategoryType, ExpenseKind, ExpenseSummary, PayeeBalance, PayeeWeeks, PaymentInput } from './types'

export const expenseKeys = {
  all: ['expenses'] as const,
  categories: ['expense-categories'] as const,
  list: (from: string, to: string) => ['expenses', 'list', from, to] as const,
  detail: (id: string) => ['expenses', 'detail', id] as const,
  pending: (from: string, to: string) => ['expenses', 'pending', from, to] as const,
  balances: ['expenses', 'balances'] as const,
  weeks: (personId: string) => ['expenses', 'weeks', personId] as const,
}

export function useExpenseCategories() {
  return useQuery({ queryKey: expenseKeys.categories, queryFn: () => api<ExpenseCategory[]>('/api/expense-categories') })
}

export function useExpenses(from: string, to: string) {
  return useQuery({ queryKey: expenseKeys.list(from, to), queryFn: () => api<ExpenseSummary[]>(`/api/expenses?from=${from}&to=${to}`) })
}

// Pending and partly paid expenses in the range, oldest first, for the "Pendientes" section.
export function usePendingExpenses(from: string, to: string) {
  return useQuery({
    queryKey: expenseKeys.pending(from, to),
    queryFn: async () => {
      const [pending, partial] = await Promise.all([
        api<ExpenseSummary[]>(`/api/expenses?from=${from}&to=${to}&status=confirmed&paymentStatus=pending`),
        api<ExpenseSummary[]>(`/api/expenses?from=${from}&to=${to}&status=confirmed&paymentStatus=partial`),
      ])
      return [...pending, ...partial].sort((a, b) => a.incurredOn.localeCompare(b.incurredOn))
    },
  })
}

export function useExpense(id: string | undefined) {
  return useQuery({ queryKey: expenseKeys.detail(id ?? ''), queryFn: () => api<Expense>(`/api/expenses/${id}`), enabled: !!id })
}

export function useBalances() {
  return useQuery({ queryKey: expenseKeys.balances, queryFn: () => api<PayeeBalance[]>('/api/expenses/balances') })
}

export function usePayeeWeeks(personId: string) {
  return useQuery({
    queryKey: expenseKeys.weeks(personId),
    queryFn: () => api<PayeeWeeks>(`/api/expenses/weeks?personId=${personId}`),
  })
}

function useInvalidate() {
  const queryClient = useQueryClient()
  return () => {
    queryClient.invalidateQueries({ queryKey: expenseKeys.all })
    queryClient.invalidateQueries({ queryKey: ['cash-sessions'] })
  }
}

export interface RecordExpenseInput {
  idempotencyKey: string
  incurredOn: string
  categoryId: string
  description: string
  amount: string | null
  personId: string | null
  kind: ExpenseKind
  notes: string | null
  payment: PaymentInput | null
  recurringExpenseId?: string | null
}

export function useRecordExpense() {
  const invalidate = useInvalidate()
  return useMutation({
    mutationFn: (body: RecordExpenseInput) => api<Expense>('/api/expenses', { method: 'POST', body }),
    onSuccess: invalidate,
  })
}

export function useAddPayment(id: string) {
  const invalidate = useInvalidate()
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: PaymentInput) => api<Expense>(`/api/expenses/${id}/payments`, { method: 'POST', body }),
    onSuccess: (expense) => {
      queryClient.setQueryData(expenseKeys.detail(id), expense)
      invalidate()
    },
  })
}

// Changes who an expense is paid to (and its "Le debes" with it).
export function useChangeExpensePerson(id: string) {
  const invalidate = useInvalidate()
  const queryClient = useQueryClient()
  return useMutation({
    // An empty id is "No aplica": the expense no longer has a person.
    mutationFn: (personId: string) =>
      api<Expense>(`/api/expenses/${id}`, { method: 'PATCH', body: personId ? { personId } : { clearPerson: true } }),
    onSuccess: (expense) => {
      queryClient.setQueryData(expenseKeys.detail(id), expense)
      invalidate()
    },
  })
}

export function useCancelExpense(id: string) {
  const invalidate = useInvalidate()
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (reason: string) => api<Expense>(`/api/expenses/${id}/cancel`, { method: 'POST', body: { reason } }),
    onSuccess: (expense) => {
      queryClient.setQueryData(expenseKeys.detail(id), expense)
      invalidate()
    },
  })
}

export function usePayBalance() {
  const invalidate = useInvalidate()
  return useMutation({
    mutationFn: (body: PaymentInput & { personId: string }) =>
      api<{ paid: string; owed: string }>('/api/expenses/pay-balance', { method: 'POST', body }),
    onSuccess: invalidate,
  })
}

export function useSaveExpenseCategory() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, ...body }: { id?: string; name: string; type: ExpenseCategoryType }) =>
      id
        ? api<ExpenseCategory>(`/api/expense-categories/${id}`, { method: 'PUT', body })
        : api<ExpenseCategory>('/api/expense-categories', { method: 'POST', body }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: expenseKeys.categories }),
  })
}

export function useSetExpenseCategoryActive() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, isActive }: { id: string; isActive: boolean }) =>
      api<ExpenseCategory>(`/api/expense-categories/${id}/active`, { method: 'PATCH', body: { isActive } }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: expenseKeys.categories }),
  })
}

export function useConvertMovement() {
  const invalidate = useInvalidate()
  return useMutation({
    mutationFn: ({ movementId, categoryId, personId }: { movementId: string; categoryId: string; personId?: string | null }) =>
      api<Expense>(`/api/cash-movements/${movementId}/expense`, { method: 'POST', body: { categoryId, personId: personId ?? null } }),
    onSuccess: invalidate,
  })
}
