import type { Role } from '../auth/types'

export interface NavItem {
  to: string
  label: string
  icon: string
  roles: Role[]
}

// Modules of the MVP; the ones not built yet render a "coming soon" page.
export const navItems: NavItem[] = [
  { to: '/', label: 'Inicio', icon: '⌂', roles: ['admin', 'cashier'] },
  { to: '/ventas', label: 'Ventas', icon: '$', roles: ['admin', 'cashier'] },
  { to: '/compras', label: 'Compras', icon: '⊕', roles: ['admin'] },
  { to: '/inventario', label: 'Inventario', icon: '▤', roles: ['admin'] },
  { to: '/gastos', label: 'Gastos', icon: '−', roles: ['admin'] },
  { to: '/reportes', label: 'Reportes', icon: '▥', roles: ['admin'] },
  { to: '/usuarios', label: 'Usuarios', icon: '☺', roles: ['admin'] },
]

export function navItemsFor(role: Role) {
  return navItems.filter((item) => item.roles.includes(role))
}
