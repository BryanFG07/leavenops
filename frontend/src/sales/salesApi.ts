import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { CashSession, RecordSaleInput, Sale, SaleSummary } from './types'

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
    },
  })
}

export function useSales() {
  return useQuery({ queryKey: salesKeys.sales, queryFn: () => api<SaleSummary[]>('/api/sales') })
}

export function useSale(id: string) {
  return useQuery({ queryKey: salesKeys.sale(id), queryFn: () => api<Sale>(`/api/sales/${id}`) })
}
