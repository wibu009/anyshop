import { useState } from 'react'
import { UploadButton } from '../picture-picker'
import { pictureUrl } from '../pictures'
import type { Media } from '../types'
import { useUser } from '../../account/user-context'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { usePages } from '../../../shared/hooks/use-pages'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'

function PictureCard({ media, onHidden }: { media: Media; onHidden: () => void }) {
  const [description, setDescription] = useState(media.description)
  const [saved, setSaved] = useState(media.description)
  const { busy, error, run } = useAction()
  const user = useUser()
  const save = (isArchived: boolean) =>
    run(async () => {
      await api.put<Media>(`/media/${media.id}`, { description, isArchived })
      setSaved(description)
      if (isArchived) onHidden()
    })
  return (
    <form
      className="picture-card"
      onSubmit={(e) => {
        e.preventDefault()
        void save(false)
      }}
    >
      <img src={pictureUrl(media.id)} alt={saved} loading="lazy" />
      <input aria-label={t('What the picture shows')} placeholder={t('What does it show?')} value={description} maxLength={200} onChange={(e) => setDescription(e.target.value)} />
      <div className="tools">
        {description !== saved && <button disabled={busy}>{t('Save')}</button>}
        <button type="button" className="plain" disabled={busy} onClick={() => void save(true)}>
          {t('Hide')}
        </button>
        {user.isOwner && user.type === 'Human' && (
          <button
            type="button"
            className="plain"
            disabled={busy}
            onClick={() =>
              confirm(t('Delete this picture for good? Products and pages that use it show a gap.')) &&
              void run(async () => {
                await api.post<Media>(`/media/${media.id}/delete`)
                onHidden()
              })
            }
          >
            {t('Delete')}
          </button>
        )}
        <small className="muted">
          {media.width} × {media.height}
        </small>
      </div>
      <ErrorBox error={error} />
    </form>
  )
}

export function PicturesPage() {
  const media = usePages<Media>('/media', (m) => m.id)
  const [added, setAdded] = useState<Media[]>([])
  const [hidden, setHidden] = useState<string[]>([])
  const shown = [...added, ...(media.items ?? []).filter((m) => added.every((a) => a.id !== m.id))].filter((m) => !hidden.includes(m.id))
  return (
    <>
      <h1>{t('Pictures')}</h1>
      <p className="muted">
        {t('For products and pages. Large pictures are made smaller, and hidden data such as the place of a photo is removed. The words under a picture are read aloud to people who cannot see it. A hidden picture stays where it is used already.')}
      </p>
      <UploadButton multiple onUploaded={(files) => {
          const ids = files.map((f) => f.id)
          setHidden((all) => all.filter((id) => !ids.includes(id)))
          setAdded((all) => [...files, ...all.filter((a) => !ids.includes(a.id))])
        }} />
      <ErrorBox error={media.error} />
      {media.items && shown.length === 0 && <p>{t('There are no pictures yet.')}</p>}
      <div className="picture-grid">
        {shown.map((m) => (
          <PictureCard key={m.id} media={m} onHidden={() => setHidden((all) => [...all, m.id])} />
        ))}
      </div>
      {media.hasOlder && (
        <button type="button" className="secondary" onClick={() => void media.loadOlder()}>
          {t('Show older pictures')}
        </button>
      )}
    </>
  )
}
