# Tandem

Jira-like issue tracker for a two-person team. Monorepo: .NET 10 API + Vue 3 SPA + PostgreSQL 17, run with Docker Compose (development) and Docker Swarm (course project deployment). Code, identifiers and commits are in English; README.md and `docs/` are Hungarian (course submission).

## Structure

- `backend/src/Tandem.Api` — Minimal API endpoints grouped per feature in `Features/<Feature>/` (endpoints, request/response DTO records, FluentValidation validators in one place); cross-cutting helpers in `Common/`; `Program.cs` wires auth, ProblemDetails, Serilog, health, OpenAPI.
- `backend/src/Tandem.Domain` — entities, enums, domain logic (`Issue.Update`/`MoveTo` write history, `BoardColumn.Place` re-ranks). No EF or ASP.NET dependencies beyond Identity's `IdentityUser`.
- `backend/src/Tandem.Infrastructure` — `TandemDbContext`, EF configurations (`Configurations/`), migrations, seeding (`Seeding/`), DI (`AddInfrastructure`).
- `backend/tests/Tandem.Tests` — xUnit; `Domain/` unit tests, API integration tests via `TandemApiFactory` (WebApplicationFactory + Testcontainers PostgreSQL, needs Docker).
- `frontend/src` — `api/` typed fetch client + DTO types, `stores/` Pinia, `views/`, `components/`, `router/`.
- `frontend/nginx/` — production SPA hosting: `default.conf.template` (envsubst at start; `/api` proxy to `${API_UPSTREAM}`, `tasks.api:8080` in Swarm, `api:8080` in compose, with failover to the next replica and a last GET attempt via the VIP `${API_FALLBACK}`), `api-proxy.conf` and `security-headers.conf` (included in every location).
- `stack.yml`, `swarm.env.example`, `scripts/` — Docker Swarm deployment; `scripts/tests/` — Swarm tests writing to `docs/evidence/`; `docs/` — Hungarian course documentation.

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

## Docker Swarm

```bash
cp swarm.env.example swarm.env       # STACK_NAME=tandemswarm, TANDEM_VERSION, WEB_PORT, PUBLIC_URL
scripts/swarm-init.sh                # idempotent swarm init + node label tandemswarm.db=true
scripts/create-secrets.sh            # db_password, seed_admin_password, seed_oktato_password (printed once)
scripts/deploy.sh                    # stack deploy, waits until every replica is healthy
TANDEM_TEST_EMAIL=admin@example.com TANDEM_TEST_PASSWORD=... scripts/tests/run-all.sh [--no-external]
scripts/demo.sh status|kill-api|stop-api|kill-web|scale-api N|restart-db|watch
scripts/teardown.sh [--volumes]
```

- Services: `web` ×2 (only published port) → `api` ×2 → `db` ×1 (named volume, placement on the labelled node, stop-first). Overlays: `edge`, `backend` (internal). Public HTTPS: a Cloudflare Tunnel outside the repo maps https://tandem.kopa-app.com (`PUBLIC_URL`) to the published web port.
- Secrets are files under `/run/secrets`; the API reads them with `AddKeyPerFile` (file name = config key, e.g. `Database__Password`, added to the password-less `ConnectionStrings:Default` by `BuildConnectionString`).
- Multi-replica rules: start-up work (migrate, seed, data protection key) only in `DatabaseInitializer.InitializeAsync` under the advisory lock; no in-memory state; migrations must stay backward compatible (start-first rolling updates run old and new API side by side). Do not enable `EnableRetryOnFailure` (conflicts with the issue-creation transaction).
- Health: `/health/live` (no dependencies) is the container healthcheck; `/health` includes the database. Every API response carries `X-Served-By`, every nginx response `X-Served-By-Web`.
- On the host use `127.0.0.1:<WEB_PORT>`, never `localhost`: on Linux the Swarm ingress forwards IPv4 only, and `::1` is accepted by dockerd but hangs.
- Images: base images pinned to exact patch versions; app images tagged `1.2.3` (from `v*` git tags) or `sha-xxxxxxx`, never `latest`. Stack files must not use `build`, `depends_on`, `container_name`, `restart`; validate with `docker stack config -c stack.yml`.
- Scripts must run on macOS bash 3.2 (no associative arrays, `mapfile`, `${var,,}`; guard empty arrays under `set -u`).

## Conventions

- API: every route lives under `/api` and requires auth except `POST /api/auth/login`. Return DTO records, never entities. Errors are ProblemDetails (`Problems.NotFound/Conflict/Invalid`), request validation via `.Validate<TRequest>()` + an `AbstractValidator<TRequest>`. Enums travel as strings.
- Issues are addressed by project key + number (`/api/projects/TAN/issues/12`); numbers come only from `AllocateIssueNumberAsync` inside the creating transaction.
- Every issue field change goes through `Issue.Update`/`MoveTo` so history stays complete.
- Database naming is snake_case (EFCore.NamingConventions). Time is `DateTimeOffset` UTC via the injected `TimeProvider`.
- Frontend: all calls go through `src/api` (relative `/api`, cookies, no CORS). Markdown is rendered only via `MarkdownView` (DOMPurify). Tailwind utilities with `dark:` variants; shared classes (`btn-primary`, `input`, `card`, ...) are `@utility` definitions in `src/assets/main.css`.
- Config only via environment / `.env` (see `.env.example`); never commit `.env`.
- Default branch: `master` (image publishing runs on pushes to it).
- Commits: Conventional Commits (`feat(api): ...`, `fix(web): ...`, `chore: ...`). CI must be green: backend build + test, frontend lint + format check + type-check + build.
