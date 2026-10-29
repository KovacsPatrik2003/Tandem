# Tandem

Jira-like issue tracker for a two-person team. Monorepo: .NET 10 API + Vue 3 SPA + PostgreSQL 17, run with Docker Compose. Code, identifiers, commits and docs are in English.

## Structure

- `backend/src/Tandem.Api` — Minimal API endpoints grouped per feature in `Features/<Feature>/` (endpoints, request/response DTO records, FluentValidation validators in one place); cross-cutting helpers in `Common/`; `Program.cs` wires auth, ProblemDetails, Serilog, health, OpenAPI.
- `backend/src/Tandem.Domain` — entities, enums, domain logic (`Issue.Update`/`MoveTo` write history, `BoardColumn.Place` re-ranks). No EF or ASP.NET dependencies beyond Identity's `IdentityUser`.
- `backend/src/Tandem.Infrastructure` — `TandemDbContext`, EF configurations (`Configurations/`), migrations, seeding (`Seeding/`), DI (`AddInfrastructure`).
- `backend/tests/Tandem.Tests` — xUnit; `Domain/` unit tests, API integration tests via `TandemApiFactory` (WebApplicationFactory + Testcontainers PostgreSQL, needs Docker).
- `frontend/src` — `api/` typed fetch client + DTO types, `stores/` Pinia, `views/`, `components/`, `router/`.
- `frontend/nginx.conf` — production SPA hosting + `/api` proxy to `api:8080`.

## Commands

```bash
# Everything in Docker, dev mode (override: dotnet watch + Vite HMR, db on 5432, api on 5098)
cp .env.example .env
docker compose up --build            # UI: http://localhost:8080, Scalar: http://localhost:5098/scalar

# Production images locally
docker compose -f docker-compose.yml up --build

# Backend (from backend/)
dotnet build
dotnet test                          # needs Docker for Testcontainers
dotnet run --project src/Tandem.Api  # uses appsettings.Development.json (db on localhost:5432)

# Frontend (from frontend/)
npm ci
npm run dev                          # proxies /api to http://localhost:5098 (override with API_PROXY_TARGET)
npm run lint && npm run type-check && npm run build-only
```

## New migration

```bash
cd backend
dotnet tool restore
dotnet ef migrations add <Name> --project src/Tandem.Infrastructure --output-dir Migrations
```

The design-time factory needs no running database. Migrations are applied on API startup when `APPLY_MIGRATIONS=true` (default in compose and Development). Review the generated migration before committing.

## Conventions

- API: every route lives under `/api` and requires auth except `POST /api/auth/login`. Return DTO records, never entities. Errors are ProblemDetails (`Problems.NotFound/Conflict/Invalid`), request validation via `.Validate<TRequest>()` + an `AbstractValidator<TRequest>`. Enums travel as strings.
- Issues are addressed by project key + number (`/api/projects/TAN/issues/12`); numbers come only from `AllocateIssueNumberAsync` inside the creating transaction.
- Every issue field change goes through `Issue.Update`/`MoveTo` so history stays complete.
- Database naming is snake_case (EFCore.NamingConventions). Time is `DateTimeOffset` UTC via the injected `TimeProvider`.
- Frontend: all calls go through `src/api` (relative `/api`, cookies, no CORS). Markdown is rendered only via `MarkdownView` (DOMPurify). Tailwind utilities with `dark:` variants; shared classes (`btn-primary`, `input`, `card`, ...) are `@utility` definitions in `src/assets/main.css`.
- Config only via environment / `.env` (see `.env.example`); never commit `.env`.
- Default branch: `master` (image publishing runs on pushes to it).
- Commits: Conventional Commits (`feat(api): ...`, `fix(web): ...`, `chore: ...`). CI must be green: backend build + test, frontend lint + format check + type-check + build.
