# Интерфейс за Angular
## Проверки и отговори на API
- GET /api/v1/health връща HTTP 200 и статус healthy, когато приложението работи. Не се изисква връзка с базата.
- GET /api/v1/health/ready проверява връзката с PostgreSQL. При успех връща HTTP 200 и статус ready. При недостъпна база връща HTTP 503 във формат ProblemDetails.
- В среда Development файлът /openapi/v1.json описва публичния договор. JSON полетата следват camelCase.

При отговор 503 проверете състоянието на контейнера с docker compose ps и дали процесът на API е получил правилната парола.

## Договор с Angular
Използвайте HttpClient и относителни адреси. При разработка пренасочете /api/** към http://localhost:5064 с ng serve --proxy-config proxy.conf.json. Примерът е в README. В продукция клиентът и API използват общ HTTPS адрес.

- GET /api/v1/auth/csrf задава HttpOnly бисквитката Pmg.Antiforgery и четимата XSRF-TOKEN. Отговорът е 204.
- POST /api/v1/auth/login приема email и password. Подайте стойността на XSRF-TOKEN в заглавката X-XSRF-TOKEN. Успехът връща 204 и задава Pmg.Session.
- Повторете GET /api/v1/auth/csrf след вход. Старият токен е свързан с анонимната самоличност.
- GET /api/v1/auth/me връща CurrentUser. Клиентът може да пази тези данни в сигнал.
- POST /api/v1/auth/logout с актуалната заглавка премахва сесийната бисквитка. Преди нов вход поискайте нов токен.

```
type CurrentUser = {
  id: string; email: string; displayName: string; roles: string[];
};
```

При различни портове на localhost използвайте withCredentials и добавяйте заглавката ръчно само към точния доверен адрес на API. Вграденият XSRF interceptor не я добавя за абсолютни адреси към друг origin. Angular guards управляват интерфейса. Сървърът проверява правата при всяка заявка.

## Отговори при грешка
ProblemDetails описва невалидни данни или CSRF (400), липса на сесия или неуспешен вход (401), недостатъчни права (403), липсващ профил (404), конфликт (409) и превишен лимит (429). При 500 клиентът не получава вътрешни подробности.
