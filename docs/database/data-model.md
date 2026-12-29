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
PmgSiteDbContext наследява IdentityDbContext в Infrastructure. След InitialBaseline приложете AddIdentity. Седемте таблици съхраняват профили, роли, връзки между тях, твърдения за потребители и роли, външни входове и токени.

AspNetUsers съдържа Id, Email, DisplayName и IsActive. Уникален индекс върху NormalizedEmail не допуска дублиране при различен регистър на буквите. Identity съхранява хеш на паролата и маркер за сигурност (SecurityStamp).

## Първоначална настройка
В PowerShell използвайте $env:ASPNETCORE_ENVIRONMENT = 'Development'. Задайте ConnectionStrings:DefaultConnection чрез dotnet user-secrets за src/Pmg.Api или чрез ConnectionStrings__DefaultConnection. Променливата на средата има предимство. В README има команди за създаване на локален том и подаване на паролата чрез стандартния вход.

След миграциите подайте Bootstrap__Email и Bootstrap__Password само за еднократното изпълнение. Командата създава ролите и първия администратор без HTTP достъп.
```
dotnet run --project src/Pmg.Api --no-launch-profile -- bootstrap-admin
```
Повторение със същия активен Admin запазва паролата. При конфликт с друг профил операцията се отменя. Премахнете двете променливи преди стартиране на API.

## Миграция AddNews
След AddIdentity миграцията създава Articles, Categories, NewsImages и NewsEvents. Уникални индекси защитават адресите на статиите и категориите. Има индекси за статус, категория, корица и двойката PublishedAt и Id. Датите се съхраняват в UTC.

Working съдържа текущата редакция, а Live пази последната публикация. Version е UUID за оптимистичен контрол на записите. NewsEvents пази операцията, извършителя, часа и коментара за корекция. Журналът не съхранява всяка минала версия на текста.
AddStorageKey попълва NewsImages.StorageKey по шаблон news/{id:N}.webp преди NOT NULL и уникалния индекс. Връзките се запазват. Миграциите са в Persistence/Migrations.
AddSchoolEvents добавя SchoolEvents, EventCategories и EventChanges. Началото и краят са timestamptz. PostgreSQL проверява реда им и индексира началото с ID за всяка версия.
AddPagesAndNavigation добавя SchoolPages с уникален Slug, два родителски ключа и индекси по родител, ред и Id. PageChanges пази одита. Единственият запис в Menus съдържа две JSONB версии и UUID за конкуренция.
AddDocuments добавя DocumentCategories, DocumentFiles, SchoolDocuments и DocumentChanges. Одитът пази връзка към файла на всяка редакция. Размерът е в байтове, SHA-256 е шестнадесетичен низ.
