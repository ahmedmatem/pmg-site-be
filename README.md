# Pmg backend

ASP.NET Core MVC API for the official website of PMG “Academician Nikola Obreshkov”, Razgrad, Bulgaria. The Angular client is a separate project. Sprint 1 covers health, database connectivity and infrastructure. Authentication is planned for Sprint 2.

## Local setup

Install .NET 10 SDK, Docker with Compose v2, Bash and OpenSSL. Run from the repository root on branch `ai`. The following generates a local password on first use. Alternatively copy .env.example to .env and set POSTGRES_PASSWORD to a unique hex value.

```bash
if [ ! -e .env ]; then
  (umask 077; printf 'POSTGRES_PASSWORD=%s\n' "$(openssl rand -hex 24)" > .env)
fi
set -a
source .env
set +a
export ASPNETCORE_ENVIRONMENT=Development
docker compose up -d --wait
dotnet tool restore
dotnet restore
dotnet build
dotnet ef database update -p src/Pmg.Infrastructure -s src/Pmg.Api
RUN_POSTGRES_TESTS=1 dotnet test
ASPNETCORE_ENVIRONMENT=Development AngularOrigin=http://localhost:4200 \
  dotnet run --project src/Pmg.Api --urls http://localhost:5064
```

Only source a trusted .env. Repeat the export step in new shells. Compose loads .env independently. The API and EF tools read environment variables. Keep .env private and out of Git.

## Database

Compose runs PostgreSQL 17 on 127.0.0.1:5432 with database and local user `schoolsite`. Use `docker compose ps` to check health and `docker compose down` to stop it. The volume survives shutdown. Changing POSTGRES_PASSWORD after initialization does not rotate the stored password.

Outside Development, ConnectionStrings:SchoolSite is mandatory. Include Host, Database, Username and appropriate authentication. In Development the fallback uses POSTGRES_PASSWORD with the local defaults. POSTGRES_PORT changes the Compose host port only. For a custom port, set the full connection string as well.

For another PostgreSQL server set `ConnectionStrings__SchoolSite` to a complete Npgsql connection string from a secret store. It overrides the local settings for both the app and EF. Use a disposable database for testing.

InitialBaseline records migration history only. After changing the model, create and review a migration before applying it.

```bash
dotnet ef migrations add DescribeChange -p src/Pmg.Infrastructure -s src/Pmg.Api
dotnet ef database update -p src/Pmg.Infrastructure -s src/Pmg.Api
```

## Verification

Run `dotnet test` without PostgreSQL for the offline suite. It skips one opt-in connectivity test. Set RUN_POSTGRES_TESTS=1 to include that test. The outage test targets an unreachable local port.

| Development URL | Expected result |
| --- | --- |
| http://localhost:5064/api/v1/health | 200 with healthy even during a database outage |
| http://localhost:5064/api/v1/health/ready | 200 with ready or 503 ProblemDetails if connection fails |
| http://localhost:5064/openapi/v1.json | OpenAPI document in Development only |

In Development, AngularOrigin defaults to http://localhost:4200. Use an exact origin without a trailing slash. Credentialed GET, POST, PUT, PATCH and DELETE are allowed by CORS. In Production serve Angular and the API over HTTPS on the same origin.

## Layout

- src/Pmg.Domain holds future business rules and entities.
- src/Pmg.Application defines contracts and future use cases.
- src/Pmg.Infrastructure provides EF Core, Npgsql, migrations and DI registration.
- src/Pmg.Api hosts controllers, middleware and OpenAPI.
- tests/Pmg.UnitTests and tests/Pmg.IntegrationTests use xUnit.
- docs contains the [architecture overview](docs/architecture/overview.md), API, database, security, deployment and sprint notes.

## Bulgarian Word guide

Edit the Bulgarian Markdown sources in docs. Use one paragraph per line, # for chapters, ## for sections, dash bullets and fenced code blocks. The ordered source list is in scripts/generate-docs.py. Regenerate [the Word guide](docs/PmgSite-Documentation.docx) with Python 3.10+.

```bash
python3 -m venv .venv
.venv/bin/python -m pip install -r scripts/requirements.txt
.venv/bin/python scripts/generate-docs.py
```

Add sprint files as docs/sprints/sprint-NN.md with a short summary as the first paragraph after the heading. The generator orders them numerically and uses the latest sprint number for the major version. Each sprint contributes a revision entry.

## CI

GitHub Actions runs on pushes and pull requests targeting ai and master. It uses a fresh PostgreSQL 17 service, applies migrations and runs both suites without deployment. Run the same steps locally with the setup commands above.
