import { useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiError } from '../lib/api'
import { formatDateTime } from '../lib/format'
import { ErrorState } from './Feedback'
import {
  deleteAttachment,
  downloadAttachment,
  listAttachments,
  uploadAttachment,
  type AttachmentOwnerType,
} from '../features/attachments/attachmentsApi'

type Props = {
  ownerType: AttachmentOwnerType
  ownerId: string
  title?: string
  description?: string
}

function humanSize(bytes: number) {
  if (bytes < 1024) return `${bytes} B`
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`
}

export function AttachmentsSection({ ownerType, ownerId, title, description }: Props) {
  const queryClient = useQueryClient()
  const [file, setFile] = useState<File | null>(null)
  const [note, setNote] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [downloadingId, setDownloadingId] = useState<string | null>(null)

  const attachmentsQuery = useQuery({
    queryKey: ['attachments', ownerType, ownerId],
    queryFn: () => listAttachments(ownerType, ownerId),
    enabled: Boolean(ownerId),
  })

  const upload = useMutation({
    mutationFn: () => {
      if (!file) throw new ApiError(400, 'Choose a file first.')
      return uploadAttachment(ownerType, ownerId, file, note)
    },
    onSuccess: () => {
      setFile(null)
      setNote('')
      setError(null)
      void queryClient.invalidateQueries({ queryKey: ['attachments', ownerType, ownerId] })
    },
    onError: (err) =>
      setError(err instanceof ApiError ? err.message : 'Could not upload the file.'),
  })

  const remove = useMutation({
    mutationFn: deleteAttachment,
    onSuccess: () => {
      setError(null)
      void queryClient.invalidateQueries({ queryKey: ['attachments', ownerType, ownerId] })
    },
    onError: (err) =>
      setError(err instanceof ApiError ? err.message : 'Could not remove the file.'),
  })

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    setError(null)

    if (!file) {
      setError('Choose a file to attach.')
      return
    }

    upload.mutate()
  }

  async function onDownload(id: string) {
    const attachment = (attachmentsQuery.data?.items ?? []).find((item) => item.id === id)
    if (!attachment) return
    setDownloadingId(id)
    try {
      await downloadAttachment(attachment)
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Could not download the file.')
    } finally {
      setDownloadingId(null)
    }
  }

  const items = attachmentsQuery.data?.items ?? []
  const canUpload = attachmentsQuery.data?.canUpload ?? false

  return (
    <section className="rounded-2xl border border-slate-200 bg-white/80 p-5">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-lg font-medium text-slate-900">{title ?? 'Attachments'}</h2>
        <span className="text-xs text-slate-500">PDF, image, Word, Excel, text or CSV · up to 10 MB</span>
      </div>

      {description ? <p className="mt-1 text-sm text-slate-600">{description}</p> : null}

      {error ? (
        <div className="mt-3" role="alert">
          <ErrorState message={error} />
        </div>
      ) : null}

      {attachmentsQuery.isError ? (
        <div className="mt-3">
          <ErrorState
            message={
              attachmentsQuery.error instanceof ApiError
                ? attachmentsQuery.error.message
                : 'Could not load attachments.'
            }
          />
        </div>
      ) : items.length === 0 ? (
        <p className="mt-3 text-sm text-slate-500">No files attached yet.</p>
      ) : (
        <ul className="mt-3 divide-y divide-slate-100">
          {items.map((attachment) => (
            <li key={attachment.id} className="flex flex-wrap items-center justify-between gap-2 py-2">
              <div>
                <p className="text-sm font-medium text-slate-900">{attachment.fileName}</p>
                <p className="text-xs text-slate-500">
                  {humanSize(attachment.fileSize)} · {attachment.uploadedByName} ·{' '}
                  {formatDateTime(attachment.createdAtUtc)}
                  {attachment.description ? ` · ${attachment.description}` : ''}
                </p>
              </div>
              <div className="flex gap-2">
                <button
                  type="button"
                  onClick={() => void onDownload(attachment.id)}
                  disabled={downloadingId === attachment.id}
                  className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-60"
                >
                  {downloadingId === attachment.id ? 'Downloading…' : 'Download'}
                </button>
                <button
                  type="button"
                  onClick={() => remove.mutate(attachment.id)}
                  disabled={remove.isPending}
                  className="rounded-lg border border-rose-200 bg-white px-3 py-1.5 text-xs font-medium text-rose-700 hover:bg-rose-50 disabled:opacity-60"
                >
                  Remove
                </button>
              </div>
            </li>
          ))}
        </ul>
      )}

      {canUpload ? (
        <form onSubmit={onSubmit} className="mt-4 flex flex-wrap items-end gap-3 border-t border-slate-100 pt-4">
          <label className="block text-sm font-medium text-slate-700">
            File
            <input
              type="file"
              accept=".pdf,.png,.jpg,.jpeg,.webp,.txt,.csv,.doc,.docx,.xls,.xlsx"
              onChange={(event) => setFile(event.target.files?.[0] ?? null)}
              className="mt-1 block w-full text-sm text-slate-700 file:mr-3 file:rounded-lg file:border-0 file:bg-sky-50 file:px-3 file:py-1.5 file:text-sm file:font-medium file:text-sky-800 hover:file:bg-sky-100"
            />
          </label>
          <label className="block flex-1 text-sm font-medium text-slate-700">
            Description
            <input
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 focus:border-sky-500 focus:outline-none focus:ring-2 focus:ring-sky-500/30"
              value={note}
              onChange={(event) => setNote(event.target.value)}
              placeholder="Vendor quote dated 12 Nov, or delivery note photo"
            />
          </label>
          <button
            type="submit"
            disabled={upload.isPending}
            className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-60"
          >
            {upload.isPending ? 'Uploading…' : 'Attach file'}
          </button>
        </form>
      ) : null}
    </section>
  )
}
