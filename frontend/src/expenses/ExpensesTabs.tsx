import { NavLink } from 'react-router'

const tabs = [
  { to: '/gastos', label: 'Gastos', end: true },
  { to: '/gastos/recurrentes', label: 'Recurrentes', end: false },
  { to: '/gastos/personas', label: 'Personas', end: false },
  { to: '/gastos/categorias', label: 'Categorías', end: false },
  { to: '/gastos/consultas', label: 'Consultas', end: false },
]

export function ExpensesTabs() {
  return (
    <div className="mb-4">
      <h1 className="font-display text-3xl font-bold text-coffee-800">Gastos</h1>
      <nav aria-label="Secciones de gastos" className="mt-3 flex gap-1 overflow-x-auto rounded-xl bg-cream-100 p-1">
        {tabs.map((tab) => (
          <NavLink key={tab.to} to={tab.to} end={tab.end}
            className={({ isActive }) =>
              `flex-1 whitespace-nowrap rounded-lg px-3 py-2 text-center text-sm font-medium transition ${
                isActive ? 'bg-white text-coffee-800 shadow-sm' : 'text-coffee-600 hover:text-coffee-800'
              }`
            }>
            {tab.label}
          </NavLink>
        ))}
      </nav>
    </div>
  )
}
