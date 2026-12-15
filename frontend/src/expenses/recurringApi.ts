import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'

export type RecurringFrequency = 'monthly' | 'weekly'

// ISO days: 1 = Monday ... 7 = Sunday.
export const weekdayNames = ['lunes', 'martes', 'miércoles', 'jueves', 'viernes', 'sábado', 'domingo']

export function scheduleLabel(t: { frequency: RecurringFrequency; dayOfMonth: number | null; dayOfWeek: number | null }) {
  return t.frequency === 'weekly' ? `Cada ${weekdayNames[(t.dayOfWeek ?? 1) - 1]}` : `Día ${t.dayOfMonth} de cada mes`
}

export interface RecurringExpense {
  id: string
  categoryId: string
  categoryName: string
  description: string
  suggestedAmount: string
  frequency: RecurringFrequency
  dayOfMonth: number | null
  dayOfWeek: number | null
  personId: string | null
  payee: string | null
  isActive: boolean
}

export interface DueRecurringExpense {
  template: RecurringExpense
  period: string
  suggestedDate: string
}

export interface ExpenseReport {
  from: string
  to: string
  groupBy: 'category' | 'month'
  operatingTotal: string
  nonOperatingTotal: string
  paid: string
  pending: string
  rows: { key: string; label: string; type: 'operating' | 'non_operating' | null; count: number; amount: string; paid: string; pending: string }[]
}

const keys = {
  templates: ['recurring-expenses'] as const,
  due: ['recurring-expenses', 'due'] as const,
}

export function useRecurringExpenses() {
  return useQuery({ queryKey: keys.templates, queryFn: () => api<RecurringExpense[]>('/api/recurring-expenses') })
}

export function useDueRecurring() {
  return useQuery({ queryKey: keys.due, queryFn: () => api<DueRecurringExpense[]>('/api/recurring-expenses/due') })
}

export function useSaveRecurring() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, ...body }: {
      id?: string; categoryId: string; description: string; suggestedAmount: string | null
      frequency: RecurringFrequency; dayOfMonth: number | null; dayOfWeek: number | null; personId: string | null
    }) =>
      id
        ? api<RecurringExpense>(`/api/recurring-expenses/${id}`, { method: 'PUT', body })
        : api<RecurringExpense>('/api/recurring-expenses', { method: 'POST', body }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: keys.templates }),
  })
}

export function useSetRecurringActive() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, isActive }: { id: string; isActive: boolean }) =>
      api<RecurringExpense>(`/api/recurring-expenses/${id}/active`, { method: 'PATCH', body: { isActive } }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: keys.templates }),
  })
}

export function useSkipRecurring() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, period }: { id: string; period: string }) =>
      api<void>(`/api/recurring-expenses/${id}/skip?period=${period}`, { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: keys.due }),
  })
}

export function useExpenseReport(from: string, to: string, groupBy: 'category' | 'month') {
  return useQuery({
    queryKey: ['expenses', 'report', from, to, groupBy],
    queryFn: () => api<ExpenseReport>(`/api/reports/expenses?from=${from}&to=${to}&groupBy=${groupBy}`),
  })
}
