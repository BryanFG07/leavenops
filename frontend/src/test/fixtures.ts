export const adminUser = {
  id: '0192f3a1-7c4e-7b2a-9f1d-3e8c5a6b2d10',
  name: 'Ana',
  email: 'admin@leavenops.local',
  role: 'admin',
  isActive: true,
}

export const units = [
  { id: 'u-kg', code: 'kg', name: 'Kilogramo', dimension: 'mass', factorToBase: '1' },
  { id: 'u-g', code: 'g', name: 'Gramo', dimension: 'mass', factorToBase: '0.001' },
  { id: 'u-l', code: 'l', name: 'Litro', dimension: 'volume', factorToBase: '1' },
  { id: 'u-ml', code: 'ml', name: 'Mililitro', dimension: 'volume', factorToBase: '0.001' },
  { id: 'u-pc', code: 'pc', name: 'Pieza', dimension: 'count', factorToBase: '1' },
]

export const flour = {
  id: 'ing-flour',
  name: 'Harina de trigo',
  category: 'ingredient',
  baseUnitId: 'u-kg',
  baseUnitCode: 'kg',
  isStockable: true,
  minStock: null,
  lastUnitCost: '16',
  lastPurchasedOn: '2026-10-15',
  notes: null,
  isActive: true,
}

export const sesame = {
  ...flour,
  id: 'ing-sesame',
  name: 'Ajonjolí',
  category: 'topping',
  lastUnitCost: null,
  lastPurchasedOn: null,
}

export const supplier = { id: 'sup-1', name: 'Proveedor A', phone: null, notes: null, isActive: true }

export const flourSack = {
  id: 'pkg-sack',
  ingredientId: 'ing-flour',
  name: 'Costal',
  brand: 'Selecta',
  size: '25',
  unitId: 'u-kg',
  unitCode: 'kg',
  isBulk: false,
  isActive: true,
}

export const cashierUser = { ...adminUser, id: '0192f3a1-7c4e-7b2a-9f1d-3e8c5a6b2d11', name: 'Luis', email: 'cajero@leavenops.local', role: 'cashier' }
