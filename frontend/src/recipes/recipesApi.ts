import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'

export interface RecipeItem {
  ingredientId: string
  ingredientName: string
  quantity: string
  unitId: string
  unitCode: string
  baseQuantity: string
  baseUnitCode: string
  unitCost: string | null
  cost: string | null
  isStockable: boolean
}

export interface Recipe {
  id: string
  productId: string
  productName: string
  version: number
  yieldPieces: number
  notes: string | null
  isCurrent: boolean
  isUsed: boolean
  createdAt: string
  createdByName: string
  price: string
  wholesalePrice: string | null
  batchCost: string
  pieceCost: string
  isComplete: boolean
  margin: string | null
  wholesaleMargin: string | null
  items: RecipeItem[]
}

export interface RecipeVersion {
  id: string
  version: number
  yieldPieces: number
  itemCount: number
  isCurrent: boolean
  createdAt: string
  retiredAt: string | null
  createdByName: string
}

export interface RecipeCost {
  productId: string
  version: number
  yieldPieces: number
  pieceCost: string
  isComplete: boolean
  margin: string | null
  wholesaleMargin: string | null
}

export interface RecipeInput {
  yieldPieces: number | null
  notes: string | null
  items: { ingredientId: string | null; quantity: string | null; unitId: string | null }[]
}

export const recipeKeys = {
  all: ['recipes'] as const,
  current: (productId: string) => ['recipes', 'product', productId] as const,
  versions: (productId: string) => ['recipes', 'versions', productId] as const,
  costs: ['recipes', 'costs'] as const,
}

// 204 (no recipe) comes back as null.
export function useRecipe(productId: string) {
  return useQuery({
    queryKey: recipeKeys.current(productId),
    queryFn: async () => (await api<Recipe | null>(`/api/products/${productId}/recipe`)) ?? null,
  })
}

export function useRecipeVersions(productId: string) {
  return useQuery({ queryKey: recipeKeys.versions(productId), queryFn: () => api<RecipeVersion[]>(`/api/products/${productId}/recipe/versions`) })
}

export function useRecipeCosts(enabled = true) {
  return useQuery({ queryKey: recipeKeys.costs, queryFn: () => api<RecipeCost[]>('/api/recipes/costs'), enabled })
}

export function useSaveRecipe(productId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: RecipeInput) => api<Recipe>(`/api/products/${productId}/recipe`, { method: 'PUT', body }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: recipeKeys.all }),
  })
}

export function useRemoveRecipe(productId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => api<unknown>(`/api/products/${productId}/recipe`, { method: 'DELETE' }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: recipeKeys.all }),
  })
}

// "0.8705" -> "87.1 %"
export function formatMargin(value: string | null): string {
  if (value === null) return '—'
  return `${(Number(value) * 100).toLocaleString('es-MX', { maximumFractionDigits: 1 })} %`
}

export function useRecipeVersion(id: string | null) {
  return useQuery({ queryKey: ['recipes', 'version', id], queryFn: () => api<Recipe>(`/api/recipes/${id}`), enabled: id !== null })
}
