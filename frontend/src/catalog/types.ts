export type Dimension = 'mass' | 'volume' | 'count'

export type IngredientCategory = 'ingredient' | 'filling' | 'topping' | 'packaging' | 'coffee' | 'other'

export interface Unit {
  id: string
  code: string
  name: string
  dimension: Dimension
  factorToBase: string
}

export interface Ingredient {
  id: string
  name: string
  category: IngredientCategory
  baseUnitId: string
  baseUnitCode: string
  isStockable: boolean
  minStock: string | null
  lastUnitCost: string | null
  lastPurchasedOn: string | null
  notes: string | null
  isActive: boolean
}

export interface Supplier {
  id: string
  name: string
  phone: string | null
  notes: string | null
  isActive: boolean
}

export interface Package {
  id: string
  ingredientId: string
  name: string
  brand: string | null
  size: string
  unitId: string
  unitCode: string
  isBulk: boolean
  isActive: boolean
}

export const categoryLabels: Record<IngredientCategory, string> = {
  ingredient: 'Ingrediente',
  filling: 'Relleno',
  topping: 'Decoración',
  packaging: 'Empaque',
  coffee: 'Cafetería',
  other: 'Otro',
}

export const categories = Object.keys(categoryLabels) as IngredientCategory[]
