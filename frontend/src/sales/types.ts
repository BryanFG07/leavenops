export type PriceType = 'retail' | 'wholesale'

export interface ProductCategory {
  id: string
  name: string
  sortOrder: number
  isActive: boolean
}

export interface Product {
  id: string
  name: string
  categoryId: string
  categoryName: string
  price: string
  wholesalePrice: string | null
  sortOrder: number
  isActive: boolean
}

export interface PriceHistoryEntry {
  type: PriceType
  price: string | null
  effectiveFrom: string
  changedByName: string
}
