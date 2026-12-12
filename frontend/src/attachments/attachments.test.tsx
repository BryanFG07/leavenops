import { cleanup, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it } from 'vitest'
import { businessToday } from '../lib/businessDate'
import { adminUser } from '../test/fixtures'
import { renderApp, stubApi } from '../test/renderApp'

afterEach(cleanup)

const expense = {
  id: 'exp-1', number: 1, folio: 'G-000001', incurredOn: businessToday(), categoryId: 'cat', categoryName: 'Luz',
  categoryType: 'operating', description: 'Recibo de luz', amount: '300', paidAmount: '300', balance: '0', paymentStatus: 'paid',
  payee: null, supplierId: null, supplierName: null, kind: 'regular', fromCashMovement: false, recurringExpenseId: null,
  period: null, notes: null, status: 'confirmed', createdAt: '2026-12-12T15:00:00Z', createdByName: 'Ana', cancelledAt: null,
  cancelledByName: null, cancelReason: null, payments: [],
}
const receipt = { id: 'att-1', originalName: 'recibo.pdf', contentType: 'application/pdf', sizeBytes: 1200, uploadedByName: 'Ana', createdAt: '2026-12-12T15:00:00Z' }

describe('receipts', () => {
  it('uploads a receipt for an expense and lists it', async () => {
    let attachments: object[] = []
    const calls = stubApi({
      'GET /api/auth/me': () => ({ status: 200, body: adminUser }),
      'GET /api/expenses/exp-1': () => ({ status: 200, body: expense }),
      'GET /api/expenses/exp-1/attachments': () => ({ status: 200, body: attachments }),
      'POST /api/expenses/exp-1/attachments': () => {
        attachments = [receipt]
        return { status: 201, body: receipt }
      },
    })

    renderApp('/gastos/exp-1')
    const section = await screen.findByRole('region', { name: 'Comprobantes' })
    await userEvent.upload(within(section).getByLabelText('Archivo del comprobante'), new File(['%PDF-1.4'], 'recibo.pdf', { type: 'application/pdf' }))

    const post = calls.find((c) => c.key === 'POST /api/expenses/exp-1/attachments')!
    expect(post.init.body).toBeInstanceOf(FormData)
    expect((post.init.headers as Record<string, string>)['X-LeavenOps-Client']).toBe('web')
    expect(((post.init.body as FormData).get('file') as File).name).toBe('recibo.pdf')
    expect(await within(section).findByText('recibo.pdf')).toBeInTheDocument()
  })

  it('explains a rejected file', async () => {
    stubApi({
      'GET /api/auth/me': () => ({ status: 200, body: adminUser }),
      'GET /api/expenses/exp-1': () => ({ status: 200, body: expense }),
      'GET /api/expenses/exp-1/attachments': () => ({ status: 200, body: [] }),
      'POST /api/expenses/exp-1/attachments': () => ({ status: 400, body: { errors: { file: ['invalid_file_type'] } } }),
    })

    renderApp('/gastos/exp-1')
    const section = await screen.findByRole('region', { name: 'Comprobantes' })
    await userEvent.upload(within(section).getByLabelText('Archivo del comprobante'), new File(['x'], 'nota.pdf', { type: 'application/pdf' }))

    expect(await within(section).findByRole('alert')).toHaveTextContent('Solo fotos (JPG, PNG, WebP) o PDF.')
  })
})
