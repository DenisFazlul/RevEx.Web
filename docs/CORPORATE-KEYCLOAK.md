# Подключение корпоративного Keycloak к RevEx

Инструкция для администратора инфраструктуры. Она описывает прямое подключение API, веб-панели и Desktop к внешнему Keycloak. Изменения выполняются в согласованном с организацией realm; действующие настройки корпоративного сервера не заменяются импортом локального стенда.

## 1. Подготовить адреса

Пример значений, которые нужно заменить адресами организации:

| Назначение | Пример |
| --- | --- |
| Базовый адрес Keycloak | `https://sso.example.org` |
| Realm | `revex` |
| Issuer / Authority | `https://sso.example.org/realms/revex` |
| Веб-панель | `https://revex.example.org` |
| API | `https://revex.example.org/api` через reverse proxy |
| Клиент веба | `revex-frontend` |
| Клиент Desktop | `revex-desktop` |
| Audience API | `revex-api` |

Рабочие станции и контейнер API должны иметь доступ к discovery endpoint `https://sso.example.org/realms/revex/.well-known/openid-configuration` и к адресам из этого документа, включая JWKS. Корпоративный сертификат должен быть доверенным в браузере, ОС и контейнере API.

**Ограничение текущего веба:** realm `revex` и client ID `revex-frontend` заданы в `Frontend/src/auth.ts`, а ссылки управления ведут в realm `revex` в `Frontend/src/config.ts`. Один только `VITE_KEYCLOAK_BASE_URL` не меняет эти значения. Для другого корпоративного realm или другого client ID нужно адаптировать эти файлы и подписи панели, затем пересобрать веб. API и Desktop позволяют указать другой realm через Authority.

Если организация не разрешает создавать realm `revex`, согласуйте адаптацию веба под существующий realm. Альтернатива — оставить realm RevEx и настроить корпоративный Keycloak как внешний Identity Provider; это отдельная схема, при которой issuer RevEx не меняется.

## 2. Создать роли и клиентов

В согласованном realm создайте роли **realm**, сохраняя технические имена:

| Имя | Описание |
| --- | --- |
| `revex-user` | RevEx: пользователь — просмотр каталога и контента без редактирования. |
| `revex-moderator` | RevEx: модератор — создание и редактирование контента, версий и файлов; включает права пользователя. |
| `revex-administrator` | RevEx: администратор — полный доступ, включая справочники каталога, управление релизами и историю обновлений; включает права модератора. |

Для `revex-moderator` включите составную роль `revex-user`, для `revex-administrator` — `revex-moderator`. Технические имена имеют префикс `revex-`, русские описания — `RevEx:`. Имена чувствительны к написанию: используйте значения из таблицы.

В существующем realm обновите имена ролей на значения из таблицы, сохраняя назначения сотрудникам и наследование. После обновления API и клиентов выполните новый вход: ранее выданные токены содержат старые названия. Имена учётных записей менять не нужно.

Создайте OIDC-клиенты:

| Параметр | Веб | Desktop |
| --- | --- | --- |
| Client ID | `revex-frontend` | `revex-desktop` |
| Client authentication | Off, публичный клиент | Off, публичный клиент |
| Standard flow | On | On |
| Direct access grants | Off | Off |
| PKCE method | S256 | S256 |
| Valid redirect URIs | `https://revex.example.org/admin` | `http://127.0.0.1:7890/` |
| Valid post logout redirect URIs | `https://revex.example.org/` | По выбранному сценарию выхода Desktop |
| Web origins | `https://revex.example.org` | Для нативного клиента CORS браузера не требуется |

Для API заведите клиент `revex-api` как ресурс, без пользовательских login flows. Secret вебу и Desktop не нужен. Не включайте парольный grant для обхода браузерного входа.

Если нужны дополнительные адреса входа, разрешите каждый используемый callback явно. `localhost` и `127.0.0.1`, разные порты и схемы — разные адреса. Loopback Desktop остаётся локальным адресом рабочей станции даже при внешнем Keycloak.

## 3. Настроить токены

На обоих клиентах (`revex-frontend` и `revex-desktop`) добавьте мапперы через dedicated client scope или общий client scope, подключённый по умолчанию:

- **Audience:** Included Client Audience = `revex-api`, Add to access token = On. API проверяет это значение в `aud`.
- **User Realm Role:** Token Claim Name = `roles`, Multivalued = On, Claim JSON Type = String, Add to access token = On, Add to ID token = On. Поле Realm Role prefix оставьте пустым.
- Сохраните стандартный claim `realm_access.roles`: веб проверяет `revex-administrator` через адаптер Keycloak. Отдельный корневой claim `roles` нужен API.

Если Full scope allowed выключен, включите нужные роли в scope mappings клиентов: назначения пользователю сами по себе не гарантируют попадание роли в токен.

Назначьте сотрудникам роли напрямую или через корпоративные группы. Не назначайте `revex-administrator` всем сотрудникам realm. Права администратора RevEx и права управления самим Keycloak назначаются отдельно.

Текущая конфигурация мапперов находится в `Keycloak/revex-realm.json`. Используйте её как образец отдельных настроек, без импорта тестовых пользователей и паролей в корпоративный realm.

## 4. Переключить API

Для Docker создайте deployment override, например `docker-compose.corporate.yml`:

```yaml
services:
  revex-api:
    environment:
      Authentication__Provider: Keycloak
      Authentication__Providers__Keycloak__Authority: https://sso.example.org/realms/revex
      Authentication__Providers__Keycloak__MetadataAddress: https://sso.example.org/realms/revex/.well-known/openid-configuration
      Authentication__Providers__Keycloak__Audience: revex-api
      Authentication__Providers__Keycloak__RequireHttpsMetadata: "true"
```

При отдельном запуске API эти же параметры находятся в `Authentication:Providers:Keycloak` в `Backend/RevEx/RevEx.Api/appsettings.json`.

Authority должен точно совпадать с `iss` выдаваемого токена. MetadataAddress задаёт путь получения metadata и не заменяет issuer. Внешний Keycloak нельзя оставлять со старым MetadataAddress `http://keycloak:8080/...` из локального Compose.

Применение подготовленного override:

```bash
docker compose -f docker-compose.yml -f docker-compose.corporate.yml config --quiet
docker compose -f docker-compose.yml -f docker-compose.corporate.yml up -d --force-recreate revex-api
```

Исходный Compose сохраняет зависимость API от локального сервиса Keycloak. Внешний issuer от этого не изменится, но локальный контейнер может продолжать запускаться. Если его требуется исключить, отдельно адаптируйте зависимости production Compose. Не останавливайте его до проверки, что остальные компоненты переключены.

## 5. Переключить веб

Создайте `Frontend/.env.production` с адресами организации:

```dotenv
VITE_KEYCLOAK_BASE_URL=https://sso.example.org
VITE_KEYCLOAK_URL=https://sso.example.org/admin/master/console/
VITE_DESKTOP_API_URL=https://revex.example.org/
```

В этом примере `VITE_API_URL` не задаётся: веб обращается к `/api` на своём origin. Настройте reverse proxy с веб-домена на API. `VITE_DESKTOP_API_URL` — базовый адрес сервера для Desktop; он должен соответствовать маршрутизации API, которую использует приложение.

Если API размещён на другом origin, задайте `VITE_API_URL` его базовым адресом и настройте CORS на стороне API. Сейчас `AddFrontendCors` содержит только локальные origins порта 5173: корпоративный origin нужно добавить в конфигурацию политики в коде API и пересобрать API. Переменной окружения для списка origins сейчас нет.

Переменные `VITE_*` применяются при сборке. `environment:` у запущенного nginx-контейнера не меняет собранный JavaScript. Текущий Dockerfile копирует `.env.production` при сборке, а `.env` исключён через `.dockerignore`.

```bash
docker compose -f docker-compose.yml -f docker-compose.corporate.yml up -d --build --force-recreate revex-frontend
```

Не размещайте клиентские секреты или административные пароли в `VITE_*`: эти значения доступны браузеру.

## 6. Переключить Desktop

В конфигурации развёртываемого Desktop укажите:

```json
{
  "AppSettings": {
    "ApiPath": "https://revex.example.org/",
    "Authentication": {
      "Provider": "Keycloak",
      "RedirectUri": "http://127.0.0.1:7890/",
      "Providers": {
        "Keycloak": {
          "Authority": "https://sso.example.org/realms/revex",
          "ClientId": "revex-desktop",
          "Scope": "openid profile",
          "RequireHttpsMetadata": true,
          "RefreshTokenRevocationEndpoint": "https://sso.example.org/realms/revex/protocol/openid-connect/logout"
        }
      }
    }
  }
}
```

Файл-образец: `../RevEx.Desktop/RevEx.Desktop/appsettings.json`. Применяйте параметры к фактической конфигурации установленного приложения с учётом пользовательских настроек. Перезапустите Desktop и выполните новый вход.

## 7. Проверить подключение

1. Откройте discovery endpoint с рабочей станции и проверьте доступность из сети контейнера API. Его `issuer` должен совпасть с Authority.
2. Из веба нажмите «Войти через Keycloak»: должна открыться корпоративная страница входа, затем произойти возврат на `/admin`.
3. Под `revex-administrator` проверьте загрузку административных данных. Под `revex-user` административная панель и защищённые административные API должны быть недоступны.
4. Выполните вход в Desktop, чтение каталога и проверку прав редактирования для соответствующей роли.
5. Проверьте выход, повторный вход и обновление сессии. После изменения роли выйдите и войдите заново.
6. В закрытой диагностике проверьте `iss`, `aud`, `roles` и `realm_access.roles`. Не публикуйте сами токены.

| Ошибка | Что проверить |
| --- | --- |
| `Invalid parameter: redirect_uri` | Полный callback с origin, портом, путём и завершающим слешем |
| API возвращает 401 | Issuer, audience, срок действия, подпись, доступ к JWKS и доверие сертификату |
| API возвращает 403 | Назначенную роль, scope mappings, корневой массив `roles` |
| Веб не пускает администратора | Роль `revex-administrator` в `realm_access.roles`, правильный realm и новый вход |
| Ошибка CORS при входе | Web origins клиента Keycloak |
| Ошибка CORS при запросе API | Origin веба в политике CORS самого API |
| Веб продолжает обращаться к локальному Keycloak | Сборочные переменные Vite, пересборку образа и кеш браузера |

Для отката верните предыдущие deployment-настройки API, веба и Desktop и выполните новый вход. Учётные записи другого realm имеют другие `sub`: перенос пользователей и привязанных к ним данных требует отдельного плана миграции.

Локальные скрипты `Keycloak/configure-*.mjs` используют адрес localhost и учётные данные стенда. Для корпоративного Keycloak используйте согласованную процедуру администрирования организации.

## Источники

- [Руководство администратора Keycloak: роли, scopes, мапперы и audience](https://www.keycloak.org/docs/latest/server_admin/index.html).
- Контракты RevEx: `Backend/RevEx/RevEx.Api/Extensions/AuthenticationServiceCollectionExtensions.cs`, `Frontend/src/auth.ts`, `Frontend/src/config.ts`, `../RevEx.Desktop/RevEx.Desktop/appsettings.json`.
