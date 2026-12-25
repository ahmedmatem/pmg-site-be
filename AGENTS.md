# Pmg working agreements

- Inspect the working tree and applicable instructions before editing. Work on ai. Preserve existing files and user changes. Never modify master or force push. Summarize and wait for explicit approval before committing or pushing.
- Domain has no project dependencies. Application references Domain. Infrastructure references Application and Domain. Api references Application and uses Infrastructure only for dependency registration.
- Use .NET 10, stable packages, nullable reference types, file-scoped namespaces, four-space indentation and async I/O with cancellation tokens.
- Keep MVC controllers thin under /api/v1. Put use cases, validation, DTOs and contracts in Application. Return explicit response models and ProblemDetails. Never serialize EF entities directly.
- Keep Npgsql, PmgSiteDbContext, entity mappings and reviewed migrations in Infrastructure. Register mappings when adding entities. Avoid automatic production migrations.
- Keep credentials in environment variables or secret storage. Never track .env, log secrets or return connection details. Restrict CORS to configured origins. Validate active status and security stamps on every authenticated request. Serialize administrator writes under the shared PostgreSQL transaction lock. Require antiforgery on all unsafe methods. Never log credentials, cookies or tokens.
- Update README and relevant Bulgarian docs with behavioral or setup changes. Regenerate the Word guide using scripts/generate-docs.py and inspect the output.
- Add xUnit coverage with each behavior change. Run dotnet restore, dotnet build and dotnet test. For database changes apply migrations to disposable PostgreSQL and run with RUN_POSTGRES_TESTS=1. Never use SQLite to validate PostgreSQL behavior. Report skipped checks and environment limits.
