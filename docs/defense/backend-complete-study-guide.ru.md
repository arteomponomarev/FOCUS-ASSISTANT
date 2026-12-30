# Focus Assistant. Полное пособие по защите backend

**Срез исходников** `3a1a3a505f21b37c38330073bd4159c22a998625`, ветка `main`. Публичный Render отвечает версией `e9e7b3c22d8529dd72ae480610afc8ad4484fec1`. Между этими SHA изменились документация и Render workflow. Последние test artifacts и GitHub Actions проверялись отдельно. [Карта чтения](README.md) · [Экспертная шпаргалка](backend-defense-cheatsheet.ru.md)

## Что делает продукт

**Просто.** Человек заводит рабочую сессию, задаёт цели, запускает, приостанавливает и завершает её. Браузер показывает историю и аналитику, Windows Agent с согласия пользователя добавляет наблюдения об активности. Backend соединяет эти факты с аккаунтом и отвечает за правила, права и сохранность.

**Технически.** ASP.NET Core обслуживает 42 бизнес-операции JSON. Слой Application координирует сценарии, Domain ограничивает допустимые изменения сессии, Infrastructure хранит сущности PostgreSQL через EF Core. Engine оценивает короткие окна активности по правилам. Факты о наблюдении, производная оценка и самооценка хранятся раздельно. Дополнительная камера передаёт грубые агрегаты после независимого согласия. Unity реагирует на ограниченный снимок через локальный Agent. [HTTP-карта](backend-request-flows.ru.md) · [Функциональная спецификация](../api/openapi.json) · [Engine](backend-focus-engine.ru.md)

## Карта проектов

| Проект и пространства имён | Роль, интересные типы и связи |
|---|---|
| [Focus.Api](../../Focus.Api) · Focus.Api.Controllers, Focus.Api.Hosting | Composition root `Program`, REST контроллеры Auth/Sessions/Research/Analytics/Settings/Privacy, auth/DI, Problem Details, observability, OpenAPI и кеш. Проект ссылается на Application и Infrastructure. Domain и Engine доступны транзитивно. |
| [Focus.Application](../../Focus.Application) · Accounts, Sessions, Settings, Research, Common | `AccountService`, `SessionService`, `SettingsService`, `TelemetryService`, `VisionResearch`, `AnalyticsService`. Интерфейсы `IAccountStore`, `IAccountPassword`, `ISessionStore`, `ISettingsStore`, `IResearchStore`, `IAnalyticsStore`. TimeProvider приходит через DI. Ссылки на Domain и Engine. |
| [Focus.Domain](../../Focus.Domain) · Entities, Enums | `FocusSession`, `SessionPause`, `SessionGoal`, `User`, `ActivityAggregate`, `FocusStateRecord`, `WorkProfile`, `UserPreferences`, `VisionAggregate`. Содержит правила изменения объектов, живёт без зависимости на HTTP/EF Core. |
| [Focus.Infrastructure](../../Focus.Infrastructure) · Accounts, Persistence и Configurations | `FocusDbContext`, `AccountStore`, `SessionStore`, `ResearchStore`, `SettingsStore`, `AnalyticsStore`, `AccountPassword`. Реализует интерфейсы Application. Подключает Npgsql, переносит отношения и ограничения в SQL. Ссылается на Application и Domain. |
| [Focus.Engine](../../Focus.Engine) | `SignalWindow`, `FocusEstimate`, `FocusClassifier`. Независимый для тестов вычислитель без I/O. Использует Domain enums/агрегаты. |
| [Focus.Agent](../../Focus.Agent) · Sync, Collectors, Hooks | Windows client ссылается на Engine. `AgentApi` общается с API по сети, `SessionAgent` контролирует разрешение, `CaptureBuffer` и `OfflineSync` отправляют агрегаты. `LocalAvatarPipe` и `AvatarBridge` локально обслуживают Unity, `CameraSource` запускает Python. |
| [Focus.Web](../../Focus.Web) · src/api, features | React/Vite, типы из OpenAPI, `createTransport` и `focusApi`. API вызовы по HTTP. RTK Query хранит запросы, саги помогают с жизненным циклом и обновлениями экрана. |
| [Focus.Vision](../../Focus.Vision) и [Focus.Avatar](../../Focus.Avatar) | Python `vision.py` локально считает признаки камеры, Unity Player рисует персонажа. Путь до сервера идёт через Agent. |
| [Focus.Backend.Tests](../../Focus.Backend.Tests), [Focus.Api.IntegrationTests](../../Focus.Api.IntegrationTests) | Первый проект ссылается на Agent/Application/Domain/Engine, второй на API/Agent. xUnit, тестовый clock/хранилища, TestServer и отдельный PostgreSQL. |
| [Focus.ML](../../Focus.ML) | Изолированный учебный опыт OULAD. Серверный pipeline для рабочих сессий его не вызывает. |

```mermaid
flowchart TD
    web["Focus.Web"] -->|HTTP| api["Focus.Api"]
    agent["Focus.Agent"] -->|HTTP| api
    vision["Focus.Vision"] -->|Коды наблюдений| agent
    avatar["Focus.Avatar"] -->|Named pipe| agent
    api -->|Reference| app["Focus.Application"]
    api -->|Reference| infra["Focus.Infrastructure"]
    infra -->|Реализует интерфейсы| app
    infra -->|Reference| domain["Focus.Domain"]
    app -->|Reference| domain
    app -->|Reference| engine["Focus.Engine"]
    agent -->|Reference| engine
    engine -->|Reference| domain
    infra -->|SQL| db["PostgreSQL"]
    unitTests["Focus.Backend.Tests"] -.-> agent
    unitTests -.-> app
    unitTests -.-> domain
    unitTests -.-> engine
    integrationTests["Focus.Api.IntegrationTests"] -.-> api
    integrationTests -.-> agent
```

Стрелка ProjectReference указывает на зависимость сборки. Стрелка HTTP/pipe/SQL обозначает вызов при работе. Application объявляет интерфейс хранилища и не ссылается на EF-реализацию, API знает обе стороны для сборки приложения. Прямое использование `IResearchStore` в ResearchController для read-проекций и чтение Domain records в SettingsController — осознанно более короткий путь, чем универсальные use-case обёртки. API также регистрирует `FocusClassifier`, доступный транзитивно. [Solution](../../FOCUS%20ASSISTANT.slnx) · [API csproj](../../Focus.Api/Focus.Api.csproj) · [Application csproj](../../Focus.Application/Focus.Application.csproj) · [Infrastructure csproj](../../Focus.Infrastructure/Focus.Infrastructure.csproj) · [Agent csproj](../../Focus.Agent/Focus.Agent.csproj)

### Зачем эти технологии

- **C# / .NET 10 / ASP.NET Core.** Типы, async I/O, DI, MVC model binding, auth и middleware доступны в одной поддерживаемой платформе. SDK pinned в global.json. JSON API работает в Linux-контейнере, Windows-зависимый сбор разнесён в Agent. [SDK](../../global.json) · [Target и пакеты](../../Focus.Api/Focus.Api.csproj)
- **EF Core 10.0.13 и Npgsql EF provider 10.0.3.** Используется LINQ, отслеживание и миграции, а для последовательности конкурирующих команд есть параметризованные PostgreSQL блокировки. PostgreSQL 17 обеспечивает долговечность, constraints и JSONB для camera-only агрегата. [Версии](../../Focus.Infrastructure/Focus.Infrastructure.csproj) · [SessionStore](../../Focus.Infrastructure/Persistence/SessionStore.cs)
- **OpenAPI 3.1.1 + Swagger UI.** Документ описывает формы, bearer и ошибки, используется для генерации типов. ASP.NET генерирует спецификацию, Swashbuckle UI показывает её в Development. Совпадение с файлом — invariant в тесте. [Swagger](../../Focus.Api/Hosting/DevelopmentOpenApiUi.cs) · [Спецификация](../api/openapi.json)
- **React/TypeScript/Vite, Redux Toolkit/RTK Query.** Браузер получает статический SPA build, типизированный API client и централизованное сетевое поведение. Query cache и обновление экрана управляются в браузере, PostgreSQL и права остаются у сервера. [Зависимости Web](../../Focus.Web/package.json) · [API state](../../Focus.Web/src/api/state.ts)
- **Docker/Caddy/Render.** Один pipeline собирает клиент и сервер, один upstream origin избегает лишней cross-origin настройки. Managed database живёт отдельно. xUnit, Coverlet и GitHub Actions дают воспроизводимую проверку. [Docker](../../deployment/render.Dockerfile) · [Тесты и release](backend-testing-and-deployment.ru.md)

## Запуск и путь запроса в ASP.NET Core

`WebApplication.CreateBuilder` собирает host, настройки, Kestrel и DI. Особые флаги `--probe-ready`, `--migrate` выходят до HTTP сервера. Обычный host включает JSON logging, лимит Kestrel 1 000 000 bytes, infrastructure, controllers и business services, затем `Build`. Регистрация сервиса говорит контейнеру, как его создать. Middleware — обёртки вокруг обработки HTTP, каждый шаг вызывает следующий или прекращает запрос ответом. [Program](../../Focus.Api/Program.cs)

| Порядок | Ход через код |
|---:|---|
| 1 | При настроенном trusted proxy `UseForwardedHeaders` корректирует scheme и IP. `MapOpenApi().AllowAnonymous()` регистрирует endpoint только в Development/Contract. Map добавляет маршрут, не исполняет действие в момент регистрации. |
| 2 | Middleware добавляет X-Request-Id и структурированный scope. `UseExceptionHandler` и `UseStatusCodePages` преобразуют ошибки в Problem Details. |
| 3 | Production требует HTTPS и добавляет HSTS, Development подключает Swagger middleware и assets. |
| 4 | `UseRouting` выбирает endpoint по HTTP методу и шаблону пути. `UseCors` применяет политику origin. `UseRateLimiter` использует metadata маршрута и лимит auth. |
| 5 | `UseAuthentication` строит principal из Bearer ticket и live login. `UseAuthorization` применяет fallback policy или пропускает `AllowAnonymous`. |
| 6 | `MapHealth` и `MapControllers` предоставляют endpoint delegates. MVC связывает сегменты GUID, query и JSON с параметрами action. `[ApiController]` останавливает неверный model state, например отрицательную длительность. |
| 7 | Контроллер передаёт DTO/claims в сервис. Application выполняет правила, делегирует доменную мутацию, читает или пишет через Infrastructure. |
| 8 | MVC сериализует response records в JSON camelCase и enum strings; `CreatedAtAction` добавляет Location, `NoContent` не сериализует тело. |

[Order](../../Focus.Api/Program.cs#L38) · [JSON, валидация и health](../../Focus.Api/Hosting/ApiHosting.cs#L19) · [Разбор 18 сценариев](backend-request-flows.ru.md)

### DI на примере создания сессии

Конструктор `SessionsController(SessionService sessions, TimeProvider clock, ILogger<SessionsController> logger, IOptions<HttpApiOptions> options)` объявляет то, что нужно action. Контейнер создаёт controller через MVC, получает scoped `SessionService`, который требует `ISessionStore`, и создаёт `SessionStore` с текущим `FocusDbContext`. Это constructor injection. В тесте `new SessionService(fake, clock)` можно собрать вручную. Интерфейс — контракт доступных операций. Переход на другое хранилище потребовал бы реализации тех же правил атомарности и изоляции. [Controller](../../Focus.Api/Controllers/SessionsController.cs#L18) · [Регистрация](../../Focus.Infrastructure/DependencyInjection.cs#L15) · [Подмена](../../Focus.Backend.Tests/ApplicationTests.cs)

Две строки из composition root и инфраструктуры связывают сценарий с хранилищем. [Program](../../Focus.Api/Program.cs#L30) · [Регистрация ISessionStore](../../Focus.Infrastructure/DependencyInjection.cs#L24)

```csharp
builder.Services.AddScoped<SessionService>();
services.AddScoped<ISessionStore, SessionStore>();
```

| Lifetime | Простой смысл | Пример и ошибка выбора |
|---|---|---|
| Singleton | Один объект на host | `TimeProvider.System`, `FocusClassifier`, `IAccountPassword`, `ApiRuntimeMetrics`, `AvatarPreferenceCache`. Потокобезопасность нужна при одновременных запросах. Нельзя захватить scoped DbContext в поле кеша. |
| Scoped | Один объект на scope HTTP запроса или ручного тестового scope | Сервисы Application, store и `AddDbContext`. Одна операция может добавить связанные строки в одном контексте. Общий DbContext на все запросы смешал бы состояния и сломал конкурентные операции. |
| Transient | Новый экземпляр при каждом resolve | В рассмотренном composition root нет явной прикладной `AddTransient`. Это полезно для лёгких объектов без состояния. Случайно заменить единый на запрос context на transient значит получить отдельные trackers и риск несогласованной записи. |

`await` позволяет не удерживать поток во время сетевого ожидания, но не превращает SQL в фоновые задания. `CancellationToken` идёт вниз по call chain, PostgreSQL transaction охватывает критические записи, сериализация начинается после результата action. Подробный isolated-cache пример приведён в [тестах и развёртывании](backend-testing-and-deployment.ru.md).

## SOLID для разговора по реальному коду

| Принцип и объяснение | Реальный пример и граница |
|---|---|
| **S — Single Responsibility.** Один главный повод менять объект. | `FocusClassifier.Evaluate` содержит правила, HTTP и хранение не входят. `ResearchController` сочетает транспорт и часть presentation orchestration Current, это место наблюдаемого усложнения. [Classifier](../../Focus.Engine/FocusClassifier.cs#L29) · [Current](../../Focus.Api/Controllers/ResearchController.cs#L63) |
| **O — Open/Closed.** Новое поведение по возможности добавляют через контракт. | `IAccountPassword` позволяет подменить реализацию и тестовое поведение без переписывания AccountService. Ветви `Evaluate` изменяются в самом Engine, расширение классификации требует версии и тестов. [Порты](../../Focus.Application/Accounts/IAccountStore.cs) · [Реализация](../../Focus.Infrastructure/Accounts/AccountPassword.cs) |
| **L — Liskov Substitution.** Подстановка реализации сохраняет смысл операций. | `SessionService` работает с `ISessionStore` и тестовым store. Любая замена обязана сохранить owner-scoping и outcome callback. Fake не заменяет проверку конкурентных свойств PostgreSQL и SQL-контракт. [Интерфейс](../../Focus.Application/Sessions/ISessionStore.cs) · [Тесты](../../Focus.Backend.Tests/ApplicationTests.cs) |
| **I — Interface Segregation.** Код получает близкие по назначению операции. | `IAnalyticsStore` отделён от `ISettingsStore`. `IResearchStore` объединяет чтение и ingest-запросы и частично широк. Дробление оправдано, если эти роли начнут меняться независимо. [Интерфейсы аналитики](../../Focus.Application/Research/AnalyticsModels.cs) · [Research](../../Focus.Application/Research/IResearchStore.cs) |
| **D — Dependency Inversion.** Сценарий зависит от контракта, детали DB реализуют его. | `SessionService(ISessionStore, TimeProvider)`; `SessionStore` в инфраструктуре, связка в API через AddInfrastructure. `TelemetryService` сознательно зависит от конкретного `FocusClassifier` без I/O. [SessionService](../../Focus.Application/Sessions/SessionService.cs#L11) · [DI](../../Focus.Infrastructure/DependencyInjection.cs#L15) |

**Архитектурные компромиссы.** Слоистый модульный backend развёртывается монолитом. Направление интерфейсов похоже на Clean Architecture, но проект не декларирует строгую реализацию всех её границ. Agent, Python и Unity — самостоятельные локальные процессы; PostgreSQL и Caddy как компоненты развёртывания не образуют сеть backend-микросервисов. Store — специализированные реализации repository-подобного доступа, общего GenericRepository нет. Tracking/SaveChanges и транзакция `SessionStore` выполняют роль Unit of Work без отдельного `IUnitOfWork`. DTO records отделяют протокол от entities, `FocusSession` меняется контролируемыми методами, а `FocusEstimate` и `AvatarSettings` — records-значения. Идемпотентность работает у загрузки по client ID, lifecycle команды при ошибочном повторе возвращают конфликт. Cache-aside у Avatar дополняется удалением после записи. [Store](../../Focus.Infrastructure/Persistence/SessionStore.cs) · [Session aggregate](../../Focus.Domain/Entities/FocusSession.cs) · [Cache](../../Focus.Api/Hosting/AvatarPreferenceCache.cs)

## Что говорить на защите

### 60 секунд

«Focus Assistant помогает планировать рабочие сессии, фиксировать цели и анализировать историю. ASP.NET Core обслуживает React и Windows Agent. Application управляет сценариями, Domain проверяет действия с сессией, Infrastructure сохраняет в PostgreSQL через EF Core. Пользователь входит и получает opaque bearer token, сервер проверяет ещё активность login и владельца ресурса. Телеметрия приходит агрегатами после согласия, Engine применяет объяснимые правила и хранит версию результата. В Render работают React и API с managed PostgreSQL. Бизнес-логику повторно проверяли Coverlet и набор тестов. Я покажу эти части на одном сценарии создания и завершения сессии».

### 3 минуты архитектуры

- **0:00–0:45.** Покажи диаграмму, csproj и Program. Назови composition root и пять backend-проектов. Объясни, почему interface находится в Application, а SQL в Infrastructure.
- **0:45–1:45.** Возьми `POST /api/v1/sessions`. Покажи Bearer validation, DTO с Range, `SessionsController.Create`, `SessionService.CreateAsync` и `SessionStore.AddAsync`. Продемонстрируй CreatedAtAction и возврат `SessionResponse`.
- **1:45–3:00.** Открой `SessionStore.UpdateAsync`; сравни чтение и транзакционную мутацию. Дай пример pause/resume, покажи scope одного DbContext. Заверши изоляцией по owner/id и тестом с чужим UUID.

### 5 минут технического разбора

| Время | Говори и показывай |
|---|---|
| 0:00–1:00 | Login → PasswordHasher → AccountLogins → claims/tickets → middleware. 15 мин и 7 дней, refresh replace, отзываемая семья. |
| 1:00–2:00 | Planned → Active → Paused → Active → Completed. Покажи, что pause — отдельная строка и оставляет elapsed/active разными. |
| 2:00–3:10 | Aggregate DTO → проверка owner/consent/границ → ID duplicate → Activity + State в одной транзакции. Приведи пример 60 с Allowed из теста. |
| 3:10–4:00 | Объясни Problem Details 400/409/422 и traceId. Покажи, что событие логируется с идентификатором, без содержимого ввода. |
| 4:00–5:00 | Cache-aside 10 секунд, ключ GUID и invalidate. Закрой разговор проверенными тестами и публичным Render SHA. |

### 10 минут демонстрации

1. **0:00–1:00.** Открой [приложение](https://focus-assistant-5rnu.onrender.com), [ready](https://focus-assistant-5rnu.onrender.com/health/ready) и [release](https://focus-assistant-5rnu.onrender.com/health/release). Для Free заложи cold start. Резерв — локальный Development и [прошлый smoke](../submission/stage4-cloud.md).
2. **1:00–3:30.** Войди в подготовленный демонстрационный аккаунт или используй локальный fixture. Создай 20-минутную сессию с одной целью, Start → Pause → Resume → Complete. Укажи outcome, оценки 4 и 3. Открой History и Analytics, перезагрузи, при необходимости снова войди и прочитай ту же сессию. Фактическое сохранение после замены контейнера покажи по существующему отчёту, без живого рестарта. Agent/камера для этого сценария не обязательны.
3. **3:30–5:00.** В IDE открой `Program.cs`, `SessionsController.cs`, `SessionService.cs`, `FocusSession.cs`, `SessionStore.cs`. Проследи Complete и владельца. Покажи migrations snapshot.
4. **5:00–6:30.** В локальном Swagger с готовой dev БД покажи `GET /api/v1/auth/me` после Authorize и неверный DTO на своей тестовой базе. Открывай `http://localhost:55459/api/docs` при launch profile или `http://127.0.0.1:8080/api/docs` при явном bind ниже. Если локальный сервер недоступен, открой offline OpenAPI.
5. **6:30–8:00.** Покажи `FocusClassifierTests`, тест ownership/idempotency и отчёт Coverlet. Скажи, какие сборки входят в 87,44%. Покажи `AvatarPreferenceCache` и тест с out-of-band записью, где видно попадание.
6. **8:00–10:00.** Сравни production SHA и HEAD, покажи зелёный [Backend run релиза](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/47204822883) и отдельный workflow. Пройди три замечания по таблице ниже. Секреты и реальные аккаунты оставь закрытыми.

Для Swagger с уже подготовленной локальной базой и заданной приватно `ConnectionStrings__PostgreSQL`:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:DOTNET_ENVIRONMENT = 'Development'
dotnet run --project Focus.Api --no-launch-profile -- --urls http://127.0.0.1:8080
```

[Launch profile](../../Focus.Api/Properties/launchSettings.json) · [API Getting Started](../api/README.md) · [Backend reproduction](../testing/backend.md)

### Ответ на замечания Павло Андриаша

«Первое замечание было о публичном ресурсе. Сейчас можно открыть Render HTTPS и сравнить версию с отчётом прохождения smoke на managed PostgreSQL. Второе — полнота автоматизации. Exact-SHA CI пройден, а workflow для проверенного деплоя ждёт настройки Render-ключа и ещё не запускался. Фактический Render release состоялся через API. Третье — продвинутый механизм. Я добавил cache-aside настроек Avatar на 10 секунд, с отдельным ключом для аккаунта и инвалидацией PUT. Для моего одного API-процесса выбор локального кеша уменьшает обращения за настройками. Интеграционный тест показывает hit, изоляцию и обновление. Решение об оценке остаётся за экспертом». [Отчёт](../submission/backend-expert-feedback-remediation.md)

## Учебный маршрут на вечер

Каждую тему пройди с открытым кодом. Сначала перескажи без терминов, затем назови метод и покажи одну строку.

| Тема и с чего начать | Понять и запомнить | Своими словами и упражнение | Три вопроса к себе |
|---|---|---|---|
| 1. HTTP и слои. [Program](../../Focus.Api/Program.cs), [Create](../../Focus.Api/Controllers/SessionsController.cs#L23) | Endpoint, DTO, middleware, 201 Location. | Нарисуй путь POST и обведи точку, где начинается правило. | Кто связывает JSON? Кто создаёт сессию? Что сериализуется? |
| 2. DI. [DependencyInjection](../../Focus.Infrastructure/DependencyInjection.cs#L15) | Конструктор, интерфейс, scoped, singleton, transient. | Проследи Resolve для SessionService. Подставь fake мысленно. | Кто создаёт store? Где scope? Почему singleton DbContext опасен? |
| 3. Lifecycle. [FocusSession](../../Focus.Domain/Entities/FocusSession.cs#L45) | Enum, pause, active = elapsed − paused. | Посчитай для 25 мин и 10 мин паузы, нарисуй граф. | Какие состояния завершаются? Когда редактируется цель? Каков статус второй паузы? |
| 4. Auth. [AccountAuthentication](../../Focus.Api/Hosting/AccountAuthentication.cs), [AuthController](../../Focus.Api/Controllers/AuthController.cs) | 15 мин, 7 дней, claims, family, owner predicate. | Изобрази два пользователя и проверку чужого ID. | Что в БД? Чем refresh отличается от logout? Где возникает 401? |
| 5. SQL и атомарность. [SessionStore](../../Focus.Infrastructure/Persistence/SessionStore.cs#L44) | PK/FK/unique, tracking, locks, SaveChanges/commit. | Переведи ListAsync в псевдо-SQL, объясни rollback. | Почему FOR UPDATE? Что делает AsNoTracking? Что запрещено runtime роли? |
| 6. Engine и consent. [TelemetryService](../../Focus.Application/Research/TelemetryService.cs), [FocusClassifier](../../Focus.Engine/FocusClassifier.cs) | 15 с nominal, 24 ч late, duplicate, 75/98/50/25 и precedence. | Реши четыре примера из теста вручную. | Почему Idle ≠ отсутствие? Что происходит при повторе? Что меняет камера? |
| 7. Ошибки и кеш. [ApiErrorHandler](../../Focus.Api/Hosting/ApiErrorHandler.cs), [AvatarPreferenceCache](../../Focus.Api/Hosting/AvatarPreferenceCache.cs) | 400/401/403/404/409/422, trace, GUID, TTL 10. | Объясни, что будет с параллельным GET после PUT. | Где hit? Выполняется ли auth? Почему finally вызывает Remove? |
| 8. Доказательства. [Workflow](../../.github/workflows/backend-ci.yml), [Тесты](backend-testing-and-deployment.ru.md) | 58/16/1, 87,44/78,17, scope, health/release, CI vs CD. | Назови SHA и покажи два реальных test cases. | Что измеряет branch coverage? Что уже делал Render? Почему CD остаётся открытым? |

**В последний день.** 10 минут на диаграмму, 10 на auth и сессии, 10 на Engine и кеш, 10 на доказательства. Один раз прогони десятиминутный рассказ, сохрани offline ссылки и скриншоты имеющейся проверки. Начни с [короткой шпаргалки](backend-defense-cheatsheet.ru.md), затем ответь вслух на незнакомые [вопросы](backend-defense-qa.ru.md).
