# Спринт 3.1 • Частно хранилище
Кориците запазват своите адреси при смяна на хранилището. API проверява правата преди четене. SkiaSharp декодира и преобразува изображението преди запис. Local чете първо от Storage__LocalDirectory и след това от стария News__ImageDirectory (по подразбиране App_Data/news).
## Локална настройка с PowerShell
Изпълнете от корена след настройката на ConnectionStrings__DefaultConnection от README. Относителните пътища са спрямо Pmg.Api. Използвайте директории извън wwwroot без символни връзки, достъпни само за услугата.
```
$env:Storage__Provider = 'Local'
$env:Storage__LocalDirectory = 'App_Data/storage'
dotnet ef database update -p src/Pmg.Infrastructure -s src/Pmg.Api
dotnet run --project src/Pmg.Api
```
## Частен Cloudflare R2
В Cloudflare R2 създайте отделен частен bucket. Оставете r2.dev и публичните домейни изключени. Издайте токен Object Read & Write само за този bucket, включително за компенсиращо изтриване. Не е необходим AWS акаунт. Подайте Storage__S3__AccessKeyId и Storage__S3__SecretAccessKey чрез защитени променливи или User Secrets на Pmg.Api в Development. Заменете ACCOUNT_ID с идентификатора на акаунта.
```
$env:Storage__Provider = 'S3'
$env:Storage__S3__Endpoint = 'https://ACCOUNT_ID.r2.cloudflarestorage.com'
$env:Storage__S3__Bucket = 'pmg-site-media'
$env:Storage__S3__Region = 'auto'
```
## Прехвърляне и възстановяване
- Спрете качванията. Архивирайте PostgreSQL и двете локални директории. Приложете AddStorageKey. Задайте S3 само в отделната конзола за прехвърляне след одобрение.
```
dotnet run --project src/Pmg.Api -- copy-covers dry-run
dotnet run --project src/Pmg.Api -- copy-covers apply
dotnet run --project src/Pmg.Api -- copy-covers dry-run
```
- Пробата чете метаданни и налични обекти. Записът е условен с If-None-Match и сравнение по SHA-256 след прочит. При липси или конфликти кодът е 1. Възстановете от архив и повторете до verified за всеки запис. Не изтривайте източника.
- Сменете доставчика на API и проверете публична и частна корица преди отваряне на записите. За връщане задайте Local. При нови качвания първо възстановете локално и тях по ключ и проверете байтовете.
- При отказ на базата се прави опит за изтриване. При грешка проверете журнала и сравнете ключовете с базата преди ръчно отстраняване на несвързани обекти.
Проверете текущите тарифи за обем, операции клас A и B и избрания клас съхранение на https://developers.cloudflare.com/r2/pricing/. Повторните проверки също генерират заявки.
