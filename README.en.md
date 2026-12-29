# OrquestradorCompras

[![CI](https://github.com/Fonsecax/OrquestradorCompras/actions/workflows/ci.yml/badge.svg)](https://github.com/Fonsecax/OrquestradorCompras/actions/workflows/ci.yml)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![Go](https://img.shields.io/badge/Go-1.25-00ADD8?logo=go&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-15-4169E1?logo=postgresql&logoColor=white)
![License](https://img.shields.io/badge/license-MIT-green)

[Português (Brasil)](README.md) · **English**

Open-source platform (MIT license) that brings purchases, packages and delivery events into a single dashboard. The project combines an ASP.NET Core API, a static web frontend, a Go email scraper and PostgreSQL. The application UI is currently in Brazilian Portuguese; this English README documents the project for international contributors.

## Architecture

```text
Gmail (OAuth 2.0, read-only)
        │
        ▼
scraper (Go) ──POST /api/importacao/email──▶ ASP.NET Core API ──▶ PostgreSQL
        │            + sync status                ▲      │
        └─────────────────────────────────────────┘      └──▶ LinkTrack (tracking)
                                                           ▲
                                          Web frontend ────┘ (nginx / same origin)
```

- **API**: ASP.NET Core 10, Entity Framework Core, PostgreSQL, JWT, and a background service that queries LinkTrack to update package status.
- **Web**: static HTML, CSS and JavaScript (no build step) with sign-up/login, session restore after reload, dashboard, filters, purchase details, data privacy controls and Gmail sync status. In production nginx serves it and proxies `/api` and `/health` to the API (same origin, no CORS).
- **Worker (`cmd/scraper`)**: authenticates with Gmail via read-only OAuth 2.0 (`scraper auth`), reads messages incrementally, extracts tracking codes from subject/body, posts events to the API with a revocable integration key and reports sync status.
- **Worker (`main.go` / `cmd/updater`)**: local tracking simulator; **do not** use it in production.
- **Infrastructure**: Docker Compose (db, api, web), multi-stage Dockerfiles, Entity Framework migrations and a Traefik deployment override for the VPS.

## Two authentication layers

The system has two separate logins:

1. **Dashboard login (email + password)**: creates the user account, issues the JWT and protects purchases, packages and personal data. Passwords are hashed with PBKDF2-SHA512 and verified in constant time; the frontend keeps the token only in `sessionStorage` and validates it through `GET /api/auth/me` on reload.
2. **Gmail authentication (OAuth 2.0)**: grants the scraper read-only access (`gmail.readonly`). It is independent from the dashboard login and runs once via `scraper auth` (or `go run ./cmd/scraper auth`), storing `token.json` outside Git. The scraper posts messages to the API using `EMAIL_INGESTION_KEY` and the mailbox owner configured in `EMAIL_INGESTION_USER_ID`.

Without the Gmail OAuth token the scraper cannot read messages; without the dashboard login the user cannot see the data. The UI shows the last Gmail sync status so this is visible.

## Current features

- Sign-up and login with JWT, clear error messages, logout, session restore and per-IP login rate limiting.
- Dashboard with summary cards, package timeline, search and status filter.
- Purchase list with search and on-demand detail (linked items and packages).
- Manual package and purchase creation from the UI.
- Data export and account deletion (LGPD), including sync status.
- Idempotent email ingestion with order, payment, shipping and delivery classification.
- Gmail scraper with read-only OAuth, dedicated auth command, persisted token refresh, pagination, message body extraction, incremental cursor and sync reporting.
- Background external tracking lookup (LinkTrack).
- Configurable CORS, protective HTTP headers, `ProblemDetails` errors and non-root containers.

> The main flow runs locally. For production, observability, privacy review and additional integration tests are still recommended; see the [Roadmap](#roadmap).

## Quick start

Requirements: Docker + Docker Compose, Git, .NET SDK 10 and Go 1.25.4 (for local development/tests outside Docker).

1. Copy `.env.example` to `.env`.
2. Set `DB_PASSWORD`, a random `JWT_KEY` with at least 32 characters and a random `EMAIL_INGESTION_KEY`.
3. Review `CORS_ALLOWED_ORIGINS` (for same-origin nginx usage, `http://localhost:8080`).
4. Set `EMAIL_INGESTION_USER_ID` to the id of the mailbox owner user (see below).
5. Start the stack:

```bash
docker compose up -d --build
```

The frontend is available at `http://localhost:8080` (nginx proxies `/api` and `/health` to the API) and the API at `http://localhost:5190`. PostgreSQL is bound only to `127.0.0.1:5432`.

To obtain `EMAIL_INGESTION_USER_ID`: create an account in the frontend and call `GET /api/usuarios` with the login token, or query the `"Usuarios"` table. After changing `.env`, run `docker compose up -d` to recreate the API.

To serve the frontend without Docker:

```bash
python3 -m http.server 8080 -d Orquestrador.Web
```

In that case the frontend on `localhost` defaults to `http://localhost:5190` as the API. To target another API, edit `Orquestrador.Web/config.js` or set `window.ORQUESTRADOR_API_URL` before loading `app.js`.

Useful commands:

```bash
docker compose ps
docker compose logs -f api
docker compose logs -f web
docker compose down
```

To include the tracking simulator locally:

```bash
docker compose --profile demo up -d --build
```

## Development

```bash
dotnet restore Orquestrador.slnx
dotnet build Orquestrador.Api/Orquestrador.Api.csproj --no-restore --configuration Release
dotnet test Orquestrador.Api.Tests/Orquestrador.Api.Tests.csproj --no-restore --configuration Release
dotnet run --project Orquestrador.Api
```

```bash
cd Orquestrador.Worker
go test ./...
go vet ./...
go run ./cmd/updater   # tracking simulator
go run ./cmd/scraper auth   # authorize Gmail once and save the token
go run ./cmd/scraper        # sync emails (same as `scraper sync`)
```

The scraper requires local OAuth credentials (`Orquestrador.Worker/cmd/scraper/credentials.json` and `token.json`, configurable via `ORQUESTRADOR_GMAIL_CREDENTIALS_PATH` and `ORQUESTRADOR_GMAIL_TOKEN_PATH`). Never commit `credentials.json`, `token.json`, passwords or tokens. In production use absolute paths outside the repository with `600` permissions.

The incremental cursor lives at `ORQUESTRADOR_SYNC_STATE_PATH` (in Compose, volume `workerstate` mounted at `/app/state/sync_state.json`). It stores the last successful sync and the `internalDate` of the last handled message, so the Gmail query can overlap the day without reprocessing old messages or skipping same-day ones.

## Configuration

| Variable | Purpose |
|---|---|
| `DB_PASSWORD` | local PostgreSQL password |
| `JWT_KEY` | JWT signing key, minimum 32 characters |
| `JWT_ISSUER` / `JWT_AUDIENCE` | token validation |
| `CORS_ALLOWED_ORIGINS` | allowed origins (comma-separated) |
| `EMAIL_INGESTION_KEY` | revocable key used by the scraper to post emails and sync status |
| `EMAIL_INGESTION_USER_ID` | owner of the imported mailbox |
| `ORQUESTRADOR_API_URL` | API URL used by the scraper (in the current deployment, `https://compras.fonsecax.dev`) |
| `ORQUESTRADOR_INTEGRATION_KEY` | integration key used by the scraper (must equal `EMAIL_INGESTION_KEY`) |
| `ORQUESTRADOR_SYNC_STATE_PATH` | persisted Gmail sync cursor file |
| `ORQUESTRADOR_GMAIL_CREDENTIALS_PATH` | Google Cloud OAuth Desktop credentials JSON |
| `ORQUESTRADOR_GMAIL_TOKEN_PATH` | OAuth token file created by `scraper auth` |
| `ORQUESTRADOR_GMAIL_REQUEST_DELAY_MS` | delay between message reads to respect Gmail quota (default `300` ms; automatic retry on quota 403/429) |
| `COMPRAS_DOMAIN` | public frontend domain in the VPS override (default `compras.fonsecax.dev`) |
| `DATABASE_URL` | PostgreSQL connection used by the simulator worker |
| `LINKTRACK_USER` / `LINKTRACK_TOKEN` | external tracking service |

Read [SECURITY.md](SECURITY.md) before configuring integrations.

## Main endpoints

- `POST /api/auth/register`
- `POST /api/auth/login`
- `GET /api/auth/me` (authenticated)
- `GET /api/usuarios` (authenticated)
- `DELETE /api/usuarios/me`
- `GET /api/usuarios/me/export`
- `GET /api/compras`
- `GET /api/compras/{id}`
- `POST /api/compras`
- `POST /api/importacao/email` (integration key or JWT)
- `POST /api/importacao/sync-status` (integration key or JWT)
- `GET /api/importacao/status` (authenticated)
- `GET /api/pacotes`
- `POST /api/pacotes`
- `GET /api/pacotes/status-consultor`
- `GET /health`

Protected endpoints require `Authorization: Bearer <token>`.

## Quality and security

CI validates a warning-free build and xUnit tests for the API, plus `go test` and `go vet` for the worker. The project avoids committed secrets, restricts CORS, applies per-IP login rate limiting, sets security headers and CSP on the frontend, escapes all API content via `textContent` (never `innerHTML`), and runs containers as non-root users.

## Roadmap

- Connect/revoke Gmail directly from the web UI (currently `scraper auth` + server-side token).
- Import order/payment emails without tracking codes too, grouping them by order number.
- API integration and contract tests against real PostgreSQL.
- Review screen for low-confidence extractions.
- Observability, retries and dead-letter queue for the email pipeline.
- Replace the simulator worker with a real tracking update worker.
- 1.0 release with hosted demo and synthetic data.

## Deployment

The step-by-step VPS guide with Traefik, HTTPS via Cloudflare DNS-01, Gmail OAuth and backups is in [docs/DEPLOY_VPS.md](docs/DEPLOY_VPS.md) (Portuguese).

## Contributing

Run the build, tests and Compose before opening a contribution. Do not include real email data, tokens, credentials or purchase information. See [CONTRIBUTING.md](CONTRIBUTING.md) and [SECURITY.md](SECURITY.md).
