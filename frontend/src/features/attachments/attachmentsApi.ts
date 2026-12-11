import { apiDownload, apiRequest, apiUpload } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'

export type Attachment = {
  id: string
  ownerType: string
  ownerId: string
  fileName: string
  contentType: string
  fileSize: number
  description: string | null
  uploadedByName: string
  createdAtUtc: string
}

export type AttachmentList = {
  items: Attachment[]
  canUpload: boolean
}

export type AttachmentOwnerType = 'PURCHASE_REQUEST' | 'GOODS_RECEIPT'

export function listAttachments(ownerType: AttachmentOwnerType, ownerId: string) {
  return apiRequest<AttachmentList>(`/api/v1/attachments/${ownerType}/${ownerId}`, {
    token: getAccessToken(),
  })
}

export function uploadAttachment(
  ownerType: AttachmentOwnerType,
  ownerId: string,
  file: File,
  description: string,
) {
  const form = new FormData()
  form.append('file', file)
  if (description.trim()) {
    form.append('description', description.trim())
  }

  return apiUpload<Attachment>(
    `/api/v1/attachments/${ownerType}/${ownerId}`,
    form,
    getAccessToken(),
  )
}

export function deleteAttachment(id: string) {
  return apiRequest<void>(`/api/v1/attachments/${id}`, {
    method: 'DELETE',
    token: getAccessToken(),
  })
}

export async function downloadAttachment(attachment: Attachment) {
  const blob = await apiDownload(`/api/v1/attachments/${attachment.id}/file`, getAccessToken())
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = attachment.fileName
  document.body.appendChild(link)
  link.click()
  link.remove()
  window.setTimeout(() => URL.revokeObjectURL(url), 1000)
}
