import { formatQuantity } from '../lib/format'
import { searchKey } from '../lib/search'
import type { Package } from './types'

const compact = (value: string) => searchKey(value).replace(/\s/g, '')

// True when the name contains the size as its own number: "Bulto 25 kg" has "25 kg", "Bulto 125 kg" does not.
function nameHasSize(name: string, size: string) {
  const escaped = compact(size).replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
  return new RegExp(`(^|[^0-9.,])${escaped}`).test(compact(name))
}

// "Bulto · 25 kg · Molino A". When the name already says its size ("Bulto 25 kg"), the size is not repeated.
export function packageLabel(pkg: Pick<Package, 'name' | 'brand' | 'size' | 'unitCode' | 'isBulk'>): string {
  const size = formatQuantity(pkg.size, pkg.unitCode)
  const parts = pkg.isBulk
    ? ['A granel']
    : nameHasSize(pkg.name, size) ? [pkg.name] : [pkg.name, size]
  if (pkg.brand) parts.push(pkg.brand)
  return parts.join(' · ')
}
