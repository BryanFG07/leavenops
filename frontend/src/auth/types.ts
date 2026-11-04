export type Role = 'admin' | 'cashier'

export interface User {
  id: string
  name: string
  email: string
  role: Role
  isActive: boolean
}
