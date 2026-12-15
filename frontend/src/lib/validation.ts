// Spanish text for the browser's built-in checks (required, maxLength, type="email", min/max…).
// The form does not submit while any field is invalid; the message shows under the field.
export function validityMessage(el: HTMLInputElement | HTMLSelectElement): string | undefined {
  const v = el.validity
  if (v.valid) return undefined
  if (v.customError) return el.validationMessage
  if (v.valueMissing) return 'Este campo es obligatorio.'
  if (v.typeMismatch) return el.type === 'email' ? 'Escribe un correo válido.' : 'El formato no es válido.'
  if (v.patternMismatch) return el.inputMode === 'decimal' ? 'Escribe un número válido.' : 'El formato no es válido.'
  if (v.tooLong) return `Máximo ${(el as HTMLInputElement).maxLength} caracteres.`
  if (v.tooShort) return `Debe tener al menos ${(el as HTMLInputElement).minLength} caracteres.`
  if (v.rangeUnderflow) return el.type === 'date' ? 'La fecha es demasiado antigua.' : 'El valor es demasiado pequeño.'
  if (v.rangeOverflow) return el.type === 'date' ? 'La fecha no puede ser futura.' : 'El valor es demasiado grande.'
  if (v.badInput) return el.type === 'date' ? 'Escribe una fecha válida.' : 'Escribe un número válido.'
  return 'Revisa este campo.'
}

// What a number field accepts while typing: digits and one decimal separator ("," or "."), up to
// `decimals` decimals. Letters, signs and anything else are dropped.
export function sanitizeNumber(raw: string, decimals: number): string {
  let text = raw.replace(/[^\d.,]/g, '')
  if (decimals === 0) return text.replace(/[.,]/g, '')
  const at = text.search(/[.,]/)
  if (at >= 0) text = text.slice(0, at + 1) + text.slice(at + 1).replace(/[.,]/g, '').slice(0, decimals)
  return text
}

// The range check of a number field, or undefined when the value is fine. Empty is fine here;
// use `required` for mandatory fields.
export function numberProblem(text: string, opts: { allowZero?: boolean; min?: number; max?: number } = {}): string | undefined {
  if (text.trim() === '') return undefined
  const n = Number(text.replace(',', '.'))
  if (!/^\d*([.,]\d*)?$/.test(text) || /^[.,]$/.test(text) || Number.isNaN(n)) return 'Escribe un número válido.'
  if (n === 0 && !opts.allowZero) return 'Debe ser mayor que cero.'
  if (opts.min !== undefined && n < opts.min) return `Debe ser al menos ${opts.min}.`
  if (opts.max !== undefined && n > opts.max) return `No puede ser mayor que ${opts.max.toLocaleString('es-MX')}.`
  return undefined
}
