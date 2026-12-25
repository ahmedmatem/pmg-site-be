# Локална среда
## Настройка на PostgreSQL
Инсталирайте .NET 10 SDK и Docker Compose v2. В корена на проекта копирайте .env.example като .env и задайте уникална парола в POSTGRES_PASSWORD. Пазете файла извън Git.

В Bash експортирайте стойността от доверения локален файл. Compose чете .env автоматично, но процесът на .NET получава стойността от средата.

```
set -a
source .env
set +a
export ASPNETCORE_ENVIRONMENT=Development
docker compose up -d --wait
dotnet tool restore
dotnet ef database update -p src/Pmg.Infrastructure -s src/Pmg.Api
```

Контейнерът използва PostgreSQL 17 на адрес 127.0.0.1 и порт 5432. Базата и потребителят се наричат schoolsite. Данните се пазят в постоянен том.

## Модел на данните
PmgSiteDbContext е в Infrastructure. Началната миграция InitialBaseline създава основа за проследяване на версиите. На този етап има само служебна таблица за историята на миграциите. Бъдещите обекти ще получат собствени конфигурации и миграции.
