import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { PaymentMethod, Purchase, PurchaseList } from './types'

export interface PurchaseFilters {
  from: string
  to: string
  supplierId: string
  ingredientId: string
  page: number
}

export const purchaseKeys = {
  all: ['purchases'] as const,
  lists: ['purchases', 'list'] as const,
  list: (filters: PurchaseFilters) => ['purchases', 'list', filters] as const,
  detail: (id: string) => ['purchases', 'detail', id] as const,
}

export function usePurchases(filters: PurchaseFilters) {
  const params = new URLSearchParams()
  if (filters.from) params.set('from', filters.from)
  if (filters.to) params.set('to', filters.to)
  if (filters.supplierId) params.set('supplierId', filters.supplierId)
  if (filters.ingredientId) params.set('ingredientId', filters.ingredientId)
  params.set('page', String(filters.page))
  return useQuery({
    queryKey: purchaseKeys.list(filters),
    queryFn: () => api<PurchaseList>(`/api/purchases?${params}`),
    placeholderData: keepPreviousData,
  })
}

export function usePurchase(id: string) {
  return useQuery({ queryKey: purchaseKeys.detail(id), queryFn: () => api<Purchase>(`/api/purchases/${id}`) })
}

export interface PurchaseLineInput {
  ingredientId: string
  packageId: string | null
  packageName: string
  brand: string
  packageSize: string
  unitId: string
  isBulk: boolean
  packageCount: string
  amount: string
}

export interface RecordPurchaseInput {
  idempotencyKey: string
  purchasedOn: string
  supplierId: string
  paymentMethod: PaymentMethod
  notes: string
  items: PurchaseLineInput[]
  acknowledgeWarnings: boolean
}

export function useUpdatePurchase(id: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: { paymentMethod: PaymentMethod; notes: string }) =>
      api<Purchase>(`/api/purchases/${id}`, { method: 'PATCH', body }),
    onSuccess: (purchase) => {
      queryClient.setQueryData(purchaseKeys.detail(id), purchase)
      queryClient.invalidateQueries({ queryKey: purchaseKeys.lists })
    },
  })
}

export function useCancelPurchase(id: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (reason: string) => api<Purchase>(`/api/purchases/${id}/cancel`, { method: 'POST', body: { reason } }),
    onSuccess: (purchase) => {
      queryClient.setQueryData(purchaseKeys.detail(id), purchase)
      queryClient.invalidateQueries({ queryKey: purchaseKeys.lists })
      queryClient.invalidateQueries({ queryKey: ['ingredients'] })
    },
  })
}

export interface PriceHistoryEntry {
  purchaseId: string
  folio: string
  purchasedOn: string
  supplierName: string
  brand: string | null
  packageName: string
  packageSize: string
  unitCode: string
  isBulk: boolean
  packageCount: string
  amount: string
  baseQuantity: string
  unitCost: string
}

export function usePriceHistory(ingredientId: string) {
  return useQuery({
    queryKey: ['ingredients', ingredientId, 'price-history'],
    queryFn: () => api<PriceHistoryEntry[]>(`/api/ingredients/${ingredientId}/price-history`),
  })
}

export function useRecordPurchase() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: RecordPurchaseInput) => api<Purchase>('/api/purchases', { method: 'POST', body }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: purchaseKeys.all })
      queryClient.invalidateQueries({ queryKey: ['ingredients'] })
    },
  })
}
