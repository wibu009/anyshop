import type { Media } from './types'
import { t } from '../../shared/i18n/t'

const maxSide = 2000
const maxBytes = 900_000

/**
 * Makes a picture small enough for a web page, which also removes hidden data such as the place where a photo was
 * taken. The server accepts at most 1 MB.
 */
async function shrink(file: File): Promise<Blob> {
  // A moving picture would lose its motion.
  if (file.type === 'image/gif' && file.size <= maxBytes) return file
  const bitmap = await createImageBitmap(file).catch(() => {
    throw new Error(t('“{name}” is not a picture that this browser can read.', { name: file.name }))
  })
  for (const [side, quality] of [[maxSide, 0.86], [1600, 0.8], [1200, 0.72], [900, 0.6]] as const) {
    const scale = Math.min(1, side / Math.max(bitmap.width, bitmap.height))
    const canvas = document.createElement('canvas')
    canvas.width = Math.round(bitmap.width * scale)
    canvas.height = Math.round(bitmap.height * scale)
    const context = canvas.getContext('2d')!
    context.drawImage(bitmap, 0, 0, canvas.width, canvas.height)
    const encode = (type: string) => new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, type, quality))
    let blob = await encode('image/webp')
    // Some browsers cannot write WebP and silently give a PNG, which is far too large for a photo.
    if (blob && blob.type !== 'image/webp' && blob.size > maxBytes) {
      context.globalCompositeOperation = 'destination-over'
      context.fillStyle = '#fff'
      context.fillRect(0, 0, canvas.width, canvas.height)
      blob = await encode('image/jpeg')
    }
    if (blob && blob.size <= maxBytes) {
      bitmap.close()
      return blob
    }
  }
  bitmap.close()
  throw new Error(t('“{name}” is too large, even after making it smaller.', { name: file.name }))
}

export async function uploadPicture(file: File): Promise<Media> {
  const description = file.name.replace(/\.\w+$/, '').replace(/[-_]+/g, ' ')
  const response = await fetch(`/api/media?description=${encodeURIComponent(description.slice(0, 200))}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/octet-stream' },
    body: await shrink(file),
  })
  const answer = (await response.json().catch(() => undefined)) as (Media & { title?: string }) | undefined
  if (!response.ok || !answer) throw new Error(answer?.title ?? t('The picture could not be saved. Try again.'))
  return answer
}

export const pictureUrl = (id: string) => `/api/web-shop/media/${id}`
