# Шпаргалка для защиты backend

**Одна фраза.** «Focus Assistant сохраняет сессии, цели и согласованные агрегаты активности, вычисляет объяснимую оценку и ограничивает все пользовательские операции владельцем».

**Срез** `3a1a3a505f21b37c38330073bd4159c22a998625`. **Render** `e9e7b3c22d8529dd72ae480610afc8ad4484fec1`. **Цифры** 42 API операции, 11 таблиц, 8 миграций, 58+16 прошли, 1 Unity visual пропущен, 87,44% строк и 78,17% ветвей business logic. [Полное пособие](backend-complete-study-guide.ru.md) · [Индекс](README.md)

```mermaid
flowchart LR
    web["React"] -->|HTTP| api["API и DI"]
    agent["Windows Agent"] -->|HTTP| api
    vision["Локальная Vision"] --> agent
    avatar["Unity Avatar"] <-->|Named pipe| agent
    api --> app["Application"]
    api --> infra["Infrastructure"]
    infra -->|Реализует порты| app
    app --> domain["Domain"]
    infra --> domain
    app --> engine["Engine"]
    agent --> engine
    engine --> domain
    infra -->|EF Core и Npgsql| pg["PostgreSQL"]
```

| Проект | Что сказать |
|---|---|
| Focus.Api | HTTP, auth, DI, ошибки, OpenAPI, кеш. |
| Focus.Application | Оркестрация use cases и интерфейсы хранилищ. |
| Focus.Domain | Модели и инварианты, например допустимый переход сессии. |
| Focus.Infrastructure | EF Core, ключи и индексы, блокировки, SQL, пароли. |
| Focus.Engine | Детерминированная оценка окна и её версия. |
| Focus.Agent / Focus.Vision / Focus.Avatar | Внешние локальные процессы Windows. Агрегаты, коды наблюдений и интерфейс соответственно. |
| Focus.Web | React SPA, типизированный API, RTK Query, bearer transport. |
| Два проекта тестов | Unit с fake/clock, integration HTTP/PostgreSQL и контракт. |

## 20 файлов и методов, которые стоит открыть

| № | Якорь | Что показать |
|---:|---|---|
| 1 | [Program](../../Focus.Api/Program.cs#L26) | DI, порядок middleware и mapping. |
| 2 | [DependencyInjection.AddInfrastructure](../../Focus.Infrastructure/DependencyInjection.cs#L15) | Контракты, scoped context и Npgsql. |
| 3 | [AuthController.Login/Refresh](../../Focus.Api/Controllers/AuthController.cs#L38) | SignIn, protector и refresh rotation. |
| 4 | [AccountAuthentication.ValidateAccessAsync](../../Focus.Api/Hosting/AccountAuthentication.cs#L76) | Claims и живой login. |
| 5 | [AccountPassword.Verify](../../Focus.Infrastructure/Accounts/AccountPassword.cs#L21) | Identity hash и dummy path. |
| 6 | [AccountStore.RotateLoginAsync](../../Focus.Infrastructure/Accounts/AccountStore.cs#L91) | Delete старого login и insert replacement. |
| 7 | [SessionsController.Create](../../Focus.Api/Controllers/SessionsController.cs#L23) | DTO, user claim, 201 Location. |
| 8 | [SessionService.CompleteAsync](../../Focus.Application/Sessions/SessionService.cs#L54) | Рейтинги и outcomes под одной операцией. |
| 9 | [FocusSession.Start/Pause/Resume/Complete](../../Focus.Domain/Entities/FocusSession.cs#L45) | Инварианты перехода. |
| 10 | [SessionStore.UpdateAsync](../../Focus.Infrastructure/Persistence/SessionStore.cs#L44) | Owner lock, session lock, SaveChanges, commit. |
| 11 | [FocusDbContext.OnModelCreating](../../Focus.Infrastructure/Persistence/FocusDbContext.cs#L28) | Регистрация IEntityTypeConfiguration. |
| 12 | [ResearchController.Upload](../../Focus.Api/Controllers/ResearchController.cs#L24) | Вход агрегатов, метрический счётчик. |
| 13 | [TelemetryService.PersistAsync](../../Focus.Application/Research/TelemetryService.cs#L33) | Consent, timestamps, duplicates, запись baseline. |
| 14 | [FocusClassifier.Evaluate](../../Focus.Engine/FocusClassifier.cs#L29) | Порядок веток и доказуемое reason. |
| 15 | [VisionResearch.CompareAsync](../../Focus.Application/Research/VisionResearch.cs#L33) | Пересечение camera и desktop. |
| 16 | [AnalyticsService.GetReportAsync](../../Focus.Application/Research/AnalyticsService.cs#L10) | Отчёт и календарные интервалы. |
| 17 | [AvatarPreferenceCache.ReadAsync/WriteAsync](../../Focus.Api/Hosting/AvatarPreferenceCache.cs#L13) | Key, hit, TTL, invalidation. |
| 18 | [ApiErrorHandler.TryHandleAsync](../../Focus.Api/Hosting/ApiErrorHandler.cs#L9) | Failure → status → Problem Details. |
| 19 | [AgentApi.CheckAsync/UploadAsync](../../Focus.Agent/Sync/AgentApi.cs#L39) | Разрешение сессии и отправка. |
| 20 | [DatabaseHealthCheck.CheckHealthAsync](../../Focus.Api/Hosting/DatabaseHealthCheck.cs#L12) | Connect и нет pending migrations. |

## 15 важных API операций

К каждому пути добавь `/api/v1`. `{id}` — сессия владельца. Bearer обязателен после первых трёх строк.

| Метод и путь | Что покажет |
|---|---|
| POST `/auth/register` | 201 Profile, дубликат 409. |
| POST `/auth/login` | 200 access/refresh, неверный пароль 401. |
| POST `/auth/refresh` | 200 новые tickets, прежние отзываются. |
| GET `/auth/me` | Профиль из claims. |
| POST `/auth/logout` | 204, отзыв семьи. |
| POST `/sessions` | 201 Planned. |
| POST `/sessions/{id}/start` | 200 Active. |
| POST `/sessions/{id}/pause` | 200 Paused. |
| POST `/sessions/{id}/resume` | 200 Active, закрытие паузы. |
| POST `/sessions/{id}/complete` | 200 Completed, оценки/цели. |
| POST `/sessions/{id}/goals` | 201 Pending, в Planned. |
| POST `/sessions/{id}/activity/batch` | 200 created/duplicates, consent и транзакция. |
| GET `/sessions/{id}/focus-states/current` | Текущая оценка, цель и статус. |
| GET `/analytics/summary` | Totals по аккаунту. |
| GET `/settings/avatar` | Кеш с TTL 10 с. |

В полном [списке запросов](backend-request-flows.ru.md) есть также PUT avatar, PATCH privacy, Vision и scope всех API. Swagger Development — [launch profile](../../Focus.Api/Properties/launchSettings.json) `http://localhost:55459/api/docs`, при явном bind demo на 8080 — `http://127.0.0.1:8080/api/docs`.

## Что запомнить

- **БД.** Users → Credentials → Logins. Users → UserPreferences, WorkProfiles → ProcessRules, FocusSessions → SessionGoals, SessionPauses, ActivityAggregates, FocusStateRecords. Profile может ссылаться на свои сессии, estimate на агрегат той же сессии. Unique session/client ID и одна открытая пауза. `__EFMigrationsHistory` отдельная. [ERD и FK](backend-database-and-security.ru.md)
- **Auth.** Login → hash verify → DB login → opaque Data Protection ticket. Access 15 мин, refresh 7 дней. Каждый защищённый запрос: unprotect → expiry → active login → principal → owner filter. Refresh заменяет login, logout отзывает family. [Код](../../Focus.Api/Hosting/AccountAuthentication.cs)
- **Session.** Planned → Active ⇄ Paused → Completed или Cancelled из нетерминального состояния. Elapsed − Paused = Active. Обе оценки 1–5, рефлексия ≤1000, goal outcomes при complete. [Модель](../../Focus.Domain/Entities/FocusSession.cs)
- **Engine.** Break → Absent (≥120 с, ≥98% idle, нулевой ввод/смены) → Idle (≥75%) → Distracted (категория, ≥6 switches/мин, idle <50%) → Focused (Allowed, ≤2 switches/мин, idle ≤25%, есть ввод) → Neutral. Версия `rules-1.0.0`. Эксперимент Idle → Absent при тишине, overlap ≥80%, camera ≥12 с, samples ≥12 и ≥90% not detected. 15-секундные окна агента не достигают baseline Absent. [Правила](backend-focus-engine.ru.md)
- **Cache.** MemoryCache singleton 512 записей, 32 stripe gates, GUID key, абсолютные 10 с. PUT удаляет ключ в finally. Auth login check всё ещё ходит в БД. [Код](../../Focus.Api/Hosting/AvatarPreferenceCache.cs) · [Тест](../../Focus.Api.IntegrationTests/AvatarPreferenceCacheTests.cs)
- **Тесты.** Покажи [классификацию](../../Focus.Backend.Tests/FocusClassifierTests.cs), [ownership/duplicate](../../Focus.Api.IntegrationTests/ResearchWorkflowTests.cs), [контракт](../../Focus.Api.IntegrationTests/ContractTests.cs). Coverlet учитывает Domain/Application/Engine, 724/828 строк, gate 80%. [Команды и доказательства](backend-testing-and-deployment.ru.md)
- **Production.** Render TLS → Caddy PORT 10000 (React и proxy) → Kestrel loopback 8080 → Render PostgreSQL 17 по приватной сети. Key seed и runtime connection подаются при старте. Readiness проверяет подключение и миграции. [Приложение](https://focus-assistant-5rnu.onrender.com) · [Готовность](https://focus-assistant-5rnu.onrender.com/health/ready) · [Версия](https://focus-assistant-5rnu.onrender.com/health/release)

## Три замечания эксперта

| Было | Что показать |
|---|---|
| −1, нет публичного ресурса | Есть HTTPS и managed DB; показать live, ready, release и [smoke/persistence](../submission/stage4-cloud.md). |
| −1, частичный CI/CD | Зелёный exact-SHA CI, Render LIVE через API, workflow утверждён в репозитории. 0 запусков GitHub CD на проверке, ключ ранее отсутствовал. [CI/CD](../submission/stage4-cicd.md) |
| −1, нет кеша/сообщений/алертов | Показать GET/PUT Avatar и тест реального hit. [Ремедиация](../submission/backend-expert-feedback-remediation.md) |

Текущая экспертная оценка из обратной связи 7/10. Возможность пересмотра решает эксперт.

## 25 наиболее вероятных вопросов

| Вопрос | Ответ на одну реплику |
|---|---|
| 1. Кто создаёт зависимости? | Composition root в Program, AddInfrastructure мапит интерфейсы на реализации. |
| 2. Где правило перехода? | FocusSession.RequireStatus и команды Start/Pause/Resume/Complete. |
| 3. Почему DbContext scoped? | Один request scope для tracking, lifetime и общей транзакции. |
| 4. Почему Postgres? | Связи, транзакции, долговечность и реальные OLTP ограничения. |
| 5. Где пароль? | Identity hash в AccountCredentials, пароль нужен при проверке. |
| 6. JWT? | Opaque ticket AddBearerToken с Data Protection и login-сверкой. |
| 7. Что после logout? | Сервер удаляет login family; старый ticket больше не пройдёт. |
| 8. Чужой UUID? | UserId из claims, два предиката, 404. |
| 9. Когда 409? | Неверный lifecycle, overlap или ID заново с другим содержимым. |
| 10. Что такое 422? | Правильная форма, но окно вне разрешённого времени или слишком старое. |
| 11. Что хранит telemetry? | Окно, счётчики, процесс; отдельным camera-only окном шесть чисел. |
| 12. Зачем ClientEventId? | Повтор после таймаута не создаёт вторую запись. |
| 13. Как сохраняется Atomicity? | Общий scoped context и транзакция SessionStore. |
| 14. Что делает Engine? | Версионированное правило по окну с причиной. |
| 15. Что значит Idle? | ≥75% бездействия на компьютере, о внимании достоверного вывода нет. |
| 16. Что меняет камера? | Только экспериментальное Idle → Absent при строгих воротах. |
| 17. Где таймер паузы? | SessionPauses, затем пересечение диапазонов и вычитание. |
| 18. Почему не Redis? | Ограниченный локальный кеш достаточен для одного процесса. |
| 19. TTL и инвалидация? | 10 с absolute, PUT → Remove под тем же stripe. |
| 20. Как доказывается cache hit? | Интеграционный тест меняет БД мимо кеша, GET ещё видит предыдущий DTO. |
| 21. Как найти ошибку? | Problem Details с traceId и X-Request-Id, JSON scopes. |
| 22. Что означают 87,44%? | Доля исполнившихся строк трёх business-сборок. |
| 23. Где публичный Swagger? | UI включён в Development. На публичном сервере покажу приложение и health. |
| 24. CI/CD уже выполнен? | CI успешен и Render LIVE через API. Отдельных запусков GitHub CD при проверке 0. |
| 25. Почему не работает после cold start сразу? | Free сервис просыпается по запросу; проверь readiness и оставь локальный резерв. |

**Ограничения, которые стоит назвать вслух.** Эвристики Engine, окна без свежих наблюдений, Free sleep/expiry, per-instance cache и rate limiter, зависимость auth от БД, физическая камера/Unity требуют отдельного smoke, OULAD не участвует в live оценке. Способ показать за 10 минут и более длинные ответы есть в [пособии](backend-complete-study-guide.ru.md#10-минут-демонстрации) и [64 вопросах](backend-defense-qa.ru.md).
