import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import { productKeys } from '../sales/productsApi'

export type WasteReason = 'stale' | 'burnt' | 'gift' | 'staff' | 'other'

export const wasteReasonLabels: Record<WasteReason, string> = {
  stale: 'Duro o viejo',
  burnt: 'Quemado o mal hecho',
  gift: 'Regalo o cortesía',
  staff: 'Consumo interno',
  other: 'Otro',
}

export type ProductMovementType = 'production' | 'sale' | 'sale_cancel' | 'waste' | 'reversal'

export interface ProductMovement {
  id: string
  productId: string
  productName: string
  businessDate: string
  type: ProductMovementType
  quantity: number
  wasteReason: WasteReason | null
  notes: string | null
  unitPrice: string | null
  saleId: string | null
  reversesId: string | null
  isReversed: boolean
  createdById: string
  createdByName: string
  createdAt: string
  // E6: version of the recipe a production used; its ingredient cost (admin only); and, only in the answer
  // to a new production, the ingredients it left below zero.
  recipeVersion?: number | null
  ingredientsCost?: string | null
  shortIngredients?: string[] | null
}

export interface ProductStock {
  productId: string
  name: string
  categoryName: string
  isActive: boolean
  price: string
  produced: number
  sold: number
  waste: number
  available: number
}

export interface ProductStockDay {
  date: string
  items: ProductStock[]
}

export const productionKeys = {
  all: ['production'] as const,
  stock: ['production', 'stock'] as const,
  movements: ['production', 'movements'] as const,
}

export function useProductStock() {
  return useQuery({ queryKey: productionKeys.stock, queryFn: () => api<ProductStockDay>('/api/product-stock') })
}

export function useProductMovements() {
  return useQuery({ queryKey: productionKeys.movements, queryFn: () => api<ProductMovement[]>('/api/product-movements') })
}

// Every change moves the stock shown here and the "quedan N" in Vender.
function useInvalidateStock() {
  const queryClient = useQueryClient()
  return () => {
    queryClient.invalidateQueries({ queryKey: productionKeys.all })
    queryClient.invalidateQueries({ queryKey: productKeys.products })
    // A production or its reversal moves the ingredients of its recipe.
    queryClient.invalidateQueries({ queryKey: ['inventory'] })
  }
}

export function useRecordProduction() {
  const invalidate = useInvalidateStock()
  return useMutation({
    mutationFn: (body: { idempotencyKey: string; items: { productId: string; quantity: number }[] }) =>
      api<ProductMovement[]>('/api/product-movements/production', { method: 'POST', body }),
    onSuccess: invalidate,
  })
}

export function useRecordWaste() {
  const invalidate = useInvalidateStock()
  return useMutation({
    mutationFn: (body: { idempotencyKey: string; productId: string; quantity: number; reason: WasteReason; notes: string | null }) =>
      api<ProductMovement[]>('/api/product-movements/waste', { method: 'POST', body }),
    onSuccess: invalidate,
  })
}

export function useReverseProductMovement() {
  const invalidate = useInvalidateStock()
  return useMutation({
    mutationFn: (id: string) =>
      api<ProductMovement>(`/api/product-movements/${id}/reverse`, { method: 'POST', body: { notes: null } }),
    onSuccess: invalidate,
  })
}
