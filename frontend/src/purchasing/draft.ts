import type { PaymentMethod } from './types'

export interface LineDraft {
  key: string
  ingredientId: string
  packageId: string | null
  packageName: string
  brand: string
  packageSize: string
  unitId: string
  isBulk: boolean
  packageCount: string
  amount: string
  savePackage: boolean
}

export interface PurchaseDraft {
  idempotencyKey: string
  purchasedOn: string
  supplierId: string
  paymentMethod: PaymentMethod
  notes: string
  lines: LineDraft[]
}

// The unfinished purchase lives only on this device, as a convenience. Storage may be unavailable
// (private mode), so every access is guarded and the page works without it.
const DRAFT_KEY = 'leavenops.purchaseDraft.v1'
const LAST_SUPPLIER_KEY = 'leavenops.lastSupplierId'

export function loadDraft(): PurchaseDraft | null {
  try {
    const raw = localStorage.getItem(DRAFT_KEY)
    return raw ? (JSON.parse(raw) as PurchaseDraft) : null
  } catch {
    return null
  }
}

export function saveDraft(draft: PurchaseDraft) {
  try {
    localStorage.setItem(DRAFT_KEY, JSON.stringify(draft))
  } catch {
    // Ignore: the draft is optional.
  }
}

export function clearDraft() {
  try {
    localStorage.removeItem(DRAFT_KEY)
  } catch {
    // Ignore.
  }
}

export function loadLastSupplierId(): string {
  try {
    return localStorage.getItem(LAST_SUPPLIER_KEY) ?? ''
  } catch {
    return ''
  }
}

export function saveLastSupplierId(id: string) {
  try {
    localStorage.setItem(LAST_SUPPLIER_KEY, id)
  } catch {
    // Ignore.
  }
}

export function hasContent(draft: PurchaseDraft): boolean {
  return draft.lines.some((l) => l.ingredientId || l.amount || l.packageCount) || draft.notes.trim() !== ''
}

export function newKey(): string {
  return crypto.randomUUID()
}

export function emptyLine(): LineDraft {
  return {
    key: newKey(),
    ingredientId: '',
    packageId: null,
    packageName: '',
    brand: '',
    packageSize: '',
    unitId: '',
    isBulk: false,
    packageCount: '',
    amount: '',
    savePackage: false,
  }
}
