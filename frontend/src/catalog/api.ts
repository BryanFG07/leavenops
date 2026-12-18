import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { Ingredient, Package, Supplier, Unit } from './types'

export const catalogKeys = {
  units: ['units'] as const,
  ingredients: ['ingredients'] as const,
  ingredient: (id: string) => ['ingredients', id] as const,
  suppliers: ['suppliers'] as const,
  packages: (ingredientId?: string) => ['packages', ingredientId ?? 'all'] as const,
}

export function useUnits() {
  return useQuery({ queryKey: catalogKeys.units, queryFn: () => api<Unit[]>('/api/units'), staleTime: Infinity })
}

export function useIngredients() {
  return useQuery({ queryKey: catalogKeys.ingredients, queryFn: () => api<Ingredient[]>('/api/ingredients') })
}

export function useIngredient(id: string) {
  return useQuery({ queryKey: catalogKeys.ingredient(id), queryFn: () => api<Ingredient>(`/api/ingredients/${id}`) })
}

export function useSuppliers() {
  return useQuery({ queryKey: catalogKeys.suppliers, queryFn: () => api<Supplier[]>('/api/suppliers') })
}

export function usePackages(ingredientId: string | undefined) {
  return useQuery({
    queryKey: catalogKeys.packages(ingredientId),
    queryFn: () => api<Package[]>(`/api/packages?ingredientId=${ingredientId}&active=true`),
    enabled: Boolean(ingredientId),
  })
}

export interface IngredientInput {
  name: string
  category: string
  baseUnitId: string
  isStockable: boolean
  minStock: string | null
  notes: string
}

export function useSaveIngredient() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, ...body }: IngredientInput & { id?: string }) =>
      id
        ? api<Ingredient>(`/api/ingredients/${id}`, { method: 'PUT', body })
        : api<Ingredient>('/api/ingredients', { method: 'POST', body }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: catalogKeys.ingredients }),
  })
}

export interface SupplierInput {
  name: string
  phone: string
  notes: string
}

export function useSaveSupplier() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, ...body }: SupplierInput & { id?: string }) =>
      id
        ? api<Supplier>(`/api/suppliers/${id}`, { method: 'PUT', body })
        : api<Supplier>('/api/suppliers', { method: 'POST', body }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: catalogKeys.suppliers }),
  })
}

export interface PackageInput {
  ingredientId: string
  name: string
  brand: string
  size: string | null
  unitId: string
  isBulk: boolean
}

export function useCreatePackage() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: PackageInput) => api<Package>('/api/packages', { method: 'POST', body }),
    onSuccess: (pkg) => queryClient.invalidateQueries({ queryKey: catalogKeys.packages(pkg.ingredientId) }),
  })
}

export function useSetActive(resource: 'ingredients' | 'suppliers' | 'packages') {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, isActive }: { id: string; isActive: boolean }) =>
      api<unknown>(`/api/${resource}/${id}/active`, { method: 'PATCH', body: { isActive } }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: [resource] }),
  })
}
