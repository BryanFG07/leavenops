export function ComingSoonPage({ title }: { title: string }) {
  return (
    <div>
      <h1 className="font-display text-3xl font-bold text-coffee-800">{title}</h1>
      <div className="mt-6 rounded-2xl border border-dashed border-cream-300 bg-white p-8 text-center text-coffee-600">
        Este módulo está en construcción.
      </div>
    </div>
  )
}
