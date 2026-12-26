# Pmg working agreements

- Inspect the working tree and applicable instructions before editing. Work on ai. Preserve existing files and user changes. Never modify master or force push. Summarize and wait for explicit approval before committing or pushing.
- Domain has no project dependencies. Application references Domain. Infrastructure references Application and Domain. Api references Application and uses Infrastructure only for dependency registration.
- Use .NET 10, stable packages, nullable reference types, file-scoped namespaces, four-space indentation and async I/O with cancellation tokens.
- Keep MVC controllers thin under /api/v1. Put use cases, validation, DTOs and contracts in Application. Return explicit response models and ProblemDetails. Never serialize EF entities directly.
- Keep Npgsql, PmgSiteDbContext, entity mappings and reviewed migrations in Infrastructure. Register mappings when adding entities. Avoid automatic production migrations.
- Keep credentials in environment variables or secret storage. Never track .env, log secrets or return connection details. Restrict CORS to configured origins. Validate active status and security stamps on every authenticated request. Serialize administrator writes under the shared PostgreSQL transaction lock. Require antiforgery on all unsafe methods. Never log credentials, cookies or tokens.
- Update README and relevant Bulgarian docs with behavioral or setup changes. Regenerate the Word guide using scripts/generate-docs.py and inspect the output.
- Add xUnit coverage with each behavior change. Run dotnet restore, dotnet build and dotnet test. For database changes apply migrations to disposable PostgreSQL and run with RUN_POSTGRES_TESTS=1. Never use SQLite to validate PostgreSQL behavior. Report skipped checks and environment limits.

## Feature boundaries
- Before adding a module, identify domain types, use cases, contracts, technology integrations and routes. Change only related modules.
- Keep Domain independent of frameworks and persistence. Group entities and enums by feature. Keep stable EF type identities when moving files.
- Application references Domain only. Group interfaces in Contracts, use cases in Services, payloads in DTOs and rules in Validation by feature. Use specific operations where needed. Never leak IQueryable, EF, Identity or SDK types through contracts.
- Infrastructure implements persistence, Identity, Storage and Imaging. Keep SQL filtering and paging server-side. Define transaction ownership, indexes, constraints and concurrency checks explicitly. Use Persistence/Migrations for EF changes.
- Thin controllers delegate through Application and return DTOs. Validate input, roles and ownership on the server. Use async I/O, CancellationToken and consistent ProblemDetails.
- Keep buckets private. Authorize before opening an object, derive keys server-side and never log secrets. Do not copy real objects or contact R2 without separate approval.
- Test behavior changes and project references. Verify upgrades and pending model changes against disposable PostgreSQL. Update Markdown and regenerate and review the Word guide each sprint, including intermediate revisions.
