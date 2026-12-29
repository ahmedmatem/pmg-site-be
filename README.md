# Pmg backend

ASP.NET Core MVC API for the official website of PMG “Academician Nikola Obreshkov”, Razgrad, Bulgaria. The Angular client is a separate project. Sprint 2 adds cookie sessions, Identity roles and administrator-managed accounts.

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
export ConnectionStrings__DefaultConnection="Host=127.0.0.1;Database=schoolsite;Username=schoolsite;Password=$POSTGRES_PASSWORD"
RUN_POSTGRES_TESTS=1 dotnet test
ASPNETCORE_ENVIRONMENT=Development AngularOrigin=http://localhost:4200 \
  dotnet run --project src/Pmg.Api --urls http://localhost:5064
```

Only source a trusted .env. Repeat the export step in new shells. Compose loads .env independently. The API and EF tools read environment variables. Keep .env private and out of Git.

## Database

Compose runs PostgreSQL 17 on 127.0.0.1:5432 with database and local user `schoolsite`. Use `docker compose ps` to check health and `docker compose down` to stop it. The volume survives shutdown. Changing POSTGRES_PASSWORD after initialization does not rotate the stored password.

Outside Development, ConnectionStrings:DefaultConnection is mandatory. Include Host, Database, Username and appropriate authentication. In Development the fallback uses POSTGRES_PASSWORD with the local defaults. POSTGRES_PORT changes the Compose host port only. For a custom port, set the full connection string as well.

For another PostgreSQL server set `ConnectionStrings__DefaultConnection` to a complete Npgsql connection string from a secret store. It overrides the local settings for both the app and EF. Use a disposable database for testing.

InitialBaseline records migration history. AddIdentity creates the Identity schema. AddNews adds the editorial tables. AddStorageKey backfills unique cover keys. After changing the model, create and review a migration before applying it.

```bash
dotnet ef migrations add DescribeChange -o Persistence/Migrations -p src/Pmg.Infrastructure -s src/Pmg.Api
dotnet ef database update -p src/Pmg.Infrastructure -s src/Pmg.Api
```

## Verification

Run `dotnet test` without PostgreSQL for the offline suite. It skips the database-backed tests. Set RUN_POSTGRES_TESTS=1 and ConnectionStrings__DefaultConnection for those tests. Use only a disposable loopback PostgreSQL instance with CREATEDB permission. Each Identity test creates and drops a unique database. The outage test targets an unreachable local port.

| Development URL | Expected result |
| --- | --- |
| http://localhost:5064/api/v1/health | 200 with healthy even during a database outage |
| http://localhost:5064/api/v1/health/ready | 200 with ready or 503 ProblemDetails if connection fails |
| http://localhost:5064/openapi/v1.json | OpenAPI document in Development only |

In Development, AngularOrigin defaults to http://localhost:4200. Use an exact origin without a trailing slash. Credentialed GET, POST, PUT, PATCH and DELETE are allowed by CORS. In Production serve Angular and the API over HTTPS on the same origin.

## Layout

- src/Pmg.Domain holds news entities and workflow rules.
- src/Pmg.Application defines use cases, contracts and input validation.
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

Add sprint files as docs/sprints/sprint-NN.md with a short summary as the first paragraph after the heading. The generator orders them numerically and supports intermediate revisions such as sprint-03-1.md. Each sprint contributes a revision entry.

## CI

GitHub Actions runs on pushes and pull requests targeting ai and master. It uses a fresh PostgreSQL 17 service, applies migrations and runs both suites without deployment. Run the same steps locally with the setup commands above.

## Спринт 2 • локален старт с PowerShell 7

Изпълнете от корена на проекта с Docker Compose v2 и .NET 10 SDK. Примерът е за нов локален том. При съществуващ том използвайте текущата му парола. Не използвайте production връзка за тестовете. User Secrets са за разработка и се съхраняват локално без криптиране.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:POSTGRES_PASSWORD = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
docker compose up -d --wait
$env:ConnectionStrings__DefaultConnection = "Host=127.0.0.1;Database=schoolsite;Username=schoolsite;Password=$env:POSTGRES_PASSWORD"
@{ 'ConnectionStrings:DefaultConnection' = $env:ConnectionStrings__DefaultConnection } | ConvertTo-Json | dotnet user-secrets set --project src/Pmg.Api
dotnet tool restore
dotnet restore
dotnet build
dotnet ef database update -p src/Pmg.Infrastructure -s src/Pmg.Api
$env:RUN_POSTGRES_TESTS = '1'
dotnet test
Remove-Item Env:RUN_POSTGRES_TESTS
```

### Първи Admin

Изпълнете след миграциите. Използвайте 12–256 знака, главна и малка латинска буква, цифра и специален знак. Командата създава ролите и първия активен Admin и приключва без HTTP сървър. Повторение със същия активен Admin запазва паролата. При други съществуващи потребители без съответстващ активен Admin процедурата отказва.

```powershell
$env:Bootstrap__Email = Read-Host 'Admin email'
$env:Bootstrap__Password = Read-Host 'Admin password' -MaskInput
try {
    dotnet run --project src/Pmg.Api --no-launch-profile -- bootstrap-admin
} finally {
    Remove-Item Env:Bootstrap__Email, Env:Bootstrap__Password
}
dotnet run --project src/Pmg.Api --launch-profile http
```

В Bash задайте Bootstrap__Email и Bootstrap__Password чрез защитен източник в отделен процес и използвайте същата команда за bootstrap-admin. В Production стартирайте еднократно `dotnet Pmg.Api.dll bootstrap-admin` със секрети само за тази задача. Премахнете ги след успех. Няма публична регистрация или bootstrap маршрут.

### Проверка на сесията в друг PowerShell прозорец

```powershell
$base = 'http://localhost:5064/api/v1/auth'
Import-Module Microsoft.PowerShell.Utility
$session = [Microsoft.PowerShell.Commands.WebRequestSession]::new()
function Get-PmgCsrfHeader {
    Invoke-WebRequest "$base/csrf" -WebSession $session | Out-Null
    return @{ 'X-XSRF-TOKEN' = $session.Cookies.GetCookies([uri]$base)['XSRF-TOKEN'].Value }
}
$headers = Get-PmgCsrfHeader
$body = @{ email = (Read-Host 'Email'); password = (Read-Host 'Password' -MaskInput) } | ConvertTo-Json
try {
    Invoke-RestMethod "$base/login" -WebSession $session -Method Post -Headers $headers -ContentType 'application/json' -Body $body
} finally { Remove-Variable body }
$headers = Get-PmgCsrfHeader
Invoke-RestMethod "$base/me" -WebSession $session
Invoke-RestMethod "$base/logout" -WebSession $session -Method Post -Headers $headers
```

### Angular

За локална разработка създайте proxy.conf.json в клиентския проект и стартирайте `ng serve --proxy-config proxy.conf.json`.

```json
{ "/api/**": { "target": "http://localhost:5064", "changeOrigin": true } }
```

Използвайте относителни адреси и стандартния HttpClient XSRF механизъм. При директни заявки към друг origin на същия хост задавайте withCredentials и добавяйте X-XSRF-TOKEN ръчно само след проверка на точния API origin. Автоматичният interceptor не обслужва абсолютни cross-origin адреси. Не смесвайте localhost с 127.0.0.1. Вижте [API](docs/api/conventions.md), [права](docs/security/roles-and-permissions.md) и [внедряване](docs/deployment/deployment.md).

## Спринт 3 • Новини и съобщения

След локалната настройка и bootstrap от Спринт 2 изпълнете в PowerShell 7 от корена на проекта с настроена връзка към schoolsite.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:News__ImageDirectory = Join-Path $HOME 'pmg-data/news'
docker compose up -d --wait
dotnet tool restore
dotnet restore
dotnet build
dotnet ef database update -p src/Pmg.Infrastructure -s src/Pmg.Api
dotnet run --project src/Pmg.Api --launch-profile http
```

По подразбиране кориците са в src/Pmg.Api/App_Data/storage/news. За production използвайте постоянен том извън web root. Папката се създава при първо качване. Съхранявайте резервно копие заедно с базата. SkiaSharp използва нативна библиотека, включена за Linux. Качвайте само JPEG, PNG или WebP до 5 MiB, 4096 пиксела по всяка ос и 12 млн. пиксела общо.

Влезте с Admin по примера за PowerShell и преди logout създайте първата категория, ако няма такава.

```powershell
$desk = 'http://localhost:5064/api/v1/admin/news'
$opts = @{ WebSession = $session; Headers = $headers; ContentType = 'application/json; charset=utf-8' }
$cat = Invoke-RestMethod "$desk/categories" @opts -Method Post -Body (@{name='Съобщения'; isActive=$true} | ConvertTo-Json)
```

Вижте [редакционния процес и Angular договорите](docs/sprints/sprint-03.md). Няма автоматично генерирани новини. Тестовете изискват отделен локален PostgreSQL със създаване на бази, RUN_POSTGRES_TESTS=1 и ConnectionStrings__DefaultConnection. Използват отделна директория за всеки тест. CI проверява надграждането от AddIdentity и миграциите на чиста база.

## Частни корици и архитектура
Development използва Local. В Production задайте изрично Storage__Provider=Local или S3 преди стартиране, EF и bootstrap. За Local настройте Storage__LocalDirectory извън wwwroot. News__ImageDirectory остава за четене на старите корици.

Примерна секция за локална разработка без тайни

```json
{
  "Storage": {
    "Provider": "Local",
    "LocalDirectory": "App_Data/storage",
    "S3": {
      "Endpoint": "https://ACCOUNT_ID.r2.cloudflarestorage.com",
      "Bucket": "pmg-site-media",
      "Region": "auto"
    }
  }
}
```

[Спринт 3.1](docs/sprints/sprint-03-1.md) описва частния R2 bucket, настройките на PowerShell, copy-covers dry-run, проверката и връщането към Local. Никога не включвайте облачни ключове в конфигурационни файлове на проекта. CI използва тестов S3 клиент.

[Спринт 3.2](docs/sprints/sprint-03-2.md) описва разделянето на NewsService и NewsRepository. В Application са Contracts, DTOs, Services и Validation. В Infrastructure са Persistence/Migrations, Identity, News/Persistence, Storage и Imaging. Проверете модела след промени с `dotnet ef migrations has-pending-model-changes -p src/Pmg.Infrastructure -s src/Pmg.Api`.

## Спринт 4 • Събития
След локалната настройка на PostgreSQL и променливите за Development приложете AddSchoolEvents с командите от Database. При надграждане от AddStorageKey направете резервно копие преди миграцията. Първата категория се създава от Admin през POST /api/v1/admin/events/categories. Няма начални събития.

```powershell
dotnet ef database update -p src/Pmg.Infrastructure -s src/Pmg.Api
dotnet run --project src/Pmg.Api --launch-profile http
# В отделна конзола
Invoke-RestMethod 'http://localhost:5064/api/v1/events?from=2027-03-01T00:00:00%2B02:00&to=2027-04-01T00:00:00%2B03:00'
```

[Договор, примерни заявки и права](docs/sprints/sprint-04.md). Изчислявайте границите в Europe/Sofia. Сървърът изисква отместване или Z. За тестовете използвайте изолирана база по инструкциите във Verification.

## Спринт 5 • Информационни страници и навигация

След настройката на PostgreSQL приложете AddPagesAndNavigation върху AddSchoolEvents. Първоначално страниците и менюто са празни.

```bash
dotnet ef database update -p src/Pmg.Infrastructure -s src/Pmg.Api
dotnet ef migrations has-pending-model-changes -p src/Pmg.Infrastructure -s src/Pmg.Api
dotnet run --project src/Pmg.Api
```

Проверете GET /api/v1/pages и GET /api/v1/navigation. За публикуване първо одобрете родителите, после децата и накрая менюто. Вижте [договора и примерите за Angular и Postman](docs/sprints/sprint-05.md). За интеграционните тестове задайте RUN_POSTGRES_TESTS=1 само с локална тестова връзка с право за създаване на бази.

## Спринт 6 • Документи

Настройте локалната PostgreSQL база и частното хранилище по инструкциите по-горе. За локално изпълнение с Bash от корена на проекта използвайте

```bash
export Storage__Provider=Local
export Storage__LocalDirectory=App_Data/storage
export Documents__MaxBytes=20971520
export Documents__Formats=pdf,docx,xlsx
dotnet tool restore
dotnet restore
dotnet build
dotnet ef database update -p src/Pmg.Infrastructure -s src/Pmg.Api
dotnet ef migrations has-pending-model-changes -p src/Pmg.Infrastructure -s src/Pmg.Api
dotnet run --project src/Pmg.Api
```

AddDocuments надгражда AddPagesAndNavigation. GET /api/v1/documents връща празен списък при нова база. За тестовете използвайте само изолирана локална PostgreSQL връзка с право за създаване на бази и `RUN_POSTGRES_TESTS=1 dotnet test`. Тестовете използват временни директории и симулиран S3.

За частен EU bucket задайте Storage__S3__Endpoint=https://ACCOUNT_ID.eu.r2.cloudflarestorage.com и останалите настройки за S3 от Спринт 3.1. copy-covers обработва само корици. Преди реално внедряване осигурете антивирусно сканиране. Вижте [ограниченията, Postman заявките и процедурата при отказ](docs/sprints/sprint-06.md).
