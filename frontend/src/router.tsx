import { createBrowserRouter, Outlet } from 'react-router'
import { RequireAuth } from './auth/RequireAuth'
import { IngredientDetailPage } from './catalog/IngredientDetailPage'
import { IngredientsPage } from './catalog/IngredientsPage'
import { SuppliersPage } from './catalog/SuppliersPage'
import { CountDetailPage, CountsPage } from './inventory/CountsPage'
import { ExpenseCategoriesPage } from './expenses/CategoriesPage'
import { ExpenseDetailPage } from './expenses/ExpenseDetailPage'
import { ExpenseReportsPage } from './expenses/ExpenseReportsPage'
import { ExpensesPage } from './expenses/ExpensesPage'
import { RecurringPage } from './expenses/RecurringPage'
import { NewExpensePage } from './expenses/NewExpensePage'
import { PeoplePage } from './expenses/PeoplePage'
import { IngredientStockPage } from './inventory/IngredientStockPage'
import { NewCountPage } from './inventory/NewCountPage'
import { StockPage } from './inventory/StockPage'
import { CashPage } from './sales/CashPage'
import { ProductionPage } from './production/ProductionPage'
import { ProductsPage } from './sales/ProductsPage'
import { RecipePage } from './recipes/RecipePage'
import { CashSessionDetailPage, ReportsPage } from './sales/ReportsPage'
import { SellPage } from './sales/SellPage'
import { SaleDetailPage, TodaySalesPage } from './sales/TodaySalesPage'
import { NewPurchasePage } from './purchasing/NewPurchasePage'
import { PurchaseDetailPage } from './purchasing/PurchaseDetailPage'
import { PurchasesPage } from './purchasing/PurchasesPage'
import { AppLayout } from './layouts/AppLayout'
import { ComingSoonPage } from './pages/ComingSoonPage'
import { HomePage } from './pages/HomePage'
import { LoginPage } from './pages/LoginPage'
import { UsersPage } from './pages/UsersPage'

export const routes = [
  { path: '/login', element: <LoginPage /> },
  {
    element: (
      <RequireAuth>
        <AppLayout />
      </RequireAuth>
    ),
    children: [
      { index: true, element: <HomePage /> },
      {
        path: 'ventas',
        children: [
          { index: true, element: <SellPage /> },
          { path: 'hoy', element: <TodaySalesPage /> },
          { path: 'hoy/:id', element: <SaleDetailPage /> },
          { path: 'caja', element: <CashPage /> },
          { path: 'produccion', element: <ProductionPage /> },
          { path: 'productos', element: <RequireAuth role="admin"><ProductsPage /></RequireAuth> },
          { path: 'productos/:id/receta', element: <RequireAuth role="admin"><RecipePage /></RequireAuth> },
        ],
      },
      {
        path: 'compras',
        element: <RequireAuth role="admin"><Outlet /></RequireAuth>,
        children: [
          { index: true, element: <PurchasesPage /> },
          { path: 'nueva', element: <NewPurchasePage /> },
          { path: ':id', element: <PurchaseDetailPage /> },
          { path: 'ingredientes', element: <IngredientsPage /> },
          { path: 'ingredientes/:id', element: <IngredientDetailPage /> },
          { path: 'proveedores', element: <SuppliersPage /> },
        ],
      },
      {
        path: 'inventario',
        element: <RequireAuth role="admin"><Outlet /></RequireAuth>,
        children: [
          { index: true, element: <StockPage /> },
          { path: 'conteos', element: <CountsPage /> },
          { path: 'conteos/nuevo', element: <NewCountPage /> },
          { path: 'conteos/:id', element: <CountDetailPage /> },
          { path: ':id', element: <IngredientStockPage /> },
        ],
      },
      {
        path: 'gastos',
        element: <RequireAuth role="admin"><Outlet /></RequireAuth>,
        children: [
          { index: true, element: <ExpensesPage /> },
          { path: 'nuevo', element: <NewExpensePage /> },
          { path: 'categorias', element: <ExpenseCategoriesPage /> },
          { path: 'recurrentes', element: <RecurringPage /> },
          { path: 'personas', element: <PeoplePage /> },
          { path: 'consultas', element: <ExpenseReportsPage /> },
          { path: ':id', element: <ExpenseDetailPage /> },
        ],
      },
      {
        path: 'reportes',
        element: <RequireAuth role="admin"><Outlet /></RequireAuth>,
        children: [
          { index: true, element: <ReportsPage /> },
          { path: 'cortes/:id', element: <CashSessionDetailPage /> },
        ],
      },
      { path: 'usuarios', element: <RequireAuth role="admin"><UsersPage /></RequireAuth> },
      { path: '*', element: <ComingSoonPage title="Página no encontrada" /> },
    ],
  },
]

export const router = createBrowserRouter(routes)
