import type { ButtonHTMLAttributes } from 'react'

type Variant = 'primary' | 'ghost'

const variants: Record<Variant, string> = {
  primary: 'bg-coffee-800 text-cream-50 hover:bg-coffee-700 disabled:bg-coffee-400',
  ghost: 'bg-transparent text-coffee-700 hover:bg-cream-200',
}

// A button that opens a panel takes `pressed`: outlined while closed, filled while its panel is open,
// the same filled look as the selected chips and tabs. Its own color classes are dropped while pressed.
const toggle = {
  off: 'border border-coffee-300 bg-white text-coffee-800 hover:bg-cream-100',
  on: 'border border-coffee-800 bg-coffee-800 text-cream-50',
}

export function Button({
  variant = 'primary',
  pressed,
  className = '',
  ...props
}: ButtonHTMLAttributes<HTMLButtonElement> & { variant?: Variant; pressed?: boolean }) {
  const look = pressed === undefined ? `${variants[variant]} ${className}` : pressed ? toggle.on : `${toggle.off} ${className}`
  return (
    <button
      aria-pressed={pressed}
      className={`inline-flex min-h-12 items-center justify-center rounded-xl px-5 font-semibold transition disabled:cursor-not-allowed ${look}`}
      {...props}
    />
  )
}
