import { describe, expect, it } from 'vitest'
import { centsToAmount, toCents } from './money'

describe('money', () => {
  it('reads amounts in cents, accepting a decimal comma', () => {
    expect([toCents('14'), toCents('12,5'), toCents(' 0.10 '), toCents('12.')]).toEqual([1400, 1250, 10, 1200])
  })

  it('rejects empty, malformed and over-precise amounts', () => {
    expect([toCents(''), toCents('.5'), toCents('1,234.50'), toCents('1.005'), toCents(null)].every(Number.isNaN)).toBe(true)
  })

  it('writes cents back in the API format', () => {
    expect([centsToAmount(1250), centsToAmount(5)]).toEqual(['12.50', '0.05'])
  })
})
