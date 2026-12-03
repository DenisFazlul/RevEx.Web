import { useState } from 'react'
import { BookOpen, Copy, Download, History, Plug } from 'lucide-react'
import { DesktopDownloads } from '../components/DesktopDownloads'
import { ReleaseNotes } from '../components/ReleaseNotes'
import { desktopApiUrl, helpUrl } from '../config'

const sections = [
  { id: 'downloads', label: 'Установка', icon: Download },
  { id: 'connection', label: 'Подключение', icon: Plug },
  { id: 'help', label: 'Помощь', icon: BookOpen },
  { id: 'changes', label: 'Что нового', icon: History },
] as const

export function HomePage() {
  const [section, setSection] = useState<string>('downloads')
  const [copyMessage, setCopyMessage] = useState('')

  async function copyAddress() {
    try {
      await navigator.clipboard.writeText(desktopApiUrl)
      setCopyMessage('Адрес скопирован')
    } catch {
      setCopyMessage('Не удалось скопировать. Выделите адрес и скопируйте вручную.')
    }
  }

  return <div className="panel-layout">
    <aside className="panel-sidebar">
      <p className="sidebar-label">Пользовательская панель</p>
      <nav aria-label="Разделы пользователя">{sections.map(({ id, label, icon: Icon }) =>
        <button key={id} className="sidebar-button" aria-current={section === id ? 'page' : undefined} onClick={() => setSection(id)}><Icon size={18}/>{label}</button>)}</nav>
      <p className="sidebar-note">Всё для начала работы с RevEx Desktop и Revit.</p>
    </aside>
    <div className="panel-content">
      <section className="page-intro"><p className="eyebrow">RevEx · рабочее пространство</p><h1>{sections.find(item => item.id === section)?.label}</h1>
        <p>Установите приложения, подключитесь к серверу и работайте с библиотекой в Desktop.</p></section>
      {section === 'downloads' && <DesktopDownloads/>}
      {section === 'changes' && <ReleaseNotes/>}
      {section === 'connection' && <section className="connection-card">
        <h2>Адрес сервера</h2><p>Укажите этот адрес в настройках подключения RevEx Desktop.</p>
        <div className="copy-address"><code>{desktopApiUrl}</code><button className="release-button secondary" onClick={() => void copyAddress()}><Copy size={16}/>Копировать</button></div>
        <p role="status">{copyMessage}</p>
        <p className="connection-note">На другом компьютере используйте сетевое имя или IP сервера вместо localhost. Адрес уточните у администратора.</p>
        <h2>Первый вход</h2><ol className="instruction-list"><li>Запустите Desktop и откройте настройки подключения.</li><li>Укажите адрес сервера и сохраните настройки.</li><li>Войдите через открывшуюся страницу авторизации RevEx.</li><li>Вернитесь в Desktop и откройте библиотеку.</li></ol>
      </section>}
      {section === 'help' && <section className="connection-card help-card">
        <h2>Начало работы</h2>
        <details open><summary>Как установить Desktop?</summary><p>В разделе «Установка» скачайте пакет для Windows или вашей архитектуры macOS. Запустите установщик, затем откройте приложение и настройте подключение.</p></details>
        <details><summary>Как установить плагин Revit?</summary><p>Закройте Revit. Скачайте установщик для вашей версии Revit, выполните установку и снова запустите Revit. Обновления плагина устанавливаются вручную.</p></details>
        <details><summary>Не удаётся подключиться к серверу</summary><p>Проверьте адрес API, доступ к сети организации и VPN. localhost указывает на ваш компьютер: для удалённого сервера нужен его сетевой адрес. Передайте администратору текст ошибки и версию приложения.</p></details>
        <details><summary>Где получить права доступа?</summary><p>Обратитесь к администратору RevEx. Он проверит вашу учётную запись и назначенные роли. Установщики доступны без роли администратора.</p></details>
        {helpUrl && <a className="release-button secondary" href={helpUrl} target="_blank" rel="noopener noreferrer">Открыть документацию</a>}
      </section>}
    </div>
  </div>
}
