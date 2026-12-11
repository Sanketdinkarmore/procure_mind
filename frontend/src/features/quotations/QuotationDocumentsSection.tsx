import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiError } from '../../lib/api'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { formatDate, formatMoney } from '../../lib/format'
import { useAuth } from '../auth/AuthContext'
import { MANAGE_ROLES, hasAnyRole } from '../../lib/roles'
import {
  applyQuotationExtraction,
  downloadQuotationDocument,
  extractQuotationDocument,
  listQuotationDocuments,
  uploadQuotationDocument,
} from './quotationsApi'
import type {
  ApplyQuotationExtractionRequest,
  CreateQuotationItemRequest,
  QuotationDocument,
  QuotationDocumentStatus,
  QuotationExtraction,
  QuotationExtractionDraft,
  QuotationExtractionStatus,
} from '../../types/quotations'

type Props = {
  quotationId: string
  currencyCode: string
}

const documentStatusLabels: Record<QuotationDocumentStatus, string> = {
  UPLOADED: 'Uploaded',
  EXTRACTED: 'Extracted',
  FAILED: 'Extraction failed',
}

const extractionStatusLabels: Record<QuotationExtractionStatus, string> = {
  PENDING: 'Processing…',
  PASSED: 'Passed validation',
  NEEDS_REVIEW: 'Needs review',
  FAILED: 'Failed',
}

function formatFileSize(bytes: number) {
  if (bytes < 1024) return `${bytes} B`
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`
}

export function QuotationDocumentsSection({ quotationId, currencyCode }: Props) {
  const { user } = useAuth()
  const canWrite = hasAnyRole(user?.roles, MANAGE_ROLES)
  const queryClient = useQueryClient()
  const [selectedFile, setSelectedFile] = useState<File | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [openExtractionId, setOpenExtractionId] = useState<string | null>(null)

  const documentsQuery = useQuery({
    queryKey: ['quotation-documents', quotationId],
    queryFn: () => listQuotationDocuments(quotationId),
    refetchInterval: (query) =>
      query.state.data?.some((document) => document.latestExtraction?.status === 'PENDING')
        ? 2000
        : false,
  })

  const uploadMutation = useMutation({
    mutationFn: (file: File) => uploadQuotationDocument(quotationId, file),
    onSuccess: () => {
      setError(null)
      setNotice(null)
      setSelectedFile(null)
      void queryClient.invalidateQueries({ queryKey: ['quotation-documents', quotationId] })
    },
    onError: (uploadError) => {
      setError(
        uploadError instanceof ApiError ? uploadError.message : 'Could not upload the document.',
      )
    },
  })

  const extractMutation = useMutation({
    mutationFn: (documentId: string) => extractQuotationDocument(quotationId, documentId),
    onSuccess: (extraction) => {
      setError(null)
      setNotice('Extraction queued. The result appears here when it finishes.')
      setOpenExtractionId(extraction.quotationDocumentId)
      void queryClient.invalidateQueries({ queryKey: ['quotation-documents', quotationId] })
    },
    onError: (extractError) => {
      setError(
        extractError instanceof ApiError
          ? extractError.message
          : 'Could not run quotation extraction.',
      )
    },
  })

  const applyMutation = useMutation({
    mutationFn: ({
      documentId,
      request,
    }: {
      documentId: string
      request: ApplyQuotationExtractionRequest
    }) => applyQuotationExtraction(quotationId, documentId, request),
    onSuccess: () => {
      setError(null)
      setNotice('The reviewed extraction was applied to the quotation and totals were recalculated.')
      void queryClient.invalidateQueries({ queryKey: ['quotation-documents', quotationId] })
      void queryClient.invalidateQueries({ queryKey: ['quotation', quotationId] })
    },
    onError: (applyError) => {
      setError(
        applyError instanceof ApiError
          ? applyError.message
          : 'Could not apply the reviewed extraction.',
      )
    },
  })

  async function handleDownload(document: QuotationDocument) {
    try {
      setError(null)
      await downloadQuotationDocument(quotationId, document.id, document.originalFileName)
    } catch (downloadError) {
      setError(
        downloadError instanceof ApiError
          ? downloadError.message
          : 'Could not download the document.',
      )
    }
  }

  return (
    <section className="space-y-3">
      <div>
        <h2 className="text-xl font-semibold text-slate-900">Quotation documents</h2>
        <p className="mt-1 text-sm text-slate-600">
          Upload the vendor&apos;s quotation file, then run AI extraction. Extraction runs in the
          background; review and correct the result before applying it. Manual recording stays
          available and unchanged.
        </p>
      </div>

      {error ? <ErrorState message={error} /> : null}
      {notice ? (
        <p className="rounded-lg bg-emerald-50 px-3 py-2 text-sm text-emerald-800">{notice}</p>
      ) : null}

      {canWrite ? (
      <form
        className="flex flex-wrap items-center gap-3 rounded-2xl border border-slate-200 bg-white/80 p-4"
        onSubmit={(event) => {
          event.preventDefault()
          if (selectedFile) uploadMutation.mutate(selectedFile)
        }}
      >
        <input
          type="file"
          accept=".pdf,.txt,.md,.png,.jpg,.jpeg,application/pdf,text/plain,text/markdown,image/png,image/jpeg"
          className="text-sm text-slate-700"
          onChange={(event) => setSelectedFile(event.target.files?.[0] ?? null)}
        />
        <button
          type="submit"
          disabled={!selectedFile || uploadMutation.isPending}
          className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-50"
        >
          {uploadMutation.isPending ? 'Uploading…' : 'Upload document'}
        </button>
        <span className="text-xs text-slate-500">PDF, TXT, Markdown, PNG or JPEG · up to 10 MB</span>
      </form>
      ) : null}

      {documentsQuery.isPending ? <LoadingBlock label="Loading documents…" /> : null}
      {documentsQuery.isError ? (
        <ErrorState
          message={
            documentsQuery.error instanceof ApiError
              ? documentsQuery.error.message
              : 'Could not load quotation documents.'
          }
        />
      ) : null}
      {documentsQuery.data && documentsQuery.data.length === 0 ? (
        <EmptyState
          title="No documents uploaded"
          description="Upload the vendor quotation to extract its fields and line items."
        />
      ) : null}

      <div className="space-y-3">
        {documentsQuery.data?.map((document) => {
          const extraction = document.latestExtraction
          const isExtracting =
            extraction?.status === 'PENDING' ||
            (extractMutation.isPending && extractMutation.variables === document.id)
          const detailsOpen = openExtractionId === document.id

          return (
            <div key={document.id} className="rounded-2xl border border-slate-200 bg-white/80 p-4">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div>
                  <p className="font-medium text-slate-900">{document.originalFileName}</p>
                  <p className="mt-1 text-xs text-slate-500">
                    {formatFileSize(document.fileSize)} · uploaded{' '}
                    {formatDate(document.uploadedAtUtc)} · {documentStatusLabels[document.status]}
                  </p>
                </div>
                <div className="flex flex-wrap gap-2">
                  <button
                    type="button"
                    onClick={() => void handleDownload(document)}
                    className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
                  >
                    Download
                  </button>
                  <button
                    type="button"
                    onClick={() => extractMutation.mutate(document.id)}
                    disabled={isExtracting || !canWrite}
                    className="rounded-lg bg-sky-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-50"
                  >
                    {isExtracting
                      ? 'Extracting…'
                      : extraction
                        ? 'Re-run extraction'
                        : 'Extract with AI'}
                  </button>
                </div>
              </div>

              {extraction ? (
                <div className="mt-3 border-t border-slate-100 pt-3 text-sm">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="font-medium text-slate-700">
                      {extractionStatusLabels[extraction.status]}
                    </span>
                    <span className="text-xs text-slate-500">
                      {extraction.provider} · {extraction.model || 'default model'} ·{' '}
                      {extraction.processingDurationMs} ms
                      {extraction.confidence !== null
                        ? ` · confidence ${(extraction.confidence * 100).toFixed(0)}%`
                        : ''}
                    </span>
                    {extraction.data ? (
                      <button
                        type="button"
                        onClick={() => setOpenExtractionId(detailsOpen ? null : document.id)}
                        className="text-xs text-sky-700 hover:underline"
                      >
                        {detailsOpen ? 'Hide extracted data' : 'Review extracted data'}
                      </button>
                    ) : null}
                  </div>

                  {extraction.errorMessage ? (
                    <p className="mt-2 rounded-lg bg-rose-50 px-3 py-2 text-rose-700">
                      {extraction.errorMessage}
                    </p>
                  ) : null}

                  {detailsOpen && extraction.data ? (
                    <ExtractionPanel
                      extraction={extraction}
                      currencyCode={currencyCode}
                      isApplying={applyMutation.isPending}
                      canWrite={canWrite}
                      onApply={(request) =>
                        applyMutation.mutate({ documentId: document.id, request })
                      }
                    />
                  ) : null}
                </div>
              ) : null}
            </div>
          )
        })}
      </div>
    </section>
  )
}

type EditableItem = {
  description: string
  quantity: string
  unitPrice: string
  taxRate: string
  discount: string
}

type EditableDraft = {
  quotationNumber: string
  quotationDate: string
  expiryDate: string
  currencyCode: string
  deliveryDays: string
  warrantyMonths: string
  paymentTerms: string
  items: EditableItem[]
}

function toDraft(data: QuotationExtractionDraft): EditableDraft {
  return {
    quotationNumber: data.quotationNumber ?? '',
    quotationDate: data.quotationDate ?? '',
    expiryDate: data.expiryDate ?? '',
    currencyCode: data.currencyCode ?? '',
    deliveryDays: data.deliveryDays === null ? '' : String(data.deliveryDays),
    warrantyMonths: data.warrantyMonths === null ? '' : String(data.warrantyMonths),
    paymentTerms: data.paymentTerms ?? '',
    items: data.items.map((item) => ({
      description: item.description,
      quantity: item.quantity === null ? '' : String(item.quantity),
      unitPrice: item.unitPrice === null ? '' : String(item.unitPrice),
      taxRate: item.taxRate === null ? '' : String(item.taxRate),
      discount: item.discount === null ? '' : String(item.discount),
    })),
  }
}

function numberOrFallback(value: string, fallback: number) {
  const parsed = Number(value)
  return Number.isFinite(parsed) ? parsed : fallback
}

function optionalInt(value: string) {
  if (value.trim() === '') return null
  const parsed = Number(value)
  return Number.isFinite(parsed) ? Math.round(parsed) : null
}

function toApplyRequest(draft: EditableDraft): ApplyQuotationExtractionRequest {
  const items: CreateQuotationItemRequest[] = draft.items.map((item) => ({
    description: item.description.trim(),
    quantity: numberOrFallback(item.quantity, 0),
    unitPrice: numberOrFallback(item.unitPrice, 0),
    taxRate: numberOrFallback(item.taxRate, 0),
    discount: numberOrFallback(item.discount, 0),
  }))

  return {
    quotationNumber: draft.quotationNumber.trim() || null,
    quotationDate: draft.quotationDate || null,
    expiryDate: draft.expiryDate || null,
    currencyCode: draft.currencyCode.trim() || null,
    deliveryDays: optionalInt(draft.deliveryDays),
    warrantyMonths: optionalInt(draft.warrantyMonths),
    paymentTerms: draft.paymentTerms.trim() || null,
    items,
  }
}

function ExtractionPanel({
  extraction,
  currencyCode,
  isApplying,
  canWrite,
  onApply,
}: {
  extraction: QuotationExtraction
  currencyCode: string
  isApplying: boolean
  canWrite: boolean
  onApply: (request: ApplyQuotationExtractionRequest) => void
}) {
  const data = extraction.data
  const [draft, setDraft] = useState<EditableDraft | null>(null)

  if (!data) return null

  const currency = data.currencyCode ?? currencyCode

  function updateItem(index: number, field: keyof EditableItem, value: string) {
    setDraft((current) => {
      if (!current) return current
      const items = current.items.map((item, itemIndex) =>
        itemIndex === index ? { ...item, [field]: value } : item,
      )
      return { ...current, items }
    })
  }

  return (
    <div className="mt-3 space-y-3">
      <dl className="grid gap-3 text-sm text-slate-700 sm:grid-cols-2 lg:grid-cols-4">
        <div>
          <dt className="text-xs uppercase tracking-wide text-slate-500">Vendor</dt>
          <dd>{data.vendorName ?? '—'}</dd>
        </div>
        <div>
          <dt className="text-xs uppercase tracking-wide text-slate-500">Quotation number</dt>
          <dd>{data.quotationNumber ?? '—'}</dd>
        </div>
        <div>
          <dt className="text-xs uppercase tracking-wide text-slate-500">Quotation date</dt>
          <dd>{data.quotationDate ? formatDate(data.quotationDate) : '—'}</dd>
        </div>
        <div>
          <dt className="text-xs uppercase tracking-wide text-slate-500">Expiry date</dt>
          <dd>{data.expiryDate ? formatDate(data.expiryDate) : '—'}</dd>
        </div>
        <div>
          <dt className="text-xs uppercase tracking-wide text-slate-500">Delivery days</dt>
          <dd>{data.deliveryDays ?? '—'}</dd>
        </div>
        <div>
          <dt className="text-xs uppercase tracking-wide text-slate-500">Warranty months</dt>
          <dd>{data.warrantyMonths ?? '—'}</dd>
        </div>
        <div>
          <dt className="text-xs uppercase tracking-wide text-slate-500">Payment terms</dt>
          <dd>{data.paymentTerms ?? '—'}</dd>
        </div>
        <div>
          <dt className="text-xs uppercase tracking-wide text-slate-500">Grand total</dt>
          <dd>{data.grandTotal !== null ? formatMoney(data.grandTotal, currency) : '—'}</dd>
        </div>
      </dl>

      {draft ? (
        <div className="space-y-2">
          <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-4">
            <label className="text-xs text-slate-600">
              Quotation number
              <input placeholder="QT-2026-0001"
                value={draft.quotationNumber}
                onChange={(event) =>
                  setDraft({ ...draft, quotationNumber: event.target.value })
                }
                className="mt-1 w-full rounded-lg border border-slate-300 px-2 py-1.5 text-sm"
              />
            </label>
            <label className="text-xs text-slate-600">
              Currency
              <input placeholder="INR"
                value={draft.currencyCode}
                onChange={(event) => setDraft({ ...draft, currencyCode: event.target.value })}
                maxLength={3}
                className="mt-1 w-full rounded-lg border border-slate-300 px-2 py-1.5 text-sm uppercase"
              />
            </label>
            <label className="text-xs text-slate-600">
              Quotation date
              <input
                type="date"
                value={draft.quotationDate}
                onChange={(event) => setDraft({ ...draft, quotationDate: event.target.value })}
                className="mt-1 w-full rounded-lg border border-slate-300 px-2 py-1.5 text-sm"
              />
            </label>
            <label className="text-xs text-slate-600">
              Expiry date
              <input
                type="date"
                value={draft.expiryDate}
                onChange={(event) => setDraft({ ...draft, expiryDate: event.target.value })}
                className="mt-1 w-full rounded-lg border border-slate-300 px-2 py-1.5 text-sm"
              />
            </label>
            <label className="text-xs text-slate-600">
              Delivery days
              <input placeholder="10"
                value={draft.deliveryDays}
                onChange={(event) => setDraft({ ...draft, deliveryDays: event.target.value })}
                inputMode="numeric"
                className="mt-1 w-full rounded-lg border border-slate-300 px-2 py-1.5 text-sm"
              />
            </label>
            <label className="text-xs text-slate-600">
              Warranty months
              <input placeholder="24"
                value={draft.warrantyMonths}
                onChange={(event) => setDraft({ ...draft, warrantyMonths: event.target.value })}
                inputMode="numeric"
                className="mt-1 w-full rounded-lg border border-slate-300 px-2 py-1.5 text-sm"
              />
            </label>
            <label className="text-xs text-slate-600 sm:col-span-2">
              Payment terms
              <input placeholder="Net 30"
                value={draft.paymentTerms}
                onChange={(event) => setDraft({ ...draft, paymentTerms: event.target.value })}
                className="mt-1 w-full rounded-lg border border-slate-300 px-2 py-1.5 text-sm"
              />
            </label>
          </div>

          <div className="overflow-x-auto rounded-xl border border-slate-200">
            <table className="min-w-full divide-y divide-slate-200 text-xs">
              <thead className="bg-slate-50 text-left font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-2 py-2">Description</th>
                  <th className="px-2 py-2">Qty</th>
                  <th className="px-2 py-2">Unit price</th>
                  <th className="px-2 py-2">Tax %</th>
                  <th className="px-2 py-2">Discount</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {draft.items.map((item, index) => (
                  <tr key={index}>
                    <td className="px-2 py-1.5">
                      <input placeholder="Item description"
                        value={item.description}
                        onChange={(event) => updateItem(index, 'description', event.target.value)}
                        className="w-full rounded border border-slate-300 px-2 py-1"
                      />
                    </td>
                    <td className="px-2 py-1.5">
                      <input placeholder="1"
                        value={item.quantity}
                        onChange={(event) => updateItem(index, 'quantity', event.target.value)}
                        inputMode="decimal"
                        className="w-20 rounded border border-slate-300 px-2 py-1"
                      />
                    </td>
                    <td className="px-2 py-1.5">
                      <input placeholder="0.00"
                        value={item.unitPrice}
                        onChange={(event) => updateItem(index, 'unitPrice', event.target.value)}
                        inputMode="decimal"
                        className="w-24 rounded border border-slate-300 px-2 py-1"
                      />
                    </td>
                    <td className="px-2 py-1.5">
                      <input placeholder="0"
                        value={item.taxRate}
                        onChange={(event) => updateItem(index, 'taxRate', event.target.value)}
                        inputMode="decimal"
                        className="w-16 rounded border border-slate-300 px-2 py-1"
                      />
                    </td>
                    <td className="px-2 py-1.5">
                      <input placeholder="0.00"
                        value={item.discount}
                        onChange={(event) => updateItem(index, 'discount', event.target.value)}
                        inputMode="decimal"
                        className="w-20 rounded border border-slate-300 px-2 py-1"
                      />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div className="flex flex-wrap gap-2">
            <button
              type="button"
              disabled={isApplying || !canWrite || draft.items.length === 0}
              onClick={() => onApply(toApplyRequest(draft))}
              className="rounded-lg bg-emerald-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-emerald-800 disabled:opacity-50"
            >
              {isApplying ? 'Applying…' : 'Apply to quotation'}
            </button>
            <button
              type="button"
              disabled={isApplying}
              onClick={() => setDraft(null)}
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-50"
            >
              Cancel
            </button>
            <span className="self-center text-xs text-slate-500">
              Totals are recalculated on the server; the AI value is never trusted.
            </span>
          </div>
        </div>
      ) : (
        <button
          type="button"
          disabled={!canWrite || data.items.length === 0}
          onClick={() => setDraft(toDraft(data))}
          className="rounded-lg bg-emerald-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-emerald-800 disabled:opacity-50"
        >
          Review, correct and apply
        </button>
      )}

      {!draft && data.items.length > 0 ? (
        <div className="overflow-hidden rounded-xl border border-slate-200">
          <table className="min-w-full divide-y divide-slate-200 text-xs">
            <thead className="bg-slate-50 text-left font-semibold uppercase tracking-wide text-slate-500">
              <tr>
                <th className="px-3 py-2">Description</th>
                <th className="px-3 py-2 text-right">Qty</th>
                <th className="px-3 py-2 text-right">Unit price</th>
                <th className="px-3 py-2 text-right">Tax %</th>
                <th className="px-3 py-2 text-right">Line total</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {data.items.map((item, index) => (
                <tr key={`${item.description}-${index}`}>
                  <td className="px-3 py-2 text-slate-900">
                    {item.description}
                    {item.evidence ? (
                      <p className="text-[11px] text-slate-500">{item.evidence}</p>
                    ) : null}
                  </td>
                  <td className="px-3 py-2 text-right text-slate-700">{item.quantity ?? '—'}</td>
                  <td className="px-3 py-2 text-right text-slate-700">
                    {item.unitPrice !== null ? formatMoney(item.unitPrice, currency) : '—'}
                  </td>
                  <td className="px-3 py-2 text-right text-slate-700">{item.taxRate ?? '—'}</td>
                  <td className="px-3 py-2 text-right font-medium text-slate-900">
                    {item.lineTotal !== null ? formatMoney(item.lineTotal, currency) : '—'}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : null}

      {data.totalMismatches.length > 0 ? (
        <div className="rounded-lg bg-amber-50 px-3 py-2 text-sm text-amber-800">
          <p className="font-medium">Totals need review</p>
          <ul className="mt-1 list-disc pl-5">
            {data.totalMismatches.map((mismatch) => (
              <li key={mismatch}>{mismatch}</li>
            ))}
          </ul>
        </div>
      ) : null}

      {data.warnings.length > 0 ? (
        <div className="rounded-lg bg-slate-50 px-3 py-2 text-sm text-slate-700">
          <p className="font-medium">Warnings</p>
          <ul className="mt-1 list-disc pl-5">
            {data.warnings.map((warning) => (
              <li key={warning}>{warning}</li>
            ))}
          </ul>
        </div>
      ) : null}
    </div>
  )
}
