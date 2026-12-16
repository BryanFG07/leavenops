import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { CashMovement, CashMovementType, CashSession, CashSessionDetail, RecordSaleInput, ReportGroupBy, Sale, SalesReport, SaleSummary } from './types'

export const salesKeys = {
  currentSession: ['cash-sessions', 'current'] as const,
  sales: ['sales'] as const,
  sale: (id: string) => ['sales', id] as const,
}

// null when no register is open (the API answers 204).
export function useCurrentCashSession() {
  return useQuery({
    queryKey: salesKeys.currentSession,
    queryFn: async () => (await api<CashSession | null>('/api/cash-sessions/current')) ?? null,
  })
}

export function useOpenCashSession() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (openingAmount: string | null) =>
      api<CashSession>('/api/cash-sessions', { method: 'POST', body: { openingAmount } }),
    onSuccess: (session) => {
      queryClient.setQueryData(salesKeys.currentSession, session)
      queryClient.invalidateQueries({ queryKey: salesKeys.sales })
    },
  })
}

export function useRecordSale() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: RecordSaleInput) => api<Sale>('/api/sales', { method: 'POST', body }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: salesKeys.currentSession })
      queryClient.invalidateQueries({ queryKey: salesKeys.sales })
      // The sale took pieces of bread that tracks stock (E5).
      queryClient.invalidateQueries({ queryKey: ['products'] })
      queryClient.invalidateQueries({ queryKey: ['production'] })
    },
  })
}

export function useSales() {
  return useQuery({ queryKey: salesKeys.sales, queryFn: () => api<SaleSummary[]>('/api/sales') })
}

export function useSale(id: string) {
  return useQuery({ queryKey: salesKeys.sale(id), queryFn: () => api<Sale>(`/api/sales/${id}`) })
}

function useInvalidateSales() {
  const queryClient = useQueryClient()
  return () => {
    queryClient.invalidateQueries({ queryKey: ['cash-sessions'] })
    queryClient.invalidateQueries({ queryKey: salesKeys.sales })
    queryClient.invalidateQueries({ queryKey: ['reports'] })
    // A cancellation returns the pieces the sale took (E5).
    queryClient.invalidateQueries({ queryKey: ['products'] })
    queryClient.invalidateQueries({ queryKey: ['production'] })
  }
}

export function useCancelSale(id: string) {
  const invalidate = useInvalidateSales()
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (reason: string) => api<Sale>(`/api/sales/${id}/cancel`, { method: 'POST', body: { reason } }),
    onSuccess: (sale) => {
      queryClient.setQueryData(salesKeys.sale(id), sale)
      invalidate()
    },
  })
}

export function useCashMovements(sessionId: string | undefined) {
  return useQuery({
    queryKey: ['cash-sessions', sessionId, 'movements'],
    queryFn: () => api<CashMovement[]>(`/api/cash-sessions/${sessionId}/movements`),
    enabled: !!sessionId,
  })
}

export function useAddCashMovement(sessionId: string) {
  const invalidate = useInvalidateSales()
  return useMutation({
    mutationFn: (body: { type: CashMovementType; amount: string | null; reason: string }) =>
      api<CashMovement>(`/api/cash-sessions/${sessionId}/movements`, { method: 'POST', body }),
    onSuccess: invalidate,
  })
}

export function useCloseCashSession(sessionId: string) {
  const invalidate = useInvalidateSales()
  return useMutation({
    mutationFn: (body: { countedCash: string | null; notes: string | null }) =>
      api<CashSession>(`/api/cash-sessions/${sessionId}/close`, { method: 'POST', body }),
    onSuccess: invalidate,
  })
}

export function useCashSessionNotes(sessionId: string) {
  const invalidate = useInvalidateSales()
  return useMutation({
    mutationFn: (notes: string) => api<CashSession>(`/api/cash-sessions/${sessionId}/notes`, { method: 'PATCH', body: { notes } }),
    onSuccess: invalidate,
  })
}

export function useCashSessions(from: string, to: string) {
  return useQuery({
    queryKey: ['cash-sessions', 'history', from, to],
    queryFn: () => api<CashSession[]>(`/api/cash-sessions?from=${from}&to=${to}`),
  })
}

export function useCashSessionDetail(id: string) {
  return useQuery({ queryKey: ['cash-sessions', id, 'detail'], queryFn: () => api<CashSessionDetail>(`/api/cash-sessions/${id}`) })
}

export function useSalesReport(params: { from: string; to: string; groupBy: ReportGroupBy; wholesale: '' | 'true' | 'false' }) {
  const query = new URLSearchParams({ from: params.from, to: params.to, groupBy: params.groupBy })
  if (params.wholesale) query.set('wholesale', params.wholesale)
  return useQuery({
    queryKey: ['reports', 'sales', params],
    queryFn: () => api<SalesReport>(`/api/reports/sales?${query}`),
  })
}
