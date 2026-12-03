import { useEffect, useState } from 'react'
import { desktopReleases, revitReleases, type DesktopRelease, type RevitRelease } from '../desktopReleases'

export function ReleaseNotes() {
  const [desktop, setDesktop] = useState<DesktopRelease | null>(null)
  const [revit, setRevit] = useState<RevitRelease[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    let active = true
    setLoading(true)
    setError('')
    void Promise.all([desktopReleases.active(), revitReleases.installers()]).then(([desktopRelease, revitRecords]) => {
      if (active) {
        setDesktop(desktopRelease)
        setRevit(revitRecords)
      }
    }).catch(error => {
      if (active) setError(error instanceof Error ? error.message : 'Не удалось загрузить изменения.')
    }).finally(() => { if (active) setLoading(false) })
    return () => { active = false }
  }, [attempt])

  return <section className="connection-card">
    <h2>Изменения опубликованных версий</h2>
    <p>Описания доступных для скачивания выпусков.</p>
    {loading ? <p role="status">Загружаем описания…</p> : error ? <><p role="alert" className="release-error">{error}</p><button className="release-button secondary" onClick={() => setAttempt(value => value + 1)}>Повторить</button></> : <>
      {!desktop && !revit.length && <p>Опубликованных выпусков пока нет.</p>}
      {desktop && <article className="changelog-entry"><h3>Desktop · {desktop.recommendedDesktopVersion}</h3><p className="release-notes">{desktop.notes || 'Описание изменений не добавлено.'}</p>
        {Object.entries(desktop.targets ?? {}).map(([platform, target]) => <div key={platform}><h4>{platform} · {target.version}</h4><p className="release-notes">{target.notes || 'Описание изменений не добавлено.'}</p></div>)}
      </article>}
      {revit.map(record => <article className="changelog-entry" key={record.id}><h3>Плагин {record.version} · Revit {record.revitVersion}</h3><p className="release-notes">{record.notes || 'Описание изменений не добавлено.'}</p></article>)}
    </>}
  </section>
}
