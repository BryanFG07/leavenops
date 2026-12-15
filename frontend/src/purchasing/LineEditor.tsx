import { usePackages } from '../catalog/api'
import type { Ingredient, Package, Unit } from '../catalog/types'
import { NumberField, SelectField, TextField } from '../components/Field'
import { formatMoney, formatQuantity, unitLabel } from '../lib/format'
import type { LineDraft } from './draft'
import { IngredientPicker } from './IngredientPicker'
import { lineFigures } from './lineMath'

export function LineEditor({
  index,
  line,
  ingredients,
  units,
  errorFor,
  onChange,
  onRemove,
}: {
  index: number
  line: LineDraft
  ingredients: Ingredient[]
  units: Unit[]
  errorFor: (field: string) => string | undefined
  onChange: (line: LineDraft) => void
  onRemove: () => void
}) {
  const ingredient = ingredients.find((i) => i.id === line.ingredientId)
  const packages = usePackages(ingredient?.id)
  const baseUnit = units.find((u) => u.id === ingredient?.baseUnitId)
  const compatible = units.filter((u) => u.dimension === baseUnit?.dimension)
  const figures = ingredient ? lineFigures(line, units, ingredient.baseUnitId) : null
  const set = (patch: Partial<LineDraft>) => onChange({ ...line, ...patch })
  const id = (field: string) => `line-${index}-${field}`

  const pickIngredient = (picked: Ingredient | null) =>
    set({
      ingredientId: picked?.id ?? '',
      unitId: picked?.baseUnitId ?? '',
      packageId: null,
      packageName: '',
      brand: '',
      packageSize: '',
      isBulk: false,
    })

  const pickPackage = (pkg: Package) =>
    set({
      packageId: pkg.id,
      packageName: pkg.name,
      brand: pkg.brand ?? '',
      packageSize: pkg.size,
      unitId: pkg.unitId,
      isBulk: pkg.isBulk,
      savePackage: false,
    })

  // Editing a presentation field by hand detaches the line from the saved package.
  const editPresentation = (patch: Partial<LineDraft>) => set({ ...patch, packageId: null })

  return (
    <fieldset className="rounded-2xl border border-cream-200 bg-white p-4" aria-label={`Producto ${index + 1}`}>
      <div className="mb-3 flex items-center justify-between">
        <legend className="text-sm font-semibold text-coffee-600">Producto {index + 1}</legend>
        <button type="button" onClick={onRemove} className="text-sm text-coffee-600 underline-offset-4 hover:underline">
          Quitar
        </button>
      </div>

      <IngredientPicker id={id('ingredient')} ingredients={ingredients} selected={ingredient}
        error={errorFor('ingredientId')} onSelect={pickIngredient} />

      {ingredient && (
        <div className="mt-3 space-y-3">
          {packages.data && packages.data.length > 0 && (
            <div className="flex flex-wrap gap-2" aria-label="Presentaciones guardadas">
              {packages.data.map((pkg) => (
                <button key={pkg.id} type="button" onClick={() => pickPackage(pkg)}
                  aria-pressed={line.packageId === pkg.id}
                  className={`rounded-full border px-3 py-1.5 text-sm ${
                    line.packageId === pkg.id ? 'border-coffee-800 bg-coffee-800 text-cream-50' : 'border-cream-300 bg-white text-coffee-800'
                  }`}>
                  {pkg.isBulk ? `A granel${pkg.brand ? ` ${pkg.brand}` : ''}` : `${pkg.name} ${formatQuantity(pkg.size, pkg.unitCode)}${pkg.brand ? ` ${pkg.brand}` : ''}`}
                </button>
              ))}
            </div>
          )}

          <label className="flex items-center gap-2 text-sm text-coffee-800">
            <input type="checkbox" checked={line.isBulk}
              onChange={(e) => editPresentation({ isBulk: e.target.checked, packageSize: e.target.checked ? '1' : line.packageSize })} />
            A granel (capturas el peso)
          </label>

          <div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
            {!line.isBulk && (
              <>
                <TextField id={id('name')} label="Presentación" placeholder="Costal" value={line.packageName} required maxLength={60}
                  error={errorFor('packageName')} onChange={(e) => editPresentation({ packageName: e.target.value })} />
                <NumberField id={id('size')} label="Contenido" decimals={3} max={100000} required value={line.packageSize}
                  error={errorFor('packageSize')} onChange={(e) => editPresentation({ packageSize: e.target.value })} />
              </>
            )}
            <SelectField id={id('unit')} label="Unidad" value={line.unitId} error={errorFor('unitId')}
              onChange={(e) => editPresentation({ unitId: e.target.value })}>
              {compatible.map((u) => <option key={u.id} value={u.id}>{unitLabel(u.code)}</option>)}
            </SelectField>
            <TextField id={id('brand')} label="Marca (opcional)" value={line.brand} maxLength={60} error={errorFor('brand')}
              onChange={(e) => editPresentation({ brand: e.target.value })} />
            <NumberField id={id('count')} label={line.isBulk ? 'Cantidad' : 'Cuántos'} decimals={3} max={100000} required
              value={line.packageCount} error={errorFor('packageCount')} onChange={(e) => set({ packageCount: e.target.value })} />
            <NumberField id={id('amount')} label="Importe del ticket" required value={line.amount}
              error={errorFor('amount')} onChange={(e) => set({ amount: e.target.value })} />
          </div>

          {figures && baseUnit && (
            <p className="rounded-lg bg-cream-50 px-3 py-2 text-sm text-coffee-800" data-testid={`line-${index}-figures`}>
              {formatQuantity(figures.baseQuantity, baseUnit.code)} · {formatMoney(figures.unitCost)}/{unitLabel(baseUnit.code)}
              {!line.isBulk && ` · ${formatMoney(figures.packagePrice)} c/u`}
            </p>
          )}

          {!line.packageId && !line.isBulk && line.packageName.trim() !== '' && (
            <label className="flex items-center gap-2 text-sm text-coffee-700">
              <input type="checkbox" checked={line.savePackage} onChange={(e) => set({ savePackage: e.target.checked })} />
              Guardar esta presentación para la próxima
            </label>
          )}
        </div>
      )}
    </fieldset>
  )
}
