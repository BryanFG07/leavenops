import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'

export type MovementType =
  | 'opening' | 'purchase' | 'count_consumption' | 'count_surplus' | 'waste' | 'adjustment' | 'reversal' | 'production'
export type CountType = 'opening' | 'periodic'

export interface StockItem {
  ingredientId: string
  name: string
  category: string
  baseUnitCode: string
  isActive: boolean
  currentStock: string
  averageCost: string | null
  stockValue: string
  minStock: string | null
  belowMinimum: boolean
  needsReview: boolean
  hasCost: boolean
}

export interface Inventory {
  hasOpeningCount: boolean
  openingCountedOn: string | null
  totalValue: string
  items: StockItem[]
}

export interface Movement {
  id: string
  occurredOn: string
  type: MovementType
  quantity: string
  unitCost: string
  totalCost: string
  sourceType: 'purchase_item' | 'stock_count_item' | 'manual'
  sourceId: string | null
  reference: string | null
  reversesId: string | null
  isReversed: boolean
  reason: string | null
  createdByName: string
  createdAt: string
}

export interface StockCountSummary {
  id: string
  countedOn: string
  type: CountType
  itemCount: number
  createdByName: string
  createdAt: string
}

export interface StockCount {
  id: string
  countedOn: string
  type: CountType
  notes: string | null
  createdByName: string
  createdAt: string
  items: {
    ingredientId: string
    ingredientName: string
    baseUnitCode: string
    expectedQuantity: string
    countedQuantity: string
    difference: string
    unitCost: string
  }[]
}

export const movementLabels: Record<MovementType, string> = {
  opening: 'Conteo inicial',
  purchase: 'Compra',
  count_consumption: 'Consumo (conteo)',
  count_surplus: 'Sobrante (conteo)',
  waste: 'Merma',
  adjustment: 'Ajuste',
  reversal: 'Reversa',
  production: 'Producción',
}

const keys = {
  inventory: ['inventory'] as const,
  movements: (id: string) => ['inventory', 'movements', id] as const,
  counts: ['inventory', 'counts'] as const,
  count: (id: string) => ['inventory', 'counts', id] as const,
}

export function useInventory() {
  return useQuery({ queryKey: keys.inventory, queryFn: () => api<Inventory>('/api/inventory') })
}

export function useMovements(ingredientId: string) {
  return useQuery({ queryKey: keys.movements(ingredientId), queryFn: () => api<Movement[]>(`/api/inventory/${ingredientId}/movements`) })
}

export function useCounts() {
  return useQuery({ queryKey: keys.counts, queryFn: () => api<StockCountSummary[]>('/api/inventory/counts') })
}

export function useCount(id: string) {
  return useQuery({ queryKey: keys.count(id), queryFn: () => api<StockCount>(`/api/inventory/counts/${id}`) })
}

function useInvalidateInventory() {
  const queryClient = useQueryClient()
  return () => queryClient.invalidateQueries({ queryKey: keys.inventory })
}

export function useRecordMovement() {
  const invalidate = useInvalidateInventory()
  return useMutation({
    mutationFn: (body: { ingredientId: string; type: 'waste' | 'adjustment'; quantity: string | null; reason: string }) =>
      api<Movement>('/api/inventory/movements', { method: 'POST', body }),
    onSuccess: invalidate,
  })
}

export function useReverseMovement() {
  const invalidate = useInvalidateInventory()
  return useMutation({
    mutationFn: ({ id, reason }: { id: string; reason: string }) =>
      api<Movement>(`/api/inventory/movements/${id}/reverse`, { method: 'POST', body: { reason } }),
    onSuccess: invalidate,
  })
}

export function useRecordCount() {
  const invalidate = useInvalidateInventory()
  return useMutation({
    mutationFn: (body: {
      idempotencyKey: string
      type: CountType
      countedOn: string | null
      notes: string
      items: { ingredientId: string; countedQuantity: string | null }[]
    }) => api<StockCount>('/api/inventory/counts', { method: 'POST', body }),
    onSuccess: invalidate,
  })
}
