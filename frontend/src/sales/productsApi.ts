import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { PriceHistoryEntry, PriceType, Product, ProductCategory } from './types'

export const productKeys = {
  categories: ['product-categories'] as const,
  products: ['products'] as const,
  history: (id: string) => ['products', id, 'price-history'] as const,
}

export function useProductCategories() {
  return useQuery({ queryKey: productKeys.categories, queryFn: () => api<ProductCategory[]>('/api/product-categories') })
}

export function useProducts() {
  return useQuery({ queryKey: productKeys.products, queryFn: () => api<Product[]>('/api/products') })
}

export function usePriceHistory(id: string) {
  return useQuery({ queryKey: productKeys.history(id), queryFn: () => api<PriceHistoryEntry[]>(`/api/products/${id}/price-history`) })
}

function useInvalidateProducts() {
  const queryClient = useQueryClient()
  return () => {
    queryClient.invalidateQueries({ queryKey: productKeys.categories })
    queryClient.invalidateQueries({ queryKey: productKeys.products })
  }
}

export function useSaveCategory() {
  const invalidate = useInvalidateProducts()
  return useMutation({
    mutationFn: ({ id, name }: { id?: string; name: string }) =>
      id
        ? api<ProductCategory>(`/api/product-categories/${id}`, { method: 'PUT', body: { name } })
        : api<ProductCategory>('/api/product-categories', { method: 'POST', body: { name } }),
    onSuccess: invalidate,
  })
}

export function useCreateProduct() {
  const invalidate = useInvalidateProducts()
  return useMutation({
    mutationFn: (body: { name: string; categoryId: string; price: string | null; wholesalePrice: string | null }) =>
      api<Product>('/api/products', { method: 'POST', body }),
    onSuccess: invalidate,
  })
}

export function useUpdateProduct() {
  const invalidate = useInvalidateProducts()
  return useMutation({
    mutationFn: ({ id, ...body }: { id: string; name: string; categoryId: string }) =>
      api<Product>(`/api/products/${id}`, { method: 'PUT', body }),
    onSuccess: invalidate,
  })
}

export function useSetProductPrice() {
  const invalidate = useInvalidateProducts()
  return useMutation({
    mutationFn: ({ id, type, price }: { id: string; type: PriceType; price: string | null }) =>
      api<Product>(`/api/products/${id}/price`, { method: 'POST', body: { type, price } }),
    onSuccess: invalidate,
  })
}

export function useSetCategoryPrice() {
  const invalidate = useInvalidateProducts()
  return useMutation({
    mutationFn: ({ id, type, price }: { id: string; type: PriceType; price: string | null }) =>
      api<{ updatedProducts: number }>(`/api/product-categories/${id}/price`, { method: 'POST', body: { type, price } }),
    onSuccess: invalidate,
  })
}

export function useSetStockTracking() {
  const invalidate = useInvalidateProducts()
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, tracksStock }: { id: string; tracksStock: boolean }) =>
      api<unknown>(`/api/products/${id}/stock-tracking`, { method: 'PATCH', body: { tracksStock } }),
    onSuccess: () => {
      invalidate()
      queryClient.invalidateQueries({ queryKey: ['production'] })
    },
  })
}

export function useSetActive(resource: 'products' | 'product-categories') {
  const invalidate = useInvalidateProducts()
  return useMutation({
    mutationFn: ({ id, isActive }: { id: string; isActive: boolean }) =>
      api<unknown>(`/api/${resource}/${id}/active`, { method: 'PATCH', body: { isActive } }),
    onSuccess: invalidate,
  })
}
