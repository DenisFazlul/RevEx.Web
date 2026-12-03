# RevEx Web guide

Scope: this RevEx.Web repository, including Backend/RevEx, Frontend, Keycloak and Compose.
This checkout has one Git root; do not assume Backend/RevEx is a nested repository.
Project documentation lives in root docs/ beside docker-compose.yml.

## Backend

| Path | Responsibility |
| --- | --- |
| `Backend/RevEx/RevEx.Api/` | Composition root, controllers, Swagger, JWT validation. |
| `Backend/RevEx/RevEx.Application/` | Content use cases and persistence/storage/identity abstractions. |
| `../RevEx.Domain/src/RevEx.Domain/` | Entities. |
| `Backend/RevEx/RevEx.Infrastructure/` | EF Core PostgreSQL repositories, file storage and releases. |

Key files:

- `RevEx.Api/Startup.cs` — DI, migration/seeding, CORS, Swagger, JWT middleware and endpoints.
- `RevEx.Api/Program.cs` — public partial Program marker used by integration hosting.
- `RevEx.Api/Controllers/` — HTTP contract; inspect these before changing clients.
- `RevEx.Api/appsettings.json` — standalone issuer/audience settings.

Preserve dependency direction: `Api -> Application/Infrastructure`,
`Infrastructure -> Application/Domain`, and `Application -> Domain`. Catalog, content, versions, files, history and subscriptions controllers delegate to Application services. Each catalog entity has its own repository interface inheriting the common CRUD contract IRepository<T>, and a concrete PostgreSQL implementation inheriting PostgresRepository<TEntity>. Keep entity-specific methods in their specialized interfaces. Repositories persist each mutation immediately; there is no UnitOfWork. Do not inject persistence contexts or repositories into controllers.
Shared transport DTOs live in ../RevEx.Domain/src/RevEx.Contracts; Domain has no reference to Contracts.
Compose persists every database entity in PostgreSQL and files in named volumes.
Apply PostgreSQL migrations once in Startup.cs with a scoped PostgresDbContext and Database.MigrateAsync before seeding and starting hosted services. Persistence interfaces, stores, background workers and PostgresContextFactory must not expose or invoke migration initialization methods.
Do not enable EF lazy loading. Load required relations explicitly, project DTOs in SQL,
and add batch repository methods instead of issuing a database query inside a loop.

All mapped controller endpoints are protected by default. Keep middleware order as
`UseCors`, `UseAuthentication`, `UseAuthorization`, then `MapControllers`.

Run from `WEB/Backend/RevEx/`:

```bash
dotnet build RevEx.sln
dotnet run --project RevEx.Api/RevEx.Api.csproj
```

## Frontend

Use the shared RevEx design code in `../AGENTS.md` for Frontend and the Keycloak theme.
Before adding or changing frontend screens, read `Frontend/STYLEGUIDE.md` and reuse its Desktop-derived tokens, layout and shared control classes.

- Entry: `Frontend/src/main.tsx`.
- State and pathname-based navigation: `Frontend/src/App.tsx`.
- API types and requests: `Frontend/src/api.ts`.
- Pages: `Frontend/src/pages/`; shared UI: `Frontend/src/components/ui.tsx`.
- Styling: `Frontend/src/styles.css`.

The frontend has no router library. Reuse existing patterns before adding dependencies
or a state-management layer. When API DTOs/routes change, update `src/api.ts` and every
caller. The API is now authenticated; account for bearer-token requirements when
working on live frontend requests.

Run from `WEB/Frontend/`:

```bash
npm run dev
npm run build
```

Vite uses port 5173 and proxies `/api` to `127.0.0.1:8080`.

## Keycloak and Compose

- Compose entry: `WEB/docker-compose.yml`.
- Realm import: `WEB/Keycloak/revex-realm.json`.
- Theme guide: `WEB/Keycloak/README.md`.
- Theme root: `WEB/Keycloak/themes/revex/login/`.

Services and host ports: PostgreSQL 5433, Keycloak 8081, API 8082, frontend 3000;
Kafka is internal at `kafka:9092`. The API container listens on 8080. The API container uses
`http://keycloak:8080/...` to fetch metadata but validates tokens against the public
issuer `http://localhost:8081/realms/revex`. Do not collapse those two values without
testing issuer validation from both host and container.

Run from `WEB/`:

```bash
docker compose config --quiet
jq empty Keycloak/revex-realm.json
docker compose up -d --build
docker compose ps
docker compose logs --tail=100 keycloak revex-api
```

Realm import uses `--import-realm` and `IGNORE_EXISTING`. Updating the JSON does not
overwrite an already imported realm in a running container. In this development setup
Keycloak has no persistent volume, so force-recreating its container reimports it:

```bash
docker compose up -d --force-recreate keycloak
```

Do not use that assumption for a future persistent or production Keycloak database.

## Verification

- Backend change: build the backend solution, then rebuild the image and recreate the API container from the repository root with `docker compose up -d --build --force-recreate revex-api`. Verify startup with `docker compose ps revex-api` and `docker compose logs --tail=100 revex-api`.
- Frontend change: run the frontend production build.
- Contract change: build every affected client and server.
- Keycloak/theme change: validate Compose/JSON, restart Keycloak, request a real OIDC
  authorization URL with `prompt=login`, and check Keycloak logs for template errors.
- Never edit `node_modules`, `dist`, `bin`, `obj`, or `tsconfig.tsbuildinfo`.

## C# file layout

Keep one declared type per file, including records, enums, interfaces and test helpers. Name each file after its type. Keep top-level startup statements in Startup.cs and the public Program declaration in Program.cs.

Persistence contains contexts, mapping and migrations. PostgreSQL data-access implementations
live in Repositories; messaging and notification features keep
their specialized stores beside their feature code. See docs/CLEAN_ARCHITECTURE.md.
