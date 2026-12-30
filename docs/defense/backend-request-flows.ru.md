# REST API и разбор запросов от клиента до базы

[Карта пособия](README.md) · [БД и безопасность](backend-database-and-security.ru.md) · [Engine](backend-focus-engine.ru.md)

**Просто.** Ресурс — объект, например сессия или её цель. HTTP-метод задаёт действие, путь адресует объект, тело передаёт поля, код ответа сообщает результат. DTO — форма данных на границе API. `SessionResponse` добавляет вычисленную длительность и не обязан повторять таблицу `FocusSessions`.

**Технически.** Ниже все **42 операции OpenAPI 3.1.1** по 6 контроллерам. К путям таблицы добавляй `/api/v1`. В OpenAPI для каждой операции указаны схемы, ограничения, query-параметры, auth и примеры JSON, когда у ответа есть тело. `204` всегда без тела. Статусы в таблицах отражают спецификацию, включая общую метаинформацию контроллеров. Наличие 500 в контракте описывает неожиданную ошибку, а не нормальный сценарий. Числа из текущего JSON — 16 примеров request, 37 успешных тел и 194 примера Problem Details. Актуальность проверяет сравнение runtime JSON и сохранённого файла, прикладные сценарии проверяют отдельные тесты. [Контракт](../api/openapi.json) · [Transformer](../../Focus.Api/Hosting/OpenApiContract.cs) · [Эквивалентность runtime](../../Focus.Api.IntegrationTests/ContractTests.cs#L16)

### Как проверить любую строку

В локальном Development Swagger `/api/docs` выбери метод и путь, подставь идентификаторы своего тестового аккаунта. Для открытых операций токен не нужен. Сделай `POST /api/v1/auth/login`, вставь только `accessToken` в **Authorize**, затем используй Try it out. UUID из примеров в чистой базе не существуют, а даты telemetry должны принадлежать реально начатой сессии. Для отрицательного случая вызови защищённый GET без токена и с чужим UUID у двух тестовых аккаунтов. Мутации только в своей тестовой среде. Полные тела ответов смотри в `example` соответствующей операции.

- **A** — `RegistersAndRotatesAndRevokesCredentials`, `SendsCorsAndTraceHeadersWithSafeValidationAndRateLimitErrors`. [SessionWorkflowTests](../../Focus.Api.IntegrationTests/SessionWorkflowTests.cs#L20)
- **S** — `WorkflowPersistsLifecycleAndLimitsEachUserToTheirOwnResources` и границы переходов в `SessionTests`. [Интеграция](../../Focus.Api.IntegrationTests/SessionWorkflowTests.cs#L107) · [Domain](../../Focus.Backend.Tests/SessionTests.cs)
- **R** — `PersistsObservedAndEstimatedDataAtomicallyAndKeepsResearchOwnerScoped` и `ReportsSplitDstDaysAndClipOverlappingLegacyEstimates`. [Workflow](../../Focus.Api.IntegrationTests/ResearchWorkflowTests.cs#L14) · [Analytics unit](../../Focus.Backend.Tests/ApplicationTests.cs#L177)
- **V** — `CameraConsentIsIndependentAndVisionRemainsCoarseAndIdempotent`; для export/delete смотри контракт и тест аккаунта A, затем проверь на отдельном disposable аккаунте. [Vision workflow](../../Focus.Api.IntegrationTests/VisionWorkflowTests.cs#L20)
- **P/U** — `ReusesAnOwnedReadAndInvalidatesAfterAnApiWrite` для Avatar, `SettingsSupportIndependentUpdatesAndRejectConflictingProcessRules` для настроек; запуск на всех CRUD шагах конкретного метода дополнительно возможен через Swagger. [Cache](../../Focus.Api.IntegrationTests/AvatarPreferenceCacheTests.cs#L15) · [Настройки](../../Focus.Backend.Tests/ApplicationTests.cs#L89)

Сокращения таблиц: Sessions = FocusSessions, Goals = SessionGoals, Pauses = SessionPauses, Credentials = AccountCredentials, Logins = AccountLogins, Activity = ActivityAggregates, States = FocusStateRecords, Rules = ProcessRules, Profiles = WorkProfiles, Preferences = UserPreferences. Пагинация `Page` 1–100 000, `PageSize` 1–500 и не выше `Http:MaximumPageSize`, по умолчанию 1/25 и максимум из конфигурации по умолчанию 100. Списки используют offset, сортировка сессий asc/desc и стабильный порядок по ID. [PagingQuery](../../Focus.Api/Controllers/SessionsController.cs#L147) · [Настройка](../../Focus.Api/Hosting/HttpApiOptions.cs)

### Аналитика

| Метод и путь | Доступ | Вход → ответ | Проверка | Реализация и назначение | Таблицы | Статусы | Проверка |
|---|---|---|---|---|---|---|---|
| `GET /analytics/summary` | Bearer | —; From, To, TimeZone → `ReportBucket` | окно, timezone | [GetReportAsync, одна итоговая корзина](../../Focus.Api/Controllers/AnalyticsController.cs#L20-L23) | Sessions, Goals, Pauses, Activity, States | **200**; 400, 401, 500 | R |
| `GET /analytics/statistics` | Bearer | —; Period, From, To, TimeZone → `AnalyticsReport` | окно, timezone, Period | [GetReportAsync, корзины Day/Week/Month](../../Focus.Api/Controllers/AnalyticsController.cs#L23-L27) | Sessions, Goals, Pauses, Activity, States | **200**; 400, 401, 500 | R |
| `GET /analytics/research/sessions` | Bearer | —; From, To, Status, Sort, Page, PageSize → `PageOfSessionResearchRow` | фильтр и страница | [ResearchAsync, статистика по странице сессий](../../Focus.Api/Controllers/AnalyticsController.cs#L28-L34) | Sessions, Goals, Pauses, Activity, States | **200**; 400, 401, 500 | R |

### Аккаунт

| Метод и путь | Доступ | Вход → ответ | Проверка | Реализация и назначение | Таблицы | Статусы | Проверка |
|---|---|---|---|---|---|---|---|
| `POST /auth/register` | Открыт | `RegisterRequest` → `Profile` | email ≤320, пароль 12–128, имя ≤100 | [Register → RegisterAsync, создать профиль](../../Focus.Api/Controllers/AuthController.cs#L25-L33) | Users, Credentials | **201**; 400, 429, 500, 409, 415 | A |
| `POST /auth/login` | Открыт | `LoginRequest` → `AccessTokenResponse` | email, пароль ≤128 | [Login → LoginAsync и SignIn](../../Focus.Api/Controllers/AuthController.cs#L35-L43) | Credentials, Logins | **200**; 400, 401, 429, 500, 415 | A |
| `POST /auth/refresh` | Открыт | `RefreshRequest` → `AccessTokenResponse` | refresh token ≤4096 и действителен | [Refresh → RefreshAsync и SignIn](../../Focus.Api/Controllers/AuthController.cs#L45-L59) | Credentials, Logins | **200**; 400, 401, 429, 500, 415 | A |
| `POST /auth/logout` | Bearer | —; stopCamera → без тела | bool stopCamera | [Logout → LogoutAsync](../../Focus.Api/Controllers/AuthController.cs#L61-L73) | Logins, Users при stopCamera | **204**; 400, 401, 429, 500, 404 | A |
| `GET /auth/me` | Bearer | — → `Profile` | текущий principal | [Me → GetProfileAsync](../../Focus.Api/Controllers/AuthController.cs#L75-L78) | Users | **200**; 400, 401, 429, 500, 404 | A |
| `PATCH /auth/me` | Bearer | `RenameRequest` → `Profile` | непустое имя ≤100 | [Rename → RenameAsync](../../Focus.Api/Controllers/AuthController.cs#L80-L84) | Users | **200**; 400, 401, 429, 500, 404, 415 | A |
| `POST /auth/me/change-password` | Bearer | `ChangePasswordRequest` → без тела | текущий пароль ≤128, новый 12–128 | [ChangePassword → ChangePasswordAsync](../../Focus.Api/Controllers/AuthController.cs#L86-L92) | Credentials, Logins | **204**; 400, 401, 429, 500, 415 | A |

### Приватность

| Метод и путь | Доступ | Вход → ответ | Проверка | Реализация и назначение | Таблицы | Статусы | Проверка |
|---|---|---|---|---|---|---|---|
| `GET /settings/privacy` | Bearer | — → `PrivacySettings` | текущий principal | [Get → GetPrivacyAsync](../../Focus.Api/Controllers/PrivacyController.cs#L19-L21) | Users | **200**; 400, 401, 404, 500 | V |
| `PATCH /settings/privacy` | Bearer | `PrivacyUpdate` → `PrivacySettings` | хотя бы один nullable bool | [Update → SetPrivacyAsync](../../Focus.Api/Controllers/PrivacyController.cs#L23-L26) | Users | **200**; 400, 401, 404, 500, 415 | V |
| `GET /settings/privacy/export` | Bearer | — → `PrivateExport` | выдаёт данные настроек и ссылки на ресурсы | [Export → AccountService и SettingsService](../../Focus.Api/Controllers/PrivacyController.cs#L28-L37) | Users, Preferences | **200**; 400, 401, 404, 500 | V |
| `POST /settings/privacy/delete-account` | Bearer | `DeleteAccountRequest` → без тела | пароль ≤128, повторная проверка | [DeleteAccount → DeleteAccountAsync](../../Focus.Api/Controllers/PrivacyController.cs#L39-L47) | Users и каскадные связи | **204**; 400, 401, 404, 500, 429, 415 | V |

### Телеметрия и исследования

| Метод и путь | Доступ | Вход → ответ | Проверка | Реализация и назначение | Таблицы | Статусы | Проверка |
|---|---|---|---|---|---|---|---|
| `POST /sessions/{id}/activity/batch` | Bearer | `ActivityBatch`; id → `IngestionResult` | 1–100 окон, согласие, ID, времена, счётчики | [Upload → AcceptAsync](../../Focus.Api/Controllers/ResearchController.cs#L24-L39) | Sessions, Pauses, Users, Rules, Activity, States | **200**; 400, 401, 404, 500, 403, 409, 413, 422, 415 | R/V |
| `GET /sessions/{id}/activity` | Bearer | —; id, Page, PageSize → `PageOfActivityResponse` | UUID и страница, только desktop | [Activity → ListActivityAsync](../../Focus.Api/Controllers/ResearchController.cs#L41-L49) | Sessions, Activity | **200**; 400, 401, 404, 500 | R/V |
| `GET /sessions/{id}/focus-states` | Bearer | —; id, Page, PageSize → `PageOfEstimateResponse` | UUID и страница | [Estimates → ListEstimatesAsync](../../Focus.Api/Controllers/ResearchController.cs#L51-L59) | Sessions, States | **200**; 400, 401, 404, 500 | R/V |
| `GET /sessions/{id}/focus-states/current` | Bearer | —; id → `CurrentStateResponse` | UUID, экспериментальные gates | [Current → GetLatestEstimateAsync, CompareAsync](../../Focus.Api/Controllers/ResearchController.cs#L61-L77) | Sessions, Goals, States, Activity, Users | **200**; 400, 401, 404, 500 | R/V |
| `GET /sessions/{id}/vision` | Bearer | —; id → `VisionReport` | UUID владельца | [Vision → VisionResearch.ReadAsync](../../Focus.Api/Controllers/ResearchController.cs#L79-L86) | Activity, States, Users | **200**; 400, 401, 404, 500 | R/V |
| `GET /sessions/{id}/timeline` | Bearer | —; id, Page, PageSize → `TimelineResponse` | UUID и страница | [Timeline → ListTimelineAsync](../../Focus.Api/Controllers/ResearchController.cs#L88-L97) | Sessions, Pauses, Goals, Activity, States | **200**; 400, 401, 404, 500 | R/V |

### Сессии и цели

| Метод и путь | Доступ | Вход → ответ | Проверка | Реализация и назначение | Таблицы | Статусы | Проверка |
|---|---|---|---|---|---|---|---|
| `POST /sessions` | Bearer | `CreateSessionRequest` → `SessionResponse` | 1–86400 с, ≤100 целей, профиль владельца | [Create → CreateAsync](../../Focus.Api/Controllers/SessionsController.cs#L21-L28) | Sessions, Goals, Profiles | **201**; 400, 401, 404, 500, 415 | S |
| `GET /sessions` | Bearer | —; From, To, Status, Sort, Page, PageSize → `PageOfSessionResponse` | дата From < To, Status, Sort, Page | [List → ListAsync](../../Focus.Api/Controllers/SessionsController.cs#L30-L39) | Sessions, Goals, Pauses | **200**; 400, 401, 500 | S |
| `GET /sessions/{id}` | Bearer | —; id → `SessionResponse` | UUID владельца | [Get → GetAsync](../../Focus.Api/Controllers/SessionsController.cs#L41-L44) | Sessions, Goals, Pauses | **200**; 400, 401, 404, 500 | S |
| `POST /sessions/{id}/start` | Bearer | —; id → `SessionResponse` | Planned | [Start → TransitionAsync](../../Focus.Api/Controllers/SessionsController.cs#L46-L49) | Sessions | **200**; 400, 401, 404, 500, 409 | S |
| `POST /sessions/{id}/pause` | Bearer | —; id → `SessionResponse` | Active | [Pause → TransitionAsync](../../Focus.Api/Controllers/SessionsController.cs#L51-L54) | Sessions, Pauses | **200**; 400, 401, 404, 500, 409 | S |
| `POST /sessions/{id}/resume` | Bearer | —; id → `SessionResponse` | Paused | [Resume → TransitionAsync](../../Focus.Api/Controllers/SessionsController.cs#L56-L59) | Sessions, Pauses | **200**; 400, 401, 404, 500, 409 | S |
| `POST /sessions/{id}/cancel` | Bearer | —; id → `SessionResponse` | редактируемое состояние | [Cancel → TransitionAsync](../../Focus.Api/Controllers/SessionsController.cs#L61-L64) | Sessions, Pauses | **200**; 400, 401, 404, 500, 409 | S |
| `POST /sessions/{id}/complete` | Bearer | `CompleteSessionRequest`; id → `SessionResponse` | 2 оценки 1–5, reflection ≤1000, distinct outcomes | [Complete → CompleteAsync](../../Focus.Api/Controllers/SessionsController.cs#L66-L75) | Sessions, Pauses, Goals | **200**; 400, 401, 404, 500, 409, 415 | S |
| `GET /sessions/{id}/goals` | Bearer | —; id → `GoalResponse[]` | UUID владельца | [ListGoals → GetAsync](../../Focus.Api/Controllers/SessionsController.cs#L77-L80) | Sessions, Goals | **200**; 400, 401, 404, 500 | S |
| `POST /sessions/{id}/goals` | Bearer | `CreateGoalRequest`; id → `GoalResponse` | 1–500 символов, Planned, лимит 100 | [AddGoal → AddGoalAsync](../../Focus.Api/Controllers/SessionsController.cs#L90-L97) | Sessions, Goals | **201**; 400, 401, 404, 500, 409, 415 | S |
| `GET /sessions/{id}/goals/{goalId}` | Bearer | —; id, goalId → `GoalResponse` | UUID сессии и цели | [GetGoal → GetAsync](../../Focus.Api/Controllers/SessionsController.cs#L82-L88) | Sessions, Goals | **200**; 400, 401, 404, 500 | S |
| `PATCH /sessions/{id}/goals/{goalId}` | Bearer | `UpdateGoalRequest`; id, goalId → `GoalResponse` | описание в Planned, исход в Active/Paused | [UpdateGoal → UpdateGoalAsync](../../Focus.Api/Controllers/SessionsController.cs#L99-L103) | Sessions, Goals | **200**; 400, 401, 404, 500, 409, 415 | S |
| `DELETE /sessions/{id}/goals/{goalId}` | Bearer | —; id, goalId → без тела | цель сеанса в Planned | [DeleteGoal → DeleteGoalAsync](../../Focus.Api/Controllers/SessionsController.cs#L105-L113) | Sessions, Goals | **204**; 400, 401, 404, 500, 409 | S |

### Настройки

| Метод и путь | Доступ | Вход → ответ | Проверка | Реализация и назначение | Таблицы | Статусы | Проверка |
|---|---|---|---|---|---|---|---|
| `GET /settings/pomodoro` | Bearer | — → `PomodoroSettings` | default без строки | [GetPomodoro → GetPomodoroAsync](../../Focus.Api/Controllers/SettingsController.cs#L20-L22) | Preferences | **200**; 400, 401, 500 | P/U |
| `PUT /settings/pomodoro` | Bearer | `PomodoroSettings` → `PomodoroSettings` | focus 1–240, breaks 1–120, long ≥ short, число 1–12 | [SetPomodoro → SetPomodoroAsync](../../Focus.Api/Controllers/SettingsController.cs#L24-L27) | Preferences | **200**; 400, 401, 404, 500, 415 | P/U |
| `GET /settings/avatar` | Bearer | — → `AvatarSettings` | ключ из principal | [GetAvatar → cache.ReadAsync → GetAvatarAsync](../../Focus.Api/Controllers/SettingsController.cs#L29-L35) | Preferences при miss | **200**; 400, 401, 500 | P/U |
| `PUT /settings/avatar` | Bearer | `AvatarSettings` → `AvatarSettings` | enum, ID null или 1–80 ASCII букв/цифр/_/- | [SetAvatar → cache.WriteAsync → SetAvatarAsync](../../Focus.Api/Controllers/SettingsController.cs#L37-L40) | Preferences | **200**; 400, 401, 404, 500, 415 | P/U |
| `GET /settings/work-profiles` | Bearer | —; Page, PageSize → `PageOfWorkProfileResponse` | Page/PageSize | [GetProfiles → ListProfilesAsync](../../Focus.Api/Controllers/SettingsController.cs#L42-L48) | Profiles, Rules | **200**; 400, 401, 500 | P/U |
| `POST /settings/work-profiles` | Bearer | `WorkProfileRequest` → `WorkProfileResponse` | имя 1–100, описание ≤500, времена, ≤100 distinct правил | [CreateProfile → AddProfileAsync](../../Focus.Api/Controllers/SettingsController.cs#L55-L61) | Profiles, Rules | **201**; 400, 401, 404, 500, 415 | P/U |
| `GET /settings/work-profiles/{id}` | Bearer | —; id → `WorkProfileResponse` | UUID профиля владельца | [GetProfile → GetProfileAsync](../../Focus.Api/Controllers/SettingsController.cs#L50-L53) | Profiles, Rules | **200**; 400, 401, 404, 500 | P/U |
| `PUT /settings/work-profiles/{id}` | Bearer | `WorkProfileRequest`; id → `WorkProfileResponse` | те же границы, полная замена | [ReplaceProfile → SetProfileAsync](../../Focus.Api/Controllers/SettingsController.cs#L63-L66) | Profiles, Rules | **200**; 400, 401, 404, 500, 415 | P/U |
| `DELETE /settings/work-profiles/{id}` | Bearer | —; id → без тела | UUID, профиль не должен использоваться сессией | [DeleteProfile → DeleteProfileAsync](../../Focus.Api/Controllers/SettingsController.cs#L68-L75) | Profiles, Rules, Sessions | **204**; 400, 401, 404, 500, 409 | P/U |

### Служебные URL вне 42 операций

| GET | Поведение и проверка |
|---|---|
| `/health/live` | `MapHealth` исключает проверки зависимостей. HTTP 200 и Healthy означают, что HTTP процесс отвечает. |
| `/health/ready` | В HealthChecks включён тег ready и PostgreSQL. HTTP 200 при готовности, 503 при нездоровой зависимости. Смотри `DatabaseHealthCheck` и таймаут 5 с. |
| `/health/release` | Caddy в Render отвечает текстом `RENDER_GIT_COMMIT` и `Cache-Control: no-store`. Локальный Kestrel без Caddy такого controller action не имеет. |
| `/openapi/v1.json` | Runtime generated OpenAPI в Development и Contract. Production fallback auth может вернуть 401 для анонимного неизвестного URL, сам endpoint там не подключается. |
| `/api/docs`, `/api/docs/assets/...` | Dev middleware раздаёт Swagger UI и его локальные assets. Production его не подключает. |

[MapHealth](../../Focus.Api/Hosting/ApiHosting.cs#L78) · [DatabaseHealthCheck](../../Focus.Api/Hosting/DatabaseHealthCheck.cs) · [Caddy](../../deployment/Caddyfile.render) · [DevelopmentOpenApiUi](../../Focus.Api/Hosting/DevelopmentOpenApiUi.cs) · [Проверки UI](../../Focus.Api.IntegrationTests/ContractTests.cs#L74)

## Общая последовательность и жизненный цикл

```mermaid
sequenceDiagram
    participant web as React или Windows Agent
    participant api as ASP.NET Core
    participant app as Application
    participant store as Infrastructure EF Core
    participant db as PostgreSQL
    web->>api: HTTP, JSON, Bearer
    api->>store: Проверить активный login
    store->>db: SELECT EXISTS по владельцу, login и сроку
    db-->>api: Результат проверки через store
    api->>app: DTO и UserId из claims
    app->>store: Операция с ресурсом владельца
    store->>db: Запросы либо запись с commit
    db-->>store: Данные или подтверждение записи
    store-->>app: Объекты
    app-->>api: Результат
    api-->>web: HTTP status и JSON либо пустое тело
```

```mermaid
stateDiagram-v2
    [*] --> Planned
    Planned --> Active: start
    Active --> Paused: pause
    Paused --> Active: resume
    Active --> Completed: complete
    Paused --> Completed: complete
    Planned --> Cancelled: cancel
    Active --> Cancelled: cancel
    Paused --> Cancelled: cancel
```

Далее `S` — UUID своей сессии, `G` — UUID цели этой сессии. Где приведён только фрагмент ответа, остальные поля есть в спецификации. Для Request с пустым телом передавай только метод, URL и bearer. Клиентский путь React можно проследить через модули [Register.tsx](../../Focus.Web/src/features/auth/Register.tsx), [Login.tsx](../../Focus.Web/src/features/auth/Login.tsx), [auth/data.ts](../../Focus.Web/src/features/auth/data.ts), [sessions/data.ts](../../Focus.Web/src/features/sessions/data.ts), [settings/data.ts](../../Focus.Web/src/features/settings/data.ts), [openapi-fetch](../../Focus.Web/src/api/client.ts) и [transport](../../Focus.Web/src/api/transport.ts).

### 1. Регистрация

React Register → `POST /auth/register` с `{"email":"reviewer@example.invalid","displayName":"Reviewer","password":"<set locally>"}`. Подставь локальный пароль длиной не менее 12. `AuthController.Register` → `AccountService.RegisterAsync` → нормализация и `AccountPassword.Hash` → `AccountStore.RegisterAsync` → Users и Credentials в SaveChanges. Unique violation даёт 409, пароль и его хеш в ответ не попадают. 201 Location к `/api/v1/auth/me`, JSON `Profile`, например `{"displayName":"Reviewer","email":"reviewer@example.invalid"}` с id и createdAt. Проверка A. **На защите.** «Регистрация создаёт профиль и хеш. Для входа клиент делает отдельный запрос». [Controller](../../Focus.Api/Controllers/AuthController.cs#L29) · [Store](../../Focus.Infrastructure/Accounts/AccountStore.cs#L19)

### 2. Вход

React Login или `AgentApi.SignInAsync` → `POST /auth/login` с email и локальным паролем. `AuthController.Login` → `AccountService.LoginAsync` → `FindForLoginAsync`, `AccountPassword.Verify`, `CreateLoginAsync` → запись `AccountLogins` после блокировки credential. `SignIn` запечатывает access/refresh tickets. 200 no-store `{"tokenType":"Bearer","accessToken":"<access-token>","expiresIn":900,"refreshToken":"<refresh-token>"}`. Неверный пароль → 401. Проверка A. **На защите.** «Выдаю две защищённые строки разного назначения. В БД проверяю жизненный цикл входа». [Login](../../Focus.Api/Controllers/AuthController.cs#L38) · [Agent](../../Focus.Agent/Sync/AgentApi.cs#L32)

### 3. Следующий запрос и refresh

`GET /auth/me` с `Authorization: Bearer <access-token>` → `ValidateAccessAsync` → `AccountService.IsActiveAsync` → `AccountStore.IsLoginActiveAsync` → `AuthController.Me` → `GetProfileAsync` и Users. 200 Profile; без действующего токена 401. `POST /auth/refresh` с `{"refreshToken":"<refresh-token>"}` вызывает `RotateLoginAsync` и заменяет login в одной транзакции. Возвращает новый ответ как при Login, повтор старого refresh не проходит. Проверка A. **На защите.** «Проверяю защиту, срок и живую запись входа, а идентификатор владельца беру из claims». [Auth middleware](../../Focus.Api/Hosting/AccountAuthentication.cs#L76) · [Refresh](../../Focus.Api/Controllers/AuthController.cs#L48)

### 4. Создание сессии

React Create → `POST /sessions` с `{"plannedDurationSeconds":1200,"goals":["Подготовить разбор API"]}`. `SessionsController.Create` → `SessionService.CreateAsync` → `new FocusSession`, `AddGoal` → `SessionStore.AddAsync` → сохранение с целями. Если указать workProfileId, он принадлежит владельцу или 404. 201 Location `/api/v1/sessions/S`, JSON с `"status":"Planned"`, нулевой длительностью и целями. Проверки S и `SessionUseCasesApplyValidationAndPreserveOwnership`. **На защите.** «Создание задаёт план. Фактическое время начинается с команды Start». [Create](../../Focus.Api/Controllers/SessionsController.cs#L23) · [Use case](../../Focus.Application/Sessions/SessionService.cs#L13)

### 5. Старт и пауза

React SessionActions или Agent/Avatar transition → `POST /sessions/S/start`, затем `/pause`. `SessionsController.Start/Pause` → `Transition` → `SessionService.TransitionAsync` → `SessionStore.UpdateAsync` → `FocusSession.Start/Pause`. Start пишет StartedAt и Active. Pause создаёт открытую SessionPause и статус Paused. 200 с `{"status":"Paused"}` среди полей SessionResponse. Длительность открытой паузы вычисляется при чтении и растёт до resume. Старт Active и пауза Planned → 409. Проверка S. **На защите.** «Пауза — отдельный интервал, который можно вычесть из общего времени». [Controller](../../Focus.Api/Controllers/SessionsController.cs#L46) · [Domain](../../Focus.Domain/Entities/FocusSession.cs#L45)

### 6. Возобновление

`POST /sessions/S/resume` без тела → `SessionsController.Resume` → `TransitionAsync` → `FocusSession.Resume` под блокировкой сессии. `EndPause` заполняет EndedAt открытой паузы, статус Active. 200 `{"status":"Active"}` с обновлёнными длительностями. Если пауза длилась 10 секунд, этот отрезок останется в pausedSeconds. Из Active повторный resume даст 409. Проверка S. **На защите.** «Возобновление закрывает одну паузу в БД, старт сессии сохраняется». [Resume](../../Focus.Domain/Entities/FocusSession.cs#L59)

### 7. Завершение

React Completion → `POST /sessions/S/complete`. Пример ниже. `SessionsController.Complete` → `SessionService.CompleteAsync` проверяет 1–5 для обеих оценок, reflection ≤1000, distinct IDs и допустимые исходы. `SessionStore.UpdateAsync` фиксирует `SetGoalOutcome`, `Complete`, закрытие паузы и сохранение в одной транзакции. 200 `{"status":"Completed","selfReportedConcentration":4,"selfReportedProductivity":3}` среди полей SessionResponse; Planned или уже завершённая сессия дают 409. Проверки S и `SupportsCompletingFromPauseAndLegacyOptionalProductivity` для различия domain и HTTP. **На защите.** «Результаты целей и итог сессии сохраняются одной операцией». [CompleteAsync](../../Focus.Application/Sessions/SessionService.cs#L54) · [Domain](../../Focus.Domain/Entities/FocusSession.cs#L66)

```json
{
  "selfReportedConcentration": 4,
  "selfReportedProductivity": 3,
  "reflection": "One planned interruption.",
  "goalOutcomes": [
    {"goalId": "631aa03f-312d-4269-8d04-e75f68969759", "status": "Completed"}
  ]
}
```

### 8. Создание и изменение цели

`POST /sessions/S/goals` с `{"description":"Review research methods"}` → `AddGoal` → `AddGoalAsync` → `FocusSession.AddGoal` в Planned → SessionGoals. 201 `{"id":"631aa03f-312d-4269-8d04-e75f68969759","description":"Review research methods","status":"Pending"}`. `PATCH /sessions/S/goals/G` с `{"description":"Review testing"}` переименовывает в Planned. После start можно отправить `{"outcome":"Completed"}` на том же route. Оба поля проверяются до и во время доменной операции, неподходящая комбинация состояния и изменений даёт 409 без commit. Проверка S. **На защите.** «Формулировка фиксируется перед работой, результат отмечается во время». [Goals controller](../../Focus.Api/Controllers/SessionsController.cs#L90) · [Domain](../../Focus.Domain/Entities/FocusSession.cs#L94)

### 9. Приём desktop-агрегата

`AgentApi.UploadAsync` → `POST /sessions/S/activity/batch` → `ResearchController.Upload` → `TelemetryService.AcceptAsync/PersistAsync` → `SessionStore.UpdateAsync` с `ResearchStore.Add` → Activity и States. Подставь актуальные даты внутри Active или исторического окна до завершения и после consent. При отсутствии согласия 403, за пределами допустимых времён 422. 200 `{"created":1,"duplicates":0}`. Проверки R и `AgentDeliversAFinishedTwentySecondSessionThroughTheRealApi`. **На защите.** «Агент приносит счётчики. Сервер проверяет владельца, время и согласие самостоятельно». [Upload](../../Focus.Api/Controllers/ResearchController.cs#L24) · [Agent](../../Focus.Agent/Sync/AgentApi.cs#L50) · [20 секунд](../../Focus.Api.IntegrationTests/AgentPipelineTests.cs#L13)

```json
{"items":[{"clientEventId":"bbaf74f6-8987-49af-a501-4876c3aa390d",
  "startedAt":"2026-11-23T21:13:20.685207Z","endedAt":"2026-11-23T21:13:21.685207Z",
  "activeProcessName":"editor","keyboardEventCount":7,"mouseClickCount":2,
  "windowSwitchCount":1,"idleSeconds":0}]}
```

### 10. Повтор пакета

Послать предыдущий JSON второй раз при действующем consent → `FindByClientIdsAsync` → `TelemetryService.Matches` → 200 `{"created":0,"duplicates":1}`. Изменить `mouseClickCount` при том же ID → 409, нет новых Activity/States. DB unique по session/client ID и lock сессии страхуют параллельность. Одинаковый ID два раза внутри одного body → 400. Проверки R и `TelemetryNormalizesSignalsAndHonorsStableClientIdentifiers`. **На защите.** «После таймаута повторяю то же событие, сервер отличает повтор от попытки заменить содержимое». [PersistAsync](../../Focus.Application/Research/TelemetryService.cs#L33) · [Unit](../../Focus.Backend.Tests/ApplicationTests.cs#L126)

### 11. Классификация и текущий снимок

Вход из Upload: 60 с, idle 15, клавиатура 10, два переключения, Allowed → `TelemetryService` получает категорию через `ResearchStore.GetProcessCategoriesAsync` → `FocusClassifier.Evaluate` → `FocusStateRecord`. `GET /sessions/S/focus-states/current` без тела → `ResearchController.Current` → `GetLatestEstimateAsync`. 200 `{"sessionStatus":"Active","latestEstimate":{"estimatedState":"Focused","ruleVersion":"rules-1.0.0"},"goals":[]}` с остальными полями EstimateResponse. Без оценки latestEstimate null. Проверка `ClassificationIsVersionedDeterministicAndRespectsPrecedence` и R. **На защите.** «Храню причину и версию правила вместе с результатом». [Evaluate](../../Focus.Engine/FocusClassifier.cs#L29) · [Current](../../Focus.Api/Controllers/ResearchController.cs#L61)

### 12. Аналитика

React analytics → `GET /analytics/statistics?Period=Day&From=2026-11-23T00:00:00Z&To=2026-11-24T00:00:00Z&TimeZone=UTC`. `AnalyticsController.Statistics` → `AnalyticsService.GetReportAsync` → `AnalyticsStore.SessionsAsync/ActivityAsync/EstimatesAsync` → SQL с владельцем. Формирует корзины, подробности не требует обновлять в БД. 200 `AnalyticsReport` с `buckets`; пустой диапазон данных даёт агрегаты с нулевыми значениями. По умолчанию последние 30 дней до серверного времени. Диапазон положительный и до 366 дней, год конца 2000–2100. Для зоны берётся UTC или распознаваемый IANA ID. Недопустимый диапазон/зона → 400. Проверка R. **На защите.** «Сессия, зарегистрированный ввод и оценка по времени — отдельные источники отчёта». [Controller](../../Focus.Api/Controllers/AnalyticsController.cs#L23) · [Service](../../Focus.Application/Research/AnalyticsService.cs#L10)

### 13. Обновление настроек Avatar

React Preferences → `PUT /settings/avatar` с `{"visibility":"OnlyWhenNeeded","intensity":"Quiet","avatarId":null}`. `SettingsController.SetAvatar` → `AvatarPreferenceCache.WriteAsync` → `SettingsService.SetAvatarAsync` → `SettingsStore.UpdatePreferencesAsync`. Проверяются известные enum и ID. Строка UserPreferences создаётся с defaults, если отсутствовала, затем обновляется avatar часть. 200 тот же объект с нормализованным ID. Проверка P/U. **На защите.** «Preferences хранятся в PostgreSQL, кеш обслуживает быстрые чтения». [SetAvatar](../../Focus.Api/Controllers/SettingsController.cs#L37) · [UpdatePreferencesAsync](../../Focus.Infrastructure/Persistence/SettingsStore.cs#L14)

### 14. Чтение из кеша

Agent `ReadAvatarAsync` и React → `GET /settings/avatar` без тела. `SettingsController.GetAvatar` → `AvatarPreferenceCache.ReadAsync`, ключ из `User.UserId()`. Первый miss → SettingsService/Store, 200 `{"visibility":"OnlyWhenNeeded","intensity":"Balanced","avatarId":null}` для defaults. Следующий GET в течение 10 с возвращает тот же DTO без повторного чтения preferences. Bearer и проверка login выполняются каждый раз. Заголовок private,no-store запрещает кеширование HTTP ответа через shared proxy. Проверка P/U. **На защите.** «Убираю повтор запроса настроек. Право доступа на входе проверяется каждый раз». [GetAvatar](../../Focus.Api/Controllers/SettingsController.cs#L29) · [ReadAsync](../../Focus.Api/Hosting/AvatarPreferenceCache.cs#L13)

### 15. Инвалидация

Выполни GET → PUT с `{"visibility":"Hidden","intensity":"Quiet","avatarId":null}` → GET того же аккаунта. `WriteAsync` держит stripe gate, вызывает сохранение в БД и удаляет старый ключ в finally. Следующий GET возвращает 200 с `"visibility":"Hidden"` после нового чтения. Другой аккаунт продолжает получать собственный объект. Повторная загрузка нужна и после истечения абсолютного TTL. Проверка P/U. **На защите.** «Запись и инвалидацию упорядочиваю одним локальным замком». [WriteAsync](../../Focus.Api/Hosting/AvatarPreferenceCache.cs#L34) · [Интеграция кеша](../../Focus.Api.IntegrationTests/AvatarPreferenceCacheTests.cs#L15)

### 16. Vision

React `PATCH /settings/privacy` с `{"cameraEnabled":true,"visionExperimental":true}` → `AccountService.SetPrivacyAsync` → `AccountStore.SetCameraConsentAsync`. При явном локальном разрешении Python worker/Agent посылает через тот же activity/batch camera-only окно. Для 1000 мс `"vision":{"presentMs":700,"notDetectedMs":0,"unknownMs":300,"facingMs":500,"awayMs":0,"validSamples":5}` плюс нулевые desktop-счётчики, clientEventId и даты. `TelemetryService` валидирует и сохраняет JSONB, 200 IngestionResult. `GET /sessions/S/vision` → `VisionResearch.ReadAsync`, 200 с `observedMs:700, unknownMs:300` для одного такого окна. 403 для disabled, 422 для окна на паузе. Проверка V. **На защите.** «Даю отдельное согласие, измерения доходят в виде длительностей, кадры остаются локально». [Privacy](../../Focus.Api/Controllers/PrivacyController.cs#L23) · [VisionReport](../../Focus.Application/Research/VisionResearch.cs#L13)

### 17. Выход

React logout → `POST /auth/logout?stopCamera=true` с access token и без тела. `AgentApi.SignOutAsync` вызывает тот же endpoint без stopCamera. `AuthController.Logout` читает user/family, optionally отзывает камеру, вызывает `AccountService.LogoutAsync` → `AccountStore.RevokeLoginAsync`, удаление текущей семьи. 204. Следующий запрос со старым токеном 401. Смена пароля — отдельная операция, отзывает все входы аккаунта. Проверка A. **На защите.** «Выход прекращает доступ на сервере, браузер очищает своё состояние отдельно». [Logout](../../Focus.Api/Controllers/AuthController.cs#L61) · [RevokeLoginAsync](../../Focus.Infrastructure/Accounts/AccountStore.cs#L110)

### 18. Невалидный запрос, чужой ресурс или отказ сервера

С bearer отправь `POST /sessions` с `{"plannedDurationSeconds":0}`. MVC model state останавливает запрос до `SessionService`. 400 `{"title":"Request validation failed","status":400,"detail":"Check the required fields, request format, and value limits in the API contract.","traceId":"<request-id>"}` с заголовком X-Request-Id. `GET /sessions/S` без токена даёт 401, с токеном другого пользователя — 404 от `SessionService.GetAsync` и без записей в БД. Необработанное исключение даёт 500 со стандартным Problem Details и типом ошибки в логах сервера. Проверки A/S и `RejectsAmbiguousAndMalformedRequests`. **На защите.** «Разделяю ошибку формата, право доступа и конфликт состояния. Trace ID помогает найти диагностику без вывода секретов». [ApiHosting](../../Focus.Api/Hosting/ApiHosting.cs#L19) · [ApiErrorHandler](../../Focus.Api/Hosting/ApiErrorHandler.cs) · [Проверка формата](../../Focus.Api.IntegrationTests/ReleaseVerificationTests.cs#L28)
