import { useRef, useState } from 'react'
import { pictureUrl, uploadPicture } from './pictures'
import type { Media } from './types'
import { useAction } from '../../shared/hooks/use-action'
import { usePages } from '../../shared/hooks/use-pages'
import { ErrorBox } from '../../shared/ui/error-box'

export function UploadButton({ onUploaded, multiple }: { onUploaded: (media: Media[]) => void; multiple?: boolean }) {
  const input = useRef<HTMLInputElement>(null)
  const { busy, error, run } = useAction()
  return (
    <>
      <button type="button" disabled={busy} onClick={() => input.current?.click()}>
        {busy ? 'Uploading…' : multiple ? 'Add pictures' : 'Add a picture'}
      </button>
      <input
        ref={input}
        type="file"
        accept="image/*"
        multiple={multiple}
        hidden
        aria-label="Choose picture files"
        onChange={(e) => {
          const files = [...(e.target.files ?? [])]
          e.target.value = ''
          void run(async () => {
            const added: Media[] = []
            try {
              for (const file of files) added.push(await uploadPicture(file))
            } finally {
              if (added.length > 0) onUploaded(added)
            }
          })
        }}
      />
      <ErrorBox error={error} />
    </>
  )
}

/** Chooses a picture from the library, or adds a new one on the way. */
export function PicturePicker({ onChoose, onClose }: { onChoose: (media: Media) => void; onClose: () => void }) {
  const media = usePages<Media>('/media', (m) => m.id)
  const [isOpen, setIsOpen] = useState(false)
  return (
    <dialog
      className="picker"
      aria-label="Choose a picture"
      ref={(dialog) => {
        if (dialog && !isOpen) {
          dialog.showModal()
          setIsOpen(true)
        }
      }}
      onClose={onClose}
    >
      <div className="row">
        <h2>Pictures</h2>
        <UploadButton onUploaded={([first]) => first && onChoose(first)} />
        <button type="button" className="secondary" onClick={onClose}>
          Close
        </button>
      </div>
      <ErrorBox error={media.error} />
      {media.items?.length === 0 && <p className="muted">There are no pictures yet. Add the first one.</p>}
      <div className="picture-grid">
        {media.items?.map((m) => (
          <button key={m.id} type="button" className="picture-choice" onClick={() => onChoose(m)}>
            <img src={pictureUrl(m.id)} alt="" loading="lazy" />
            <span>{m.description || 'Without a description'}</span>
          </button>
        ))}
      </div>
      {media.hasOlder && (
        <button type="button" className="secondary" onClick={() => void media.loadOlder()}>
          Show older pictures
        </button>
      )}
    </dialog>
  )
}
