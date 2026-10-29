# Tandem

A small, Jira-like issue tracker built for a team of two: projects, a Kanban board with drag & drop, a filterable backlog, markdown descriptions and comments, labels, and a full change history per issue.

**Stack:** .NET 10 (ASP.NET Core Minimal API, EF Core + Npgsql, Identity cookie auth) · Vue 3 + Vite + TypeScript (Pinia, Vue Router, Tailwind CSS) · PostgreSQL 17 · Docker Compose (multi-arch images: `linux/amd64`, `linux/arm64`).

## Quick start

Requires Docker with Compose v2.

```bash
cp .env.example .env   # then set passwords and the two users
docker compose -f docker-compose.yml up --build -d
```

Open http://localhost:8080 and sign in with one of the users from `.env`. There is no registration: the two users are created on the first start from `TANDEM_USER1_*` / `TANDEM_USER2_*`. Changing those variables later does not modify existing users.

Using the published images instead of building:

```bash
docker compose -f docker-compose.yml pull
docker compose -f docker-compose.yml up -d
```

## Development

`docker compose up --build` (without `-f`) also loads `docker-compose.override.yml`, which runs the API under `dotnet watch` and the frontend on the Vite dev server, with the source mounted for hot reload:

| Service | URL |
|---|---|
| Web (Vite) | http://localhost:8080 |
| API + Scalar UI | http://localhost:5098/scalar |
| PostgreSQL | localhost:5432 |

To run outside Docker, start only the database (`docker compose up -d db`), then:

```bash
cd backend && dotnet run --project src/Tandem.Api     # http://localhost:5098, dev users alice@tandem.local / bob@tandem.local
cd frontend && npm ci && npm run dev                  # http://localhost:5173
```

Tests: `cd backend && dotnet test` (integration tests start PostgreSQL with Testcontainers, so Docker must be running). Frontend checks: `npm run lint`, `npm run type-check`, `npm run build-only`.

See [CLAUDE.md](CLAUDE.md) for the project layout, conventions and how to add a migration.

## Configuration

All configuration comes from environment variables; Compose reads them from `.env`. [.env.example](.env.example) lists every variable:

| Variable | Purpose |
|---|---|
| `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD` | Database (the password is used in a connection string: avoid `;`) |
| `ASPNETCORE_ENVIRONMENT` | `Production` or `Development` (enables OpenAPI + Scalar) |
| `APPLY_MIGRATIONS` | Apply EF Core migrations and seed users on startup |
| `TANDEM_USER{1,2}_EMAIL/_PASSWORD/_NAME` | The two seeded users |
| `WEB_PORT`, `API_PORT`, `DB_PORT` | Published ports (`API_PORT`/`DB_PORT` only in dev) |
| `IMAGE_PREFIX`, `IMAGE_TAG` | Image names used by Compose |

The API health check is `GET /health` (includes the database).

## CI/CD

GitHub Actions ([.github/workflows/ci.yml](.github/workflows/ci.yml)) runs on every push and pull request: backend build + tests, frontend lint, format check, type-check and build. Pushes to `master` additionally build multi-arch images and publish them to GHCR as `ghcr.io/<owner>/tandem-api` and `ghcr.io/<owner>/tandem-web` (`latest` and `sha-<commit>` tags).
