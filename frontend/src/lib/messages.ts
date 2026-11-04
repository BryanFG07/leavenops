// Spanish copy for error codes returned by the API.
const errorMessages: Record<string, string> = {
  invalid_credentials: 'Correo o contraseña incorrectos.',
  email_taken: 'Ya existe un usuario con ese correo.',
  required: 'Este campo es obligatorio.',
  too_long: 'El texto es demasiado largo.',
  too_short: 'Debe tener al menos 8 caracteres.',
  invalid_email: 'Escribe un correo válido.',
  invalid_role: 'Elige un rol.',
}

export function errorMessage(code: string | undefined, fallback = 'Algo salió mal. Intenta de nuevo.'): string {
  return (code && errorMessages[code]) || fallback
}

export const roleLabels: Record<string, string> = {
  admin: 'Administrador',
  cashier: 'Cajero',
}
