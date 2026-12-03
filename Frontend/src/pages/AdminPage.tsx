import { useState } from 'react'
import { ExternalLink, History, Monitor, Package, Shield, Users } from 'lucide-react'
import { RevitReleases } from '../components/RevitReleases'
import { DesktopReleaseAdmin } from '../components/DesktopReleaseAdmin'
import { DesktopUpdateHistory } from '../components/DesktopUpdateHistory'
import { keycloakRealmUrl } from '../config'

const sections = [
  { id: 'users', label: 'Пользователи и доступ', icon: Users },
  { id: 'releases', label: 'Релизы Desktop', icon: Monitor },
  { id: 'revit', label: 'Релизы плагина', icon: Package },
  { id: 'history', label: 'Загрузки и обновления', icon: History },
] as const

function UsersPanel() {
  return <>
    <section className="connection-card">
      <span className="connection-icon"><Users size={22}/></span>
      <h2>Учётные записи</h2>
      <p>Создавайте пользователей, блокируйте доступ и управляйте учётными записями в консоли Keycloak, в пространстве revex.</p>
      <a className="release-button" href={`${keycloakRealmUrl}/users`} target="_blank" rel="noopener noreferrer">Открыть пользователей<ExternalLink size={16}/></a>
      <p className="connection-note">Для консоли нужна отдельная учётная запись администратора Keycloak с правами управления realm revex. Роль revex-administrator в RevEx сама по себе этих прав не даёт.</p>
      <h3>Как добавить пользователя</h3>
      <ol className="instruction-list">
        <li>Нажмите «Открыть пользователей» и войдите в консоль Keycloak под её администратором.</li>
        <li>Убедитесь, что выбран realm <strong>revex</strong>. Пользователей RevEx создавайте в нём.</li>
        <li>В разделе <strong>Users</strong> нажмите <strong>Add user / Create new user</strong>.</li>
        <li>Заполните <strong>Username</strong> — логин пользователя. Укажите имя, фамилию и email, если они нужны; заполните обязательные поля формы. Сохраните пользователя кнопкой <strong>Create</strong>.</li>
        <li>В карточке пользователя откройте <strong>Credentials</strong> и нажмите <strong>Set password</strong>. Введите начальный пароль и подтверждение.</li>
        <li>Оставьте <strong>Temporary</strong> включённым, чтобы пользователь сменил пароль при первом входе. Сохраните пароль.</li>
        <li>Назначьте роль по инструкции ниже, затем передайте пользователю адрес сервера, логин и начальный пароль по принятому в организации каналу.</li>
      </ol>
    </section>
    <section className="connection-card">
      <span className="connection-icon"><Shield size={22}/></span><h2>Роли и права</h2>
      <p>Выберите роль по задачам сотрудника. В RevEx настроены три роли realm:</p>
      <div className="permission-row"><strong>revex-user</strong><span>Просмотр каталога и контента. Для сотрудников, которым нужна работа с библиотекой без редактирования.</span></div>
      <div className="permission-row"><strong>revex-moderator</strong><span>Создание и редактирование контента, версий и файлов. Включает права revex-user.</span></div>
      <div className="permission-row"><strong>revex-administrator</strong><span>Полный доступ к RevEx: справочники каталога, административная панель, релизы и история обновлений. Включает права revex-moderator и revex-user.</span></div>
      <h3>Как назначить роль</h3>
      <ol className="instruction-list">
        <li>Откройте <strong>Users</strong> в realm <strong>revex</strong>, найдите пользователя по логину и откройте его карточку.</li>
        <li>Перейдите на вкладку <strong>Role mapping</strong> и нажмите <strong>Assign role</strong>.</li>
        <li>В окне выбора переключите фильтр на <strong>Filter by realm roles</strong>, если показаны роли клиентов.</li>
        <li>Выберите <strong>revex-user</strong>, <strong>revex-moderator</strong> или <strong>revex-administrator</strong> и нажмите <strong>Assign</strong>. Достаточно назначить одну подходящую роль: младшие права наследуются.</li>
        <li>Проверьте назначение в списке ролей пользователя. Наследуемые права отмечаются как <strong>Inherited</strong>.</li>
        <li>Попросите пользователя выйти из RevEx и войти заново, чтобы получить токен с актуальными правами.</li>
      </ol>
      <p className="connection-note">Чтобы понизить права, сначала снимите старшую роль через Unassign, затем назначьте нужную. Например, добавление revex-user не отменяет уже назначенную revex-administrator. Наследуемую роль меняют через роль или группу, от которой она получена.</p>
      <p>Установка, помощь и описания изменений в пользовательской веб-панели доступны без назначения роли.</p>
      <a className="release-button secondary" href={`${keycloakRealmUrl}/roles`} target="_blank" rel="noopener noreferrer">Открыть роли<ExternalLink size={16}/></a>
      <p className="connection-note"><a href="https://www.keycloak.org/docs/latest/server_admin/index.html" target="_blank" rel="noopener noreferrer">Руководство администратора Keycloak</a></p>
    </section>
  </>
}

export function AdminPage() {
  const [section, setSection] = useState<string>('users')
  return <div className="panel-layout">
    <aside className="panel-sidebar">
      <p className="sidebar-label">Административная панель</p>
      <nav aria-label="Разделы администрирования">{sections.map(({ id, label, icon: Icon }) => <button key={id} className="sidebar-button" aria-current={section === id ? 'page' : undefined} onClick={() => setSection(id)}><Icon size={18}/>{label}</button>)}</nav>
      <p className="sidebar-note">Управление доступом и приложениями организации.</p>
    </aside>
    <div className="panel-content">
      <section className="page-intro admin-intro"><p className="eyebrow">Администрирование</p><h1>{sections.find(item => item.id === section)?.label}</h1>
        <p>{section === 'users' ? 'Учётные записи и права доступа к RevEx.' : 'Публикуйте версии приложений и следите за их распространением.'}</p></section>
      {section === 'users' ? <UsersPanel/> : section === 'history' ? <DesktopUpdateHistory/> : section === 'revit' ? <RevitReleases admin/> : <DesktopReleaseAdmin/>}
    </div>
  </div>
}
