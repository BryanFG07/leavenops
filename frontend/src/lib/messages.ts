import { ApiError } from './api'

// Spanish copy for error codes returned by the API.
const errorMessages: Record<string, string> = {
  invalid_credentials: 'Correo o contraseña incorrectos.',
  email_taken: 'Ya existe un usuario con ese correo.',
  required: 'Este campo es obligatorio.',
  too_long: 'El texto es demasiado largo.',
  too_short: 'Debe tener al menos 8 caracteres.',
  invalid_email: 'Escribe un correo válido.',
  invalid_role: 'Elige un rol.',
  name_taken: 'Ya existe un registro con ese nombre.',
  rest_day_exists: 'Esa semana ya tiene su día de descanso.',
  invalid_category: 'Elige una categoría.',
  invalid_base_unit: 'Elige kg, L o pieza.',
  base_unit_locked: 'No se puede cambiar la unidad: ya tiene presentaciones, compras, recetas o movimientos de inventario.',
  must_be_positive: 'Debe ser mayor que cero.',
  must_not_be_negative: 'No puede ser negativo.',
  incompatible_unit: 'Esa unidad no corresponde al ingrediente.',
  not_found: 'No existe.',
  inactive: 'Está desactivado.',
  invalid_number: 'Escribe un número válido.',
  future_date: 'La fecha no puede ser futura.',
  too_old: 'La fecha no puede tener más de un año.',
  invalid_payment_method: 'Elige la forma de pago.',
  package_mismatch: 'Esa presentación es de otro ingrediente.',
  too_many: 'Son demasiados renglones.',
  too_much_per_piece: 'Es demasiado para una pieza: máximo 100 kg, L o piezas por pieza.',
  too_small: 'La cantidad es demasiado pequeña.',
  review_fields: 'Revisa los campos marcados.',
  invalid_value: 'Escribe un número válido (usa punto para los decimales).',
  too_large: 'El valor es demasiado grande.',
  invalid_body: 'Revisa los datos capturados.',
  already_cancelled: 'Ya estaba cancelada.',
  purchase_cancelled: 'Una compra cancelada no se puede corregir.',
  opening_exists: 'El conteo inicial ya se registró.',
  opening_required: 'Primero registra el conteo inicial.',
  before_opening: 'La fecha no puede ser anterior al conteo inicial.',
  not_stockable: 'Este ingrediente no lleva inventario.',
  duplicate: 'Está repetido.',
  must_not_be_zero: 'No puede ser cero.',
  already_reversed: 'Este movimiento ya se revirtió.',
  not_reversible: 'Este movimiento no se puede revertir aquí.',
  count_needs_items: 'Captura al menos un ingrediente.',
  invalid_type: 'Elige el tipo.',
  must_be_today: 'Los conteos periódicos se registran con la fecha de hoy.',
  no_open_cash_session: 'Abre la caja primero.',
  cash_session_open: 'Ya hay una caja abierta.',
  cash_session_outdated: 'La caja abierta es de otro día. Haz el corte antes de vender.',
  discount_too_high: 'El descuento debe ser menor que el subtotal.',
  payments_mismatch: 'Los pagos no suman el total.',
  received_too_low: 'El efectivo recibido no alcanza.',
  duplicate_payment_method: 'Esa forma de pago está repetida.',
  product_inactive: 'Ese producto está desactivado.',
  cash_session_closed: 'La caja ya se cerró.',
  invalid_range: 'La fecha inicial debe ser anterior a la final.',
  range_too_long: 'Elige un rango de máximo un año.',
  idempotency_key_used: 'Esa venta ya se registró en otra caja.',
  before_expense: 'La fecha de pago no puede ser anterior a la del gasto.',
  cash_only: 'Solo un pago en efectivo puede salir de la caja.',
  exceeds_balance: 'Es más de lo que falta por pagar.',
  already_paid: 'Este gasto ya está pagado.',
  expense_cancelled: 'Este gasto está cancelado.',
  nothing_owed: 'No hay nada pendiente de pagar.',
  not_a_withdrawal: 'Solo un retiro se puede convertir en gasto.',
  already_expense: 'Ese retiro ya está registrado como gasto.',
  already_recorded_this_month: 'Ese gasto recurrente ya se registró este mes.',
  file_too_large: 'El archivo pesa más de 5 MB.',
  invalid_file_type: 'Solo fotos (JPG, PNG, WebP) o PDF.',
  invalid_day: 'Elige un día del 1 al 28.',
  invalid_weekday: 'Elige un día de la semana.',
  has_stock: 'Tiene existencias: primero llévalas a cero con un conteo o ajuste.',
  not_tracked: 'Este producto no lleva existencia.',
  invalid_reason: 'Elige el motivo.',
  key_reused: 'No se pudo guardar. Intenta de nuevo.',
}

export function errorMessage(code: string | undefined, fallback = 'Algo salió mal. Intenta de nuevo.'): string {
  return (code && errorMessages[code]) || fallback
}

// First field error of an API validation response, already in Spanish.
export function fieldError(error: unknown, field: string): string | undefined {
  if (!(error instanceof ApiError)) return undefined
  const code = error.fieldErrors[field]?.[0]
  return code ? errorMessage(code) : undefined
}

// Error code of a non-validation API failure (409, 404…), already in Spanish.
export function generalError(error: unknown): string | undefined {
  if (!error) return undefined
  if (error instanceof ApiError) {
    if (error.code) return errorMessage(error.code)
    if (Object.keys(error.fieldErrors).length > 0) return undefined
  }
  return errorMessage(undefined)
}

export const roleLabels: Record<string, string> = {
  admin: 'Administrador',
  cashier: 'Cajero',
}
