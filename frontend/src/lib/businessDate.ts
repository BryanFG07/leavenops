// The business runs on Monterrey time; operation dates are local dates ("yyyy-MM-dd").
const BUSINESS_TIME_ZONE = 'America/Monterrey'

export function businessToday(now: Date = new Date()): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: BUSINESS_TIME_ZONE, year: 'numeric', month: '2-digit', day: '2-digit' })
    .format(now)
}

export function monthStart(date: string): string {
  return `${date.slice(0, 7)}-01`
}
