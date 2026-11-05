import { useBusinessName } from '../lib/business'

// Shows the configured business name; the last word takes the accent color ("Panadería Centro" -> "Panadería" + accented "Centro").
export function Logo({ className = '' }: { className?: string }) {
  const name = useBusinessName()
  const words = name.split(' ')
  const accent = words.length > 1 ? words.pop() : null

  return (
    <span className={`font-display font-bold tracking-wide ${className}`}>
      {words.join(' ')}
      {accent && <> <span className="text-coffee-400">{accent}</span></>}
    </span>
  )
}
