# Спринт 3 • Новини и съобщения
Редакционният екип вече може да подготвя, преглежда и публикува новини с корица. Публичният сайт чете само последната одобрена версия. При архивиране новината и неизползваната в други публикации корица изчезват от публичното API.

## Редакционен процес
Основният адрес за редакцията е /api/v1/admin/news. Изпращайте сесията и актуална заглавка X-XSRF-TOKEN при всяка промяна. Авторът и редакторът се определят от сървъра.

- Admin създава категория с POST /categories. Входът е name (до 80 знака) и isActive. PUT /categories/{id} обновява тези полета и връща 200. GET /categories за Admin показва и неактивните. Категории не се изтриват. Деактивирането запазва старите публикации, но блокира новото използване и повторното публикуване до избор на активна категория.
- POST към основния адрес приема NewsInput и връща 201 с EditorialDetail в Draft. Заглавието се транслитерира веднъж. „Щастлив ден“ става shtastliv-den, а при повторение се добавя -2, -3 и т.н. Адресът не се сменя при редактиране.
- PUT /{id} приема version и content само в Draft. POST /{id}/submit премества черновата в PendingReview. Publisher или Admin я връща с POST /{id}/return и задължителен comment до 1000 знака или я одобрява с POST /{id}/publish.
- POST /{id}/draft от Published започва нова чернова със същото съдържание. Старата версия остава публична през прегледа. POST /{id}/archive е възможен при активна публикация дори по време на редакция. Archived е крайно състояние.

## Примерни тела на заявки
Заменете означенията в скоби с UUID от отговорите. При успешно редактиране и преход отговорът е 204. След това вземете новата версия с GET /{id}.
```
POST /api/v1/admin/news
{"title":"Училищен празник","summary":"Покана за родители",
 "text":"Начало в 10 часа.","categoryId":"{categoryId}"}

POST /api/v1/admin/news/{id}/submit
{"version":"{version}"}

POST /api/v1/admin/news/{id}/return
{"version":"{version}","comment":"Добавете мястото на събитието."}
```

# Договор за новини
## Модели за Angular
Стойностите за id и version са UUID, а датите са ISO 8601 в UTC. Полето category е slug. Публичният списък не включва текста, идентификатори на служители или коментари.
```
type Category = { id:string; name:string; slug:string; isActive:boolean };
type Page<T> = { items:T[]; page:number; pageSize:number; totalCount:number };
type NewsItem = {
  id:string; slug:string; title:string; summary:string; category:string;
  publishedAt:string; coverUrl:string|null; alt:string|null;
};
type NewsDetail = NewsItem & { text:string };
type NewsInput = {
  title:string; summary:string; text:string; categoryId:string;
  coverId?:string|null; alt?:string|null;
};
type EditNews = { version:string; content:NewsInput };
type EditorialItem = {
  id:string; slug:string; title:string; version:string; updatedAt:string;
  status:'Draft'|'PendingReview'|'Published'|'Archived';
};
type EditorialDetail = Omit<EditorialItem,'title'> & {
  authorId:string; editorId:string; content:NewsInput; createdAt:string;
  publishedAt:string|null; archivedAt:string|null; returnComment:string|null;
};
```

GET /api/v1/news?page=1&pageSize=10&category=saobshteniya връща Page<NewsItem>. GET /api/v1/admin/news връща Page<EditorialItem> със същите филтри и допълнителен status. GET /{id} в редакцията връща EditorialDetail с последния коментар за корекция.

## Валидация и конфликти
Заглавие до 200 знака, резюме до 500 и обикновен текст до 50 000 са задължителни. Знаците < и > не се приемат. При 409 запазете локалната форма, заредете актуалната версия и предложете сравнение преди нов запис. Не повтаряйте сляпо заявката.

## Корици
POST /api/v1/admin/news/images приема multipart/form-data с поле file. Отговорът 201 съдържа id, width, height и bytes. Задайте id като coverId и добавете alt до 200 знака. За преглед използвайте GET /api/v1/admin/news/images/{id}. Нов файл може да прикачи само собственикът му. При запазване на същата корица не се изисква повторно качване.

Допустими са JPEG, PNG и WebP до 5 MiB, 4096 пиксела по ос и 12 млн. пиксела общо. При прекомерен размер очаквайте 413, при невалиден формат или резолюция 400. Сървърът декодира пикселите и създава WebP без оригиналните метаданни. При неуспешен запис премахва файла. Успешно качените, но неприкачени файлове остават частни.

# Проверки на Спринт 3
## Резултати
Компилациите Debug и Release завършиха без предупреждения и грешки. С PostgreSQL 17 преминаха 10 модулни и 18 интеграционни теста. Проверени са чиста инсталация, надграждане от AddIdentity, права, CSRF, конкуриращи се промени, стабилна сортировка и достъп до кориците.

## Локална проверка с PowerShell 7
Изпълнете от корена на проекта след настройката на Docker и връзката с базата от README. Използвайте изолирана локална база с право за създаване на тестови бази.
```
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:News__ImageDirectory = Join-Path $HOME 'pmg-data/news'
docker compose up -d --wait
dotnet tool restore
dotnet restore
dotnet build
dotnet ef database update -p src/Pmg.Infrastructure -s src/Pmg.Api
$env:RUN_POSTGRES_TESTS = '1'
dotnet test
Remove-Item Env:RUN_POSTGRES_TESTS
dotnet run --project src/Pmg.Api --launch-profile http
```
