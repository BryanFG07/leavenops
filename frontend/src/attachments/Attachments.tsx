import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef } from 'react'
import { api, ApiError } from '../lib/api'
import { errorMessage } from '../lib/messages'

export type AttachmentOwner = 'expenses' | 'purchases'

interface Attachment {
  id: string
  originalName: string
  contentType: string
  sizeBytes: number
  uploadedByName: string
  createdAt: string
}

const MAX_SIDE = 1600

// Shrinks a phone photo before uploading (saves mobile data). Keeps the original when the browser
// cannot resize it or the result would not be smaller.
export async function shrinkImage(file: File): Promise<Blob> {
  if (!file.type.startsWith('image/') || typeof createImageBitmap !== 'function') return file
  try {
    const bitmap = await createImageBitmap(file)
    const scale = Math.min(1, MAX_SIDE / Math.max(bitmap.width, bitmap.height))
    const canvas = document.createElement('canvas')
    canvas.width = Math.round(bitmap.width * scale)
    canvas.height = Math.round(bitmap.height * scale)
    const context = canvas.getContext('2d')
    if (!context) return file
    context.drawImage(bitmap, 0, 0, canvas.width, canvas.height)
    const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/jpeg', 0.82))
    return blob && blob.size < file.size ? blob : file
  } catch {
    return file
  }
}

async function upload(owner: AttachmentOwner, ownerId: string, file: File): Promise<Attachment> {
  const blob = await shrinkImage(file)
  const name = blob === file ? file.name : file.name.replace(/\.[^.]+$/, '') + '.jpg'
  const form = new FormData()
  form.append('file', blob, name)
  const response = await fetch(`/api/${owner}/${ownerId}/attachments`, {
    method: 'POST',
    credentials: 'same-origin',
    headers: { Accept: 'application/json', 'X-LeavenOps-Client': 'web' },
    body: form,
  })
  const text = await response.text()
  const data: unknown = text ? JSON.parse(text) : null
  if (!response.ok) throw new ApiError(response.status, data)
  return data as Attachment
}

// Receipts (photos or PDF) of an expense or a purchase. Optional (P10).
export function Attachments({ owner, ownerId }: { owner: AttachmentOwner; ownerId: string }) {
  const queryClient = useQueryClient()
  const key = ['attachments', owner, ownerId]
  const list = useQuery({ queryKey: key, queryFn: () => api<Attachment[]>(`/api/${owner}/${ownerId}/attachments`) })
  const add = useMutation({
    mutationFn: (file: File) => upload(owner, ownerId, file),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: key }),
  })
  const remove = useMutation({
    mutationFn: (id: string) => api<void>(`/api/attachments/${id}`, { method: 'DELETE' }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: key }),
  })
  const camera = useRef<HTMLInputElement>(null)
  const picker = useRef<HTMLInputElement>(null)

  function onPick(files: FileList | null) {
    const file = files?.[0]
    if (file) add.mutate(file)
  }

  const error = add.error instanceof ApiError
    ? errorMessage(add.error.code ?? add.error.fieldErrors.file?.[0])
    : add.error ? errorMessage(undefined) : undefined

  return (
    <section aria-label="Comprobantes" className="rounded-2xl border border-cream-200 bg-white p-5">
      <h3 className="font-semibold text-coffee-800">Comprobantes</h3>
      {list.data?.length === 0 && <p className="mt-1 text-sm text-coffee-500">Sin comprobantes (son opcionales).</p>}
      <ul className="mt-3 flex flex-wrap gap-3">
        {list.data?.map((a) => (
          <li key={a.id} className="w-28 text-xs">
            <a href={`/api/attachments/${a.id}`} target="_blank" rel="noreferrer" className="block">
              {a.contentType.startsWith('image/')
                ? <img src={`/api/attachments/${a.id}`} alt={a.originalName} className="h-28 w-28 rounded-lg border border-cream-200 object-cover" />
                : <span className="flex h-28 w-28 items-center justify-center rounded-lg border border-cream-200 bg-cream-50 font-semibold text-coffee-700">PDF</span>}
            </a>
            <span className="mt-1 block truncate text-coffee-600">{a.originalName}</span>
            <button type="button" onClick={() => window.confirm('¿Quitar este comprobante?') && remove.mutate(a.id)}
              className="text-red-800 underline">Quitar</button>
          </li>
        ))}
      </ul>
      <div className="mt-3 flex flex-wrap gap-2">
        <button type="button" onClick={() => camera.current?.click()} disabled={add.isPending}
          className="rounded-xl bg-cream-100 px-4 py-2 text-sm font-semibold text-coffee-800">Tomar foto</button>
        <button type="button" onClick={() => picker.current?.click()} disabled={add.isPending}
          className="rounded-xl bg-cream-100 px-4 py-2 text-sm font-semibold text-coffee-800">Subir archivo</button>
        {add.isPending && <span className="self-center text-sm text-coffee-600">Subiendo…</span>}
      </div>
      <input ref={camera} type="file" accept="image/*" capture="environment" className="hidden" aria-label="Foto del comprobante"
        onChange={(e) => { onPick(e.target.files); e.target.value = '' }} />
      <input ref={picker} type="file" accept="image/jpeg,image/png,image/webp,application/pdf" className="hidden" aria-label="Archivo del comprobante"
        onChange={(e) => { onPick(e.target.files); e.target.value = '' }} />
      {error && <p role="alert" className="mt-2 text-sm text-red-800">{error}</p>}
    </section>
  )
}
