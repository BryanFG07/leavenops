export function Logo({ className = '' }: { className?: string }) {
  return (
    <span className={`font-display font-bold tracking-wide ${className}`}>
      BE <span className="text-coffee-400">PAN</span>
    </span>
  )
}
