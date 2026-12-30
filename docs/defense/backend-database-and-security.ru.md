# PostgreSQL, EF Core и безопасность

[Карта пособия](README.md) · [HTTP-сценарии](backend-request-flows.ru.md) · [Развёртывание](backend-testing-and-deployment.ru.md)

## Кто за что отвечает

**Просто.** PostgreSQL хранит строки, переживающие выключение API. EF Core переводит выражения C# в SQL и превращает строки обратно в объекты. Npgsql — драйвер между приложением и сервером базы.

**В коде.** `FocusDbContext` наследует `DbContext`. Свойства `Users`, `FocusSessions`, `SessionGoals`, `ActivityAggregates`, `FocusStateRecords` — `DbSet<T>`, точки входа в запросы. Остальные сущности доступны через `Set<T>()`. `OnModelCreating` находит `IEntityTypeConfiguration<T>` в сборке. `DependencyInjection.AddInfrastructure` валидирует строку подключения и настраивает `UseNpgsql`. База реляционная: внешние ключи проверяют связи, транзакции обеспечивают общую фиксацию, индексы ускоряют поиск. In-memory хранилище утратило бы историю после перезапуска и не воспроизвело бы семантику реального PostgreSQL. [FocusDbContext](../../Focus.Infrastructure/Persistence/FocusDbContext.cs#L6) · [DI](../../Focus.Infrastructure/DependencyInjection.cs#L15) · [Конфигурации](../../Focus.Infrastructure/Persistence/Configurations)

## Схема

Диаграмма показывает все **11 таблиц приложения** по snapshot. Отдельно физическая база EF имеет служебную `__EFMigrationsHistory`. `AccountLogins` ссылается на `AccountCredentials`; привязка оценки к агрегату необязательна у старых данных. Camera-only окно и desktop-окно используют одну таблицу. [Последний snapshot](../../Focus.Infrastructure/Persistence/Migrations/FocusDbContextModelSnapshot.cs) · [Словарь фактического каталога PostgreSQL](../database/oltp-data-dictionary.md)

```mermaid
erDiagram
  Users ||--o| AccountCredentials : owns
  AccountCredentials ||--o{ AccountLogins : authorizes
  Users ||--o| UserPreferences : configures
  Users ||--o{ WorkProfiles : owns
  Users ||--o{ FocusSessions : owns
  WorkProfiles ||--o{ ProcessRules : lists
  WorkProfiles |o--o{ FocusSessions : supplies
  FocusSessions ||--o{ SessionGoals : contains
  FocusSessions ||--o{ SessionPauses : records
  FocusSessions ||--o{ ActivityAggregates : receives
  FocusSessions ||--o{ FocusStateRecords : records
  ActivityAggregates |o--o| FocusStateRecords : explains
```

| Таблица | Ключевые поля, ограничения и пользователи |
|---|---|
| `Users` | `Id uuid` PK, Email unique, DisplayName, CreatedAt, TelemetryConsentAt и CameraConsentAt nullable, VisionExperimental. AccountStore создаёт пользователя, обновляет имя/согласия, удаляет аккаунт. |
| `AccountCredentials` | UserId — PK и FK с каскадом к Users. Уникальный NormalizedEmail и PasswordHash. Читается при Login и смене пароля. |
| `AccountLogins` | Id PK, UserId FK к credentials, ExpiresAt, nullable FamilyId для старых записей. Индекс UserId/ExpiresAt и уникальная пара UserId/FamilyId. Проверка токена, refresh и logout. |
| `FocusSessions` | Id PK, UserId FK, CreatedAt/StartedAt/EndedAt, PlannedDuration interval, Status int, оценки и Reflection. Опциональный составной FK (UserId, WorkProfileId) гарантирует общий аккаунт. Индексы по владельцу, времени и профилю. SessionStore и AnalyticsStore. |
| `SessionGoals` | Id PK, FocusSessionId FK и индекс, Description ≤500, Status. Запись через агрегат FocusSession, чтение вместе с сессией. |
| `SessionPauses` | Id PK, FocusSessionId FK, StartedAt и nullable EndedAt. CHECK EndedAt ≥ StartedAt или null. Частичный уникальный индекс по FocusSessionId при EndedAt IS NULL. Pause/resume/complete и расчёт длительности. |
| `UserPreferences` | UserId PK/FK, FocusMinutes, ShortBreakMinutes, LongBreakMinutes, IntervalsBeforeLongBreak, Visibility, Intensity, AvatarId. При отсутствии строки SettingsService возвращает defaults. |
| `WorkProfiles` | Id PK, UserId FK, Name, Description, FocusMinutes, BreakMinutes. Альтернативный ключ UserId/Id нужен для FK сессии. Profiles API и чтение правил при принятии телеметрии. |
| `ProcessRules` | PK (WorkProfileId, ProcessName), FK к профилю, Category. Словарь процесса в оценке. |
| `ActivityAggregates` | Id PK, FocusSessionId FK, начало/конец, счётчики, ActiveProcessName, ClientEventId nullable для legacy, Vision JSONB nullable. Unique (FocusSessionId, ClientEventId). Индекс FocusSessionId/StartedAt. CHECK CameraOnly требует JSON-объект, нулевые desktop-счётчики и отсутствие процесса при Vision. |
| `FocusStateRecords` | Id PK, FK к сессии и составной FK к агрегату (FocusSessionId, ActivityAggregateId). Связанный агрегат уникален. State, интервал, RuleVersion, Reason, InputProcessCategory для воспроизводимости. Read API и отчёты. |

`uuid` хранит идентификатор, `timestamp with time zone` — момент, который приложение нормализует к UTC. Enum в таблице числовой, API сериализует его строкой. `NOT NULL` запрещает отсутствующее обязательное поле, unique не допускает повтор ключа, FK препятствует висячей ссылке, CHECK проверяет конкретное выражение. Условные правила вроде 1–5 для рейтинга проверяются API и доменом. Схема сохраняет в основном отдельные факты, а JSONB Vision содержит ограниченный объект одного окна. Сохранённая категория и версия описывают расчёт в момент записи, смена текущего профиля их не переписывает. [FocusSessionConfiguration](../../Focus.Infrastructure/Persistence/Configurations/FocusSessionConfiguration.cs) · [ActivityAggregateConfiguration](../../Focus.Infrastructure/Persistence/Configurations/ActivityAggregateConfiguration.cs) · [3NF и проверки](../database/oltp-verification.md)

## Транзакции и change tracking

**Просто.** При изменении загруженного объекта EF запоминает различия. Транзакция делает команду целой: либо сессия завершена и все переданные цели записаны, либо сохраняется прежнее состояние.

**В коде.** `SessionStore.UpdateAsync` начинает транзакцию, берёт `FOR SHARE` на Users, затем `FOR UPDATE` на выбранной сессии с предикатом owner. Грузит goals и pauses через `AsSplitQuery` с tracking, ждёт callback, выполняет `SaveChangesAsync` и `CommitAsync`. Асинхронный callback телеметрии добавляет новые отслеживаемые строки через тот же scoped context. Исключение до commit оставляет транзакцию без фиксации. Фиксированный порядок блокировок снижает риск конфликтов с отзывом согласия и параллельной загрузкой. В `AccountStore` и `SettingsStore` есть свои операции с блокировками и целевыми update. `ExecuteUpdateAsync` и `ExecuteDeleteAsync` сразу выполняют SQL, поэтому для нескольких таких операций нужен отдельный transaction. Читающие запросы с `AsNoTracking` экономят память. Сам `DbContext` не потокобезопасен, внутри одного запроса await-операции с ним идут последовательно. [SessionStore](../../Focus.Infrastructure/Persistence/SessionStore.cs#L44) · [AccountStore.ChangePasswordAsync](../../Focus.Infrastructure/Accounts/AccountStore.cs#L61) · [SettingsStore](../../Focus.Infrastructure/Persistence/SettingsStore.cs#L14)

### Как прочитать LINQ глазами SQL

Ниже SQL-смысл, без претензии на дословные SQL-логи Npgsql. Параметры передаются отдельно от текста запроса.

| Исходное выражение и метод | Что попросит PostgreSQL |
|---|---|
| `db.Set<AccountCredential>().AsNoTracking().Include(x => x.User).SingleOrDefaultAsync(x => x.NormalizedEmail == email, ct)` | Связать credential с Users и найти ровно один результат по нормализованному email. Сделано для входа. [FindForLoginAsync](../../Focus.Infrastructure/Accounts/AccountStore.cs#L12) |
| `AnyAsync(x => x.UserId == userId && x.Id == loginId && x.ExpiresAt > now, ct)` | Спросить `EXISTS` о ещё активном login конкретного аккаунта. Hash пароля для этой проверки не нужен. [IsLoginActiveAsync](../../Focus.Infrastructure/Accounts/AccountStore.cs#L88) |
| `Where(x => x.UserId == owner)` → `LongCountAsync` → `OrderBy(...).ThenBy(...).Skip(...).Take(...)` | Отдельный COUNT, затем ORDER BY COALESCE(StartedAt, CreatedAt), Id, OFFSET и LIMIT. Id разрывает равенство дат. Include/Split загружает связанные строки для страницы. [SessionStore.ListAsync](../../Focus.Infrastructure/Persistence/SessionStore.cs#L28) |
| `FindByClientIdsAsync` с `clientIds.Contains(...)` | Выбрать строки одного сеанса, UUID которых входят в переданный набор. Сопоставление содержимого после загрузки отличает повтор от конфликта. [ResearchStore](../../Focus.Infrastructure/Persistence/ResearchStore.cs#L33) |
| `Where(... x.Vision == null ...).Select(x => new ObservedActivity(...))` | Отфильтровать desktop-окна владельца по дате начала, выбрать только нужные столбцы. Camera-only строки не попадут в счётчик ввода. [AnalyticsStore.ActivityAsync](../../Focus.Infrastructure/Persistence/AnalyticsStore.cs#L17) |
| `x.StartedAt < window.To && x.EndedAt > window.From` → `OrderBy(x => x.FocusSessionId).ThenBy(x => x.StartedAt)` | Отобрать пересечения интервалов, упорядочить для потоковой обработки и отсечения повторно покрытого времени. [AnalyticsStore.EstimatesAsync](../../Focus.Infrastructure/Persistence/AnalyticsStore.cs#L29) |
| `db.Users.Where(x => x.Id == userId).ExecuteUpdateAsync(...)` | Один UPDATE для данного владельца. Согласие при повторном enable сохраняет прежнюю метку, disable пишет null. [SetConsentAsync](../../Focus.Infrastructure/Accounts/AccountStore.cs#L121) |

## Восемь миграций по порядку

| Миграция | Зачем она нужна |
|---|---|
| [20261018200509_InitialCreate](../../Focus.Infrastructure/Persistence/Migrations/20261018200509_InitialCreate.cs) | Создаёт Users, FocusSessions и SessionGoals с базовыми ключами и индексами. |
| [20261115233249_AddTelemetryAndResearchData](../../Focus.Infrastructure/Persistence/Migrations/20261115233249_AddTelemetryAndResearchData.cs) | Добавляет самооценку продуктивности, ActivityAggregates и FocusStateRecords с индексами по сессии и началу. |
| [20261122120202_AddAccountAuthentication](../../Focus.Infrastructure/Persistence/Migrations/20261122120202_AddAccountAuthentication.cs) | Добавляет AccountCredentials и AccountLogins, уникальность нормализованного адреса. |
| [20261122120453_AddSessionLifecycle](../../Focus.Infrastructure/Persistence/Migrations/20261122120453_AddSessionLifecycle.cs) | Добавляет SessionPauses, CHECK и единственную открытую паузу, индекс истории. |
| [20261122120945_AddTelemetryConsentAndIdempotency](../../Focus.Infrastructure/Persistence/Migrations/20261122120945_AddTelemetryConsentAndIdempotency.cs) | Добавляет дату согласия, ClientEventId, уникальность события, привязку оценки к агрегату того же сеанса. |
| [20261122121319_AddWorkProfilesAndPreferences](../../Focus.Infrastructure/Persistence/Migrations/20261122121319_AddWorkProfilesAndPreferences.cs) | Создаёт UserPreferences, WorkProfiles и ProcessRules. Привязывает профиль к сессии, сохраняет категорию в оценке. |
| [20261122123708_TrackLoginFamily](../../Focus.Infrastructure/Persistence/Migrations/20261122123708_TrackLoginFamily.cs) | Добавляет FamilyId и уникальный индекс пользователя и семьи. Refresh сохраняет семейство при смене ID. |
| [20261123161834_AddCameraObservation](../../Focus.Infrastructure/Persistence/Migrations/20261123161834_AddCameraObservation.cs) | Добавляет CameraConsentAt, VisionExperimental, колонку Vision JSONB и ограничение camera-only. |

Миграция — проверяемое изменение схемы с порядком и ID. `FocusDbContextModelSnapshot` — текущее описание для следующих миграций. История EF отвечает на вопрос, что уже применено. `Program` с аргументом `--migrate` строит минимальный host и вызывает `DatabaseMigration.ApplyAsync`. В обычном Render boot этой команды нет. В подготовленной схеме `focus_migrate` владеет объектами и применяет изменения, `focus_runtime` получает SELECT/INSERT/UPDATE/DELETE и чтение истории. Отдельный SQL проверяет отсутствие CREATE, ownership и привилегий администратора. У базы отдельный жизненный цикл, поэтому замена контейнера API сохраняет строки. По отчёту Render применены восемь миграций, в этой работе прямой запрос к live базе не выполнялся. [DatabaseMigration](../../Focus.Api/Hosting/DatabaseMigration.cs) · [bootstrap](../../deployment/bootstrap-managed.sql) · [grant](../../deployment/grant-managed-runtime.sql) · [check](../../deployment/check-managed-runtime.sql) · [облако](../submission/stage4-cloud.md)

## Аутентификация и авторизация

**Просто.** Аутентификация выясняет, кто отправил запрос. Авторизация решает, разрешено ли этому аккаунту прочитать конкретную сессию. Пароль проверяется при входе, выданный затем токен предъявляется в каждом обычном запросе.

**В коде.**

1. `AuthController.Register` получает DTO, `AccountService.RegisterAsync` нормализует email (trim + lowercase), проверяет имя и хеширует пароль. `AccountPassword` использует Identity `PasswordHasher<User>` с библиотечным форматом и солью. Хеш — односторонняя проверяемая производная, восстановление исходного пароля из БД приложению не требуется. Параметры алгоритма библиотечные, в проекте они отдельно не настроены. [AuthController](../../Focus.Api/Controllers/AuthController.cs#L25) · [AccountService](../../Focus.Application/Accounts/AccountService.cs#L12) · [AccountPassword](../../Focus.Infrastructure/Accounts/AccountPassword.cs#L7)
2. `LoginAsync` ищет normalized email, проверяет hash, создаёт случайный login ID. Для неизвестного email тоже выполняется проверка на dummy hash. Этот шаг уменьшает простой тайминговый сигнал. `AccountStore.CreateLoginAsync` сверяет ожидаемый хеш под блокировкой, чистит истёкшие записи и создаёт login с ExpiresAt. [AccountStore](../../Focus.Infrastructure/Accounts/AccountStore.cs#L74)
3. `SignIn(AccountAuthentication.Principal(...), Scheme)` передаёт Identity в ASP.NET Core `AddBearerToken`. У билета claims NameIdentifier, focus_login, focus_login_family. Библиотека упаковывает защищённые Data Protection tickets. Ответ имеет `accessToken`, `refreshToken`, `tokenType`, `expiresIn`. Access 15 минут, refresh 7 дней. Bearer описывает способ предъявления. Формат opaque требует серверного protector, в нём клиент не читает JWT header/payload. В PostgreSQL хранятся login ID и метаданные, строки access/refresh token в этой схеме не сохраняются. [AccountAuthentication](../../Focus.Api/Hosting/AccountAuthentication.cs#L32) · [AuthController.Login](../../Focus.Api/Controllers/AuthController.cs#L38)
4. `ValidateAccessAsync` извлекает Bearer, вызывает `BearerTokenProtector.Unprotect`, проверяет `ExpiresUtc`, два GUID из claims и `AccountStore.IsLoginActiveAsync`. `UseAuthentication` устанавливает `HttpContext.User`. Fallback policy требует аутентификацию для endpoints без явного исключения. `User.UserId()` читает ID из principal. `SessionStore.FindAsync` ищет пару owner/id. Знание чужого UUID не даёт доступ. В профилях, исследованиях и отчётах действует то же scoped явное ограничение. [ValidateAccessAsync](../../Focus.Api/Hosting/AccountAuthentication.cs#L76) · [SessionStore](../../Focus.Infrastructure/Persistence/SessionStore.cs#L25) · [ResearchStore](../../Focus.Infrastructure/Persistence/ResearchStore.cs#L20)
5. `Refresh` открывает другой protector, проверяет срок и заменяет login под блокировкой. Старые access и refresh теряют пригодность, family остаётся. `Logout` отзывает семью, `stopCamera=true` дополнительно отзывает разрешение камеры. `ChangePassword` при условии прежнего hash атомарно обновляет его и удаляет все logins пользователя. Удаление аккаунта после повторной проверки пароля каскадно удаляет его данные. [AuthController.Refresh/Logout](../../Focus.Api/Controllers/AuthController.cs#L45) · [AccountStore rotation](../../Focus.Infrastructure/Accounts/AccountStore.cs#L91) · [PrivacyController.DeleteAccount](../../Focus.Api/Controllers/PrivacyController.cs#L39)
6. `createTransport` в браузере держит токены в памяти, добавляет заголовок, координирует один refresh, проверяет поколение сессии, использует `credentials: 'omit'`. `AgentApi` хранит credentials в процессе и сериализует refresh семафором. Токен, попавший к третьей стороне, пригоден до истечения или отзыва. Перезагрузка браузера сбрасывает его оперативное состояние. [Web transport](../../Focus.Web/src/api/transport.ts) · [AgentApi](../../Focus.Agent/Sync/AgentApi.cs#L125)

### Пограничные запросы и защита

| Пример | Результат и причина |
|---|---|
| `GET /api/v1/sessions` без Authorization | 401, fallback policy и Problem Details без данных аккаунта. |
| `GET /api/v1/sessions/{uuid-другого-пользователя}` с корректным токеном | 404, фильтр владельца. Ответ не подтверждает наличие чужой записи. |
| `POST /api/v1/sessions` с `{"plannedDurationSeconds":0}` и bearer | 400, диапазон 1–86400. |
| `POST /api/v1/sessions/{id}/activity/batch` с валидным desktop-окном и выключенным consent | 403, проверка в `TelemetryService.PersistAsync`. |
| `POST /api/v1/auth/login` с верным форматом и неверным паролем | 401, безопасная общая причина. При превышении лимита 20 запросов за минуту на IP → 429 и Retry-After при доступности. |

[Ошибки](../../Focus.Api/Hosting/ApiErrorHandler.cs) · [Rate limiter, JSON, CORS](../../Focus.Api/Hosting/ApiHosting.cs#L19) · [Интеграционные проверки](../../Focus.Api.IntegrationTests/SessionWorkflowTests.cs#L20)

**Границы.** CORS разрешает явно заданные origins и заголовки, для Render React и API находятся на одном origin. Браузер посылает токен в заголовке, поэтому обычная cookie-CSRF модель здесь не используется, а XSS всё ещё опасен. Запрос проверки login добавляет чтение PostgreSQL на каждый защищённый вызов. Runtime роль имеет операции над таблицами приложения, изоляция аккаунтов обеспечивается запросами и FK, отдельного per-user PostgreSQL RLS в этой схеме не показано. Рейт-лимит локальный для процесса и по IP, за прокси несколько людей могут делить адрес. Подробные SQL ошибки и логирование параметров запрещены в настройке Npgsql. Секреты передаются в конфигурацию окружения и secret file. Для длительной эксплуатации нужна устойчивая ротация ключей, внутренний Render SSL Require шифрует трафик, внешняя админ-сессия требует VerifyFull. [ProductionTransport](../../Focus.Api/Hosting/ProductionTransport.cs) · [DependencyInjection.IsValid](../../Focus.Infrastructure/DependencyInjection.cs#L28) · [Render runbook](../deployment/render.md)
