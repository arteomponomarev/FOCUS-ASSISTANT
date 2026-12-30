# 64 вопроса эксперта по backend с ответами

[Карта пособия](README.md) · [Шпаргалка на 25 вопросов](backend-defense-cheatsheet.ru.md)

Потренируй ответ до просмотра подсказки. В конце каждого ответа назови файл и покажи один участок, который его подтверждает.

## Начальные вопросы

### 1. Какую задачу выполняет backend?

Он ведёт учёт аккаунтов, сессий, целей, разрешений и истории. Windows Agent отправляет агрегаты активности, сервер проверяет их и вычисляет оценку по объяснимым правилам. React и Avatar получают данные через HTTP и локальный Agent соответственно. [Карта API](backend-request-flows.ru.md)

### 2. Что даёт ASP.NET Core?

Он запускает HTTP host, находит нужный метод контроллера и преобразует JSON в тип C#. Аппарат работы с ошибками и DI подключается в Program. Один и тот же серверный проект можно собирать в Windows и Linux. [Program](../../Focus.Api/Program.cs)

### 3. Что такое Kestrel?

Это HTTP-сервер ASP.NET Core. В контейнере он слушает loopback :8080. Снаружи запрос принимает Render, затем Caddy передаёт API-трафик Kestrel. [Render Dockerfile](../../deployment/render.Dockerfile) · [Caddyfile](../../deployment/Caddyfile.render)

### 4. Где находятся слои?

Контроллеры в Focus.Api, сценарии в Focus.Application, модели и правила сессии в Focus.Domain. Focus.Infrastructure связывает EF и PostgreSQL. Focus.Engine применяет правила к сигналам, поэтому его можно тестировать без запуска сервера. [Архитектура](backend-complete-study-guide.ru.md)

### 5. Какую работу делает контроллер?

Например, Create принимает CreateSessionRequest и передаёт длительность, цели и ID владельца в SessionService. После успеха проектирует SessionResponse и возвращает 201 с Location. Разрешённые переходы решает FocusSession. [SessionsController.Create](../../Focus.Api/Controllers/SessionsController.cs#L23)

### 6. Что такое middleware?

Компонент, который выполняет работу вокруг обработки HTTP. Middleware приложения ставит request ID, умеет перехватить исключение, проверить транспорт, origin, лимит и credentials. Порядок существенен, потому что последующим компонентам нужны результаты предыдущих. [Program](../../Focus.Api/Program.cs#L38)

### 7. Что означает DI?

Зависимость приходит в конструктор, а живущую за интерфейсом реализацию выбирает контейнер. SessionService получает ISessionStore и TimeProvider. В unit-тесте можно передать контролируемое хранилище и часы. [SessionService](../../Focus.Application/Sessions/SessionService.cs#L11) · [ApplicationTests](../../Focus.Backend.Tests/ApplicationTests.cs)

### 8. Что такое lifetime?

Это длительность жизни объекта в контейнере. DbContext и хранилища scoped, обычно один экземпляр на HTTP-запрос. Кеш и чистый классификатор singleton, поскольку их переиспользуют разные запросы. Transient создаётся при каждом resolve, явных прикладных transient в основном составе нет. [API DI](../../Focus.Api/Program.cs#L26) · [Infrastructure DI](../../Focus.Infrastructure/DependencyInjection.cs#L15)

### 9. Зачем DTO?

CreateSessionRequest описывает форму запроса независимого клиента. SessionResponse содержит историю, вычисленные длительности и статистику целей. Такой контракт позволяет менять модель хранения и не отдавать лишние поля. [DTO](../../Focus.Api/Controllers/SessionsController.cs#L132)

### 10. Что такое REST ресурс?

В проекте FocusSession имеет адрес с ID. GET читает, POST создаёт или запускает доменную команду, PATCH обновляет часть свойств, DELETE удаляет цель. Для start и pause используются явные resource actions. [Контракт](../api/openapi.json)

### 11. Почему PostgreSQL?

Сессии и цели связаны внешними ключами, дубликаты ограничены индексами, а бизнес-изменения нужно фиксировать целиком. PostgreSQL даёт долговечность и транзакции. API-контейнер и база разворачиваются отдельно, поэтому смена контейнера сохраняет историю. [Модель](backend-database-and-security.ru.md) · [Deployment evidence](../submission/stage4-cloud.md)

### 12. Что такое DbContext?

Это контекст EF Core с набором сущностей и их change tracking. В FocusDbContext есть DbSet для основных моделей и настройки из assembly. EF переводит часть LINQ в SQL и сохраняет отслеживаемые изменения при SaveChangesAsync. [FocusDbContext](../../Focus.Infrastructure/Persistence/FocusDbContext.cs#L6)

### 13. Что означают PK и FK?

PK однозначно узнаёт строку, например FocusSessions.Id. FK у цели проверяет, что её FocusSessionId существует. Составной FK у профиля дополнительно защищает совпадение UserId. [Граф связей](backend-database-and-security.ru.md)

### 14. Что означает async?

HTTP обработчик может ждать SQL без блокировки потока на всё время ожидания. При этом логическая последовательность `await SaveChangesAsync` и затем `await CommitAsync` сохраняется. Отдельная очередь на сервере из-за async сама по себе не появляется. [SessionStore.UpdateAsync](../../Focus.Infrastructure/Persistence/SessionStore.cs#L44)

### 15. Что показывает Swagger?

Dev UI показывает маршруты, DTO, ошибки и позволяет вызвать API с тестовым bearer. Runtime OpenAPI строится ASP.NET и сравнивается с сохранённым JSON. В спецификации 42 операции прикладного API. [DevelopmentOpenApiUi](../../Focus.Api/Hosting/DevelopmentOpenApiUi.cs) · [ContractTests](../../Focus.Api.IntegrationTests/ContractTests.cs#L16)

### 16. Что такое тестируемая бизнес-логика?

Это правила, влияющие на результаты пользователя, например когда можно завершить сессию или как трактуется idle. Я могу подготовить модель и фиксированное время, проверить результат маленьким тестом. Для SQL и HTTP затем нужны дополнительные тесты. [SessionTests](../../Focus.Backend.Tests/SessionTests.cs) · [FocusClassifierTests](../../Focus.Backend.Tests/FocusClassifierTests.cs)

## Средний уровень

### 17. Что происходит при регистрации?

Register получает email, password и имя. AccountService приводит email к нижнему регистру и передаёт хеш в AccountStore, где создаются Users и AccountCredentials. Дубликат адреса защищён уникальными индексами и получает 409. [AccountService.RegisterAsync](../../Focus.Application/Accounts/AccountService.cs#L12) · [AccountStore.RegisterAsync](../../Focus.Infrastructure/Accounts/AccountStore.cs#L19)

### 18. Как работает login?

Сервис находит credential по нормализованному email и проверяет пароль через Identity PasswordHasher. Записывает активный login, затем контроллер отдаёт SignIn. Провайдер bearer выпускает 15-минутный access и 7-дневный refresh. [Login](../../Focus.Api/Controllers/AuthController.cs#L38) · [AddAccounts](../../Focus.Api/Hosting/AccountAuthentication.cs#L32)

### 19. Где хранится пароль?

Исходный пароль нужен на момент проверки или создания hash. В AccountCredentials хранится PasswordHash в формате библиотеки Identity и нормализованный email. Профиль API не содержит hash или пароль. [AccountPassword](../../Focus.Infrastructure/Accounts/AccountPassword.cs) · [Profile](../../Focus.Application/Accounts/AccountService.cs#L6)

### 20. Как защищён GET чужой сессии?

Server auth извлекает UserId из защищённого ticket. SessionStore ищет одновременно по ID ресурса и владельцу. Чужой UUID даёт 404, так же как отсутствующий. [UserId](../../Focus.Api/Hosting/AccountAuthentication.cs#L70) · [SessionStore.FindAsync](../../Focus.Infrastructure/Persistence/SessionStore.cs#L25)

### 21. Как refresh отзывает прошлый токен?

Refresh раскрывает ticket своим protector и сверяет срок. RotateLoginAsync под блокировкой удаляет прежний login, создаёт replacement с тем же FamilyId. Старая строка отсутствует, поэтому access ticket к ней тоже не проходит проверку. [Refresh](../../Focus.Api/Controllers/AuthController.cs#L45) · [RotateLoginAsync](../../Focus.Infrastructure/Accounts/AccountStore.cs#L91)

### 22. Что делает logout?

Он удаляет login family текущего клиента. Опция stopCamera дополнительно отзывает разрешение камеры у аккаунта. Смена пароля — отдельная команда, которая удаляет все logins пользователя. [Logout](../../Focus.Api/Controllers/AuthController.cs#L61) · [ChangePasswordAsync](../../Focus.Infrastructure/Accounts/AccountStore.cs#L61)

### 23. Как устроена сессия?

Сначала она Planned, потом Active. Active и Paused могут чередоваться, обе допускают Complete. Cancel доступен из редактируемых состояний, повтор завершения или отмены отклоняется. [FocusSession](../../Focus.Domain/Entities/FocusSession.cs#L45)

### 24. Как считаются длительности?

Elapsed — пересечение жизни начатой сессии с выбранным диапазоном. Paused — сумма пересечений пауз с ним. Active = Elapsed − Paused, поэтому при 25 мин и 10 мин паузы получается 15. [GetDurations](../../Focus.Domain/Entities/FocusSession.cs#L125) · [Тест](../../Focus.Backend.Tests/SessionTests.cs#L11)

### 25. Когда можно править цели?

В Planned можно добавлять, переименовывать и удалять. В Active или Paused можно выставить Completed, PartiallyCompleted или NotCompleted. Completion принимает outcomes и может сохранить их вместе с завершением. [Домен целей](../../Focus.Domain/Entities/FocusSession.cs#L94) · [CompleteAsync](../../Focus.Application/Sessions/SessionService.cs#L54)

### 26. Что сохраняется при completion?

SessionService проверяет два рейтинга 1–5, reflection до 1000 и уникальность IDs целей. FocusSession закрывает паузу, ставит EndedAt, сохраняет самооценки и status. Подтверждение происходит после commit одной транзакции. [Complete](../../Focus.Domain/Entities/FocusSession.cs#L66) · [SessionStore.UpdateAsync](../../Focus.Infrastructure/Persistence/SessionStore.cs#L44)

### 27. Что собирает Agent?

Он отслеживает агрегированные счётчики клавиатуры, мыши, переключений, idle и идентификатор активного процесса. Callback и DTO передают наблюдения, содержание ввода и заголовки не входят в пакет. Сбор привязан к своей сессии и согласию. [Hooks](../../Focus.Agent/Hooks/GlobalInputHook.cs#L168) · [DTO](../../Focus.Api/Controllers/ResearchController.cs#L105)

### 28. Что делать с поздним окном?

После completion Agent может отправить подтверждённый хвост. Сервер требует действующее согласие, окончание не позже EndedAt, корректные границы и возраст не более 24 часов для нового окна. Синтетический тест проверяет 15+5 секунд даже после восстановления очереди. [TelemetryService](../../Focus.Application/Research/TelemetryService.cs#L58) · [AgentPipelineTests](../../Focus.Api.IntegrationTests/AgentPipelineTests.cs#L13)

### 29. Как избежать дубликатов?

Agent повторно использует ClientEventId. Сервис сравнивает содержимое известной записи, новый дубль не создаёт, подмена даёт 409. Пара session/client ID уникальна в PostgreSQL, а соревнование запросов упорядочено блокировкой сессии. [TelemetryService.PersistAsync](../../Focus.Application/Research/TelemetryService.cs#L33) · [Индекс](../../Focus.Infrastructure/Persistence/Configurations/ActivityAggregateConfiguration.cs#L22)

### 30. Как получить Focused?

Категория Allowed, есть ввод, до двух переключений в минуту, idle до 25%, ни одна приоритетная ветка не сработала. Например, 60 секунд, 10 клавиатурных событий, 2 переключения и 15 idle дают Focused. При третьем переключении пример меняется на Neutral. [Classifier](../../Focus.Engine/FocusClassifier.cs#L39) · [Тест](../../Focus.Backend.Tests/FocusClassifierTests.cs#L8)

### 31. Откуда берётся аналитика?

AnalyticsStore читает только данные владельца, выбирает диапазон и нужные поля. AnalyticsService строит корзины локального календаря и обрезает пересечения интервалов. Итоги разделяют сессии, активность и оценки. [AnalyticsStore](../../Focus.Infrastructure/Persistence/AnalyticsStore.cs) · [AnalyticsService](../../Focus.Application/Research/AnalyticsService.cs#L10)

### 32. Что означают 400, 401, 403, 404, 409 и 422?

400 отражает формат или валидацию, 401 — недействительные credentials, 403 — отсутствие разрешения на операцию. 404 скрывает в том числе чужой ресурс, 409 сообщает о конфликте состояния или ключа, 422 — например о времени окна, не укладывающемся в сессию. Код и traceId пригодны для диагностики клиента. [ApiErrorHandler](../../Focus.Api/Hosting/ApiErrorHandler.cs) · [TelemetryService](../../Focus.Application/Research/TelemetryService.cs#L33)

## Продвинутые вопросы

### 33. Как предотвращаете гонку двух команд?

Изменение сессии берёт блокировку владельца FOR SHARE, затем сессии FOR UPDATE. Вторая команда дождётся транзакции и проверит уже новое состояние. Например, второй pause получит 409, а уникальность открытой паузы страхуется БД. [SessionStore.UpdateAsync](../../Focus.Infrastructure/Persistence/SessionStore.cs#L44) · [SessionPauseConfiguration](../../Focus.Infrastructure/Persistence/Configurations/SessionPauseConfiguration.cs)

### 34. Почему SaveChanges и commit разные шаги?

SaveChanges переносит изменения отслеживаемых объектов в SQL. При явной транзакции commit закрепляет все её SQL шаги как итог. При исключении до commit транзакция не фиксируется. [SessionStore.UpdateAsync](../../Focus.Infrastructure/Persistence/SessionStore.cs#L44)

### 35. Что делает AsNoTracking?

При чтении EF не запоминает каждую сущность для последующего UPDATE. Это экономит работу на отчётах и списках. В транзакционной мутации, наоборот, загружаю отслеживаемую сессию с деталями. [SessionStore](../../Focus.Infrastructure/Persistence/SessionStore.cs#L25) · [AnalyticsStore](../../Focus.Infrastructure/Persistence/AnalyticsStore.cs)

### 36. Как защищён SQL с FOR UPDATE?

В коде используется EF API параметризованной интерполяции, values не склеиваются в текст SQL. UUID владельца отдельно проходит проверку identity. Используются SQL-операторы для блокировок, которых в таком виде нет в обычном LINQ. [SessionStore](../../Focus.Infrastructure/Persistence/SessionStore.cs#L44) · [LockCredentialAsync](../../Focus.Infrastructure/Accounts/AccountStore.cs#L152)

### 37. Что такое idempotency в этом проекте?

Вторая доставка идентичного события не изменяет состояние БД. HTTP body ответа сообщает другой счётчик duplicates, это ожидаемо. Для lifecycle повторы имеют собственную семантику и могут дать 409. [TelemetryService](../../Focus.Application/Research/TelemetryService.cs#L33) · [Start](../../Focus.Domain/Entities/FocusSession.cs#L45)

### 38. Почему пакет записывается целиком?

TelemetryService добавляет строки к тому же scoped DbContext внутри SessionStore.UpdateAsync. Невалидный новый элемент приводит к исключению до общей фиксации. Тест с негодным вторым окном подтверждает отсутствие первого окна после отказа. [ResearchWorkflowTests](../../Focus.Api.IntegrationTests/ResearchWorkflowTests.cs#L78) · [ResearchStore.Add](../../Focus.Infrastructure/Persistence/ResearchStore.cs#L62)

### 39. Каков порог Absent?

Baseline проверяет минимум 120 с, idle не меньше 98%, никакого ввода и переключений. Ровно 120 с без ввода и idle 118 проходит. Обычные 15-секундные окна агента дают Idle при такой тишине, если дополнительно не сработал эксперимент камеры. [Classifier](../../Focus.Engine/FocusClassifier.cs#L39) · [CaptureBuffer](../../Focus.Agent/Sync/CaptureBuffer.cs#L18)

### 40. Чем Distracted отличается от Idle?

Idle имеет более высокий приоритет и требует 75% idle. Distracted требует категории Distracting, ≥6 switches/min и idle <50%. Много быстрых переключений в разрешённом или нейтральном приложении само по себе не даёт Distracted. [Classifier](../../Focus.Engine/FocusClassifier.cs#L43)

### 41. Почему камера может уточнить только Idle?

Эксперимент использует согласованные признаки тишины и длительного отсутствия детекции. Для Idle нужно ≥80% overlap, камера ≥12 секунд, ≥12 валидных отсчётов, ≥90% not detected, ноль по трём счётчикам. Результат Absent выражает предположение, а baseline в БД остаётся прежним. [EvaluateWithVision](../../Focus.Engine/FocusClassifier.cs#L15) · [Current](../../Focus.Api/Controllers/ResearchController.cs#L63)

### 42. Почему head pose не определяет Focused?

Ориентация головы не равна вниманию: монитор может стоять сбоку, а лицо плохо определяться. Vision хранит грубые длительности, текущий эксперимент сравнивает устойчивую недетекцию и тишину. Изменение Focused по ориентации или присутствию не предусмотрено. [VisionResearch](../../Focus.Application/Research/VisionResearch.cs#L33) · [EvaluateWithVision](../../Focus.Engine/FocusClassifier.cs#L15)

### 43. Как Agent переживает сеть?

У него ограниченный локальный outbox, стабильные IDs и backoff при временных ошибках. Без актуального разрешения новые отсчёты не подтверждаются. Возобновление синхронизации отправляет допустимые старые окна, а связанный клиент может не иметь свежей оценки. [SessionAgent](../../Focus.Agent/Sync/SessionAgent.cs#L17) · [OfflineSync](../../Focus.Agent/Sync/OfflineSync.cs#L9)

### 44. Что именно кешируется?

Только AvatarSettings для account GUID: видимость, интенсивность и выбор avatar ID. MemoryCache singleton держит до 512 записей с абсолютным TTL 10 секунд. Чтение при miss идёт через SettingsService, данные переживают истечение кеша в PostgreSQL. [Кеш](../../Focus.Api/Hosting/AvatarPreferenceCache.cs#L7)

### 45. Как избежать гонки hit и PUT?

Чтение и запись одного account GUID ждут один stripe semaphore. PUT после попытки записи удаляет старую запись в finally, включая отмену после commit. Следующий GET загрузит значение из БД. [AvatarPreferenceCache.WriteAsync](../../Focus.Api/Hosting/AvatarPreferenceCache.cs#L34)

### 46. Можно ли получить чужой кеш или обойти auth?

Ключ берётся из claims после проверки bearer и login. Полный Guid однозначно отделяет данные даже при коллизии stripe. Интеграционный тест различает A, B и анонима. [SettingsController.GetAvatar](../../Focus.Api/Controllers/SettingsController.cs#L29) · [Cache tests](../../Focus.Api.IntegrationTests/AvatarPreferenceCacheTests.cs#L15)

### 47. Как устроены безопасные логи?

JSON console пишет структуру и scope TraceId, API добавляет X-Request-Id. При неожиданном исключении handler пишет тип и отдаёт безопасный 500. Логирование Npgsql параметров запрещено, OTLP при включении чистит личные теги. [Program](../../Focus.Api/Program.cs#L18) · [ApiObservability](../../Focus.Api/Hosting/ApiObservability.cs)

### 48. Какими тестами доказать изоляцию и ограничения?

SessionWorkflowTests делает операции с двумя реальными тестовыми аккаунтами. ReleaseVerificationTests пытается обойти HTTP прямыми SQL вставками и проверяет FK, NOT NULL, unique и CHECK. Такой набор покрывает разные уровни защиты. [Ownership](../../Focus.Api.IntegrationTests/SessionWorkflowTests.cs#L107) · [Constraints](../../Focus.Api.IntegrationTests/ReleaseVerificationTests.cs#L57)

## Критические вопросы эксперта

### 49. Почему здесь монолит?

Есть один HTTP backend с разделением ответственности в коде. Сессии, цели и телеметрия часто меняются согласованно, единая транзакционная БД упрощает это. Издержки сетевых микросервисов сейчас превышают подтверждённую пользу. [Слои](backend-complete-study-guide.ru.md) · [UpdateAsync](../../Focus.Infrastructure/Persistence/SessionStore.cs#L44)

### 50. Почему выбран opaque token, а не JWT?

Встроенный AddBearerToken выдаёт защищённый ticket через Data Protection. Один backend может раскрывать ticket, затем проверять существование login для раннего отзыва. JWT помог бы распространить проверку между сервисами, но архитектуре всё равно пришлось бы решить отзыв и хранение ключей. [AccountAuthentication](../../Focus.Api/Hosting/AccountAuthentication.cs)

### 51. Что у вас с отзывом и компрометацией токена?

Проверка активного login работает пока запрос ещё проходит middleware. Refresh, logout и смена пароля удаляют соответствующие записи. Уже авторизованный параллельный запрос может быть в обработке, поэтому я говорю о следующих проверках credentials, а для ingestion есть дополнительная транзакционная проверка согласия. [ValidateAccessAsync](../../Focus.Api/Hosting/AccountAuthentication.cs#L76) · [AuthStore](../../Focus.Infrastructure/Accounts/AccountStore.cs#L91)

### 52. Почему не Redis и какие пределы у кеша?

На одном инстансе локальный bounded cache снижает повторные чтения Avatar без нового сервиса. В нескольких процессах будет отдельный TTL каждого, а invalidation локальный. Для общего кеша и согласованной инвалидации решение можно пересмотреть при реальной необходимости. [AvatarPreferenceCache](../../Focus.Api/Hosting/AvatarPreferenceCache.cs)

### 53. Как доказать test coverage?

Есть инструментальный Cobertura отчёт Coverlet с фильтром Domain/Application/Engine. Существующий счётчик показал 724/828 строк и 78,17% ветвей. Я дополнительно показываю assertions про границы и гонку, процент касается арифметики исполнения. [Runsettings](../testing/business-logic.runsettings) · [Coverage script](../../scripts/check-coverage.py) · [Результаты](backend-testing-and-deployment.ru.md)

### 54. Что именно доказал PostgreSQL интеграционный тест?

HTTP host подключается к изолированному локальному PostgreSQL и накатывает реальные migrations. Тесты проверяют owner, успешную историю и откат невалидного пакета. Работа под высокими нагрузками и бесперебойность облака требуют отдельного наблюдения. [PostgresApi](../../Focus.Api.IntegrationTests/PostgresApi.cs) · [ResearchWorkflowTests](../../Focus.Api.IntegrationTests/ResearchWorkflowTests.cs)

### 55. Сколько таблиц и почему JSONB?

Модель имеет 11 прикладных таблиц, у EF есть отдельная история миграций. Vision — ограниченный агрегат из шести чисел, который принадлежит одному окну. Владение, session relation и idempotency остаются реляционными ключами, JSON schema и CHECK ограничивают допустимые данные. [Схема](backend-database-and-security.ru.md) · [ActivityAggregateConfiguration](../../Focus.Infrastructure/Persistence/Configurations/ActivityAggregateConfiguration.cs)

### 56. Зачем две роли PostgreSQL?

Мигратор владеет объектами и применяет DDL. Runtime имеет нужные CRUD grants, чтение истории и не является владельцем схемы. Если скомпрометировать runtime, scope ущерба всё ещё включает доступные прикладные данные, поэтому секрет защищён и сеть ограничена. [Grant runtime](../../deployment/grant-managed-runtime.sql) · [Проверка](../../deployment/check-managed-runtime.sql)

### 57. Что случится, если Render или БД недоступны?

Free web service может заснуть, запуск занимает время. Liveness отвечает за host, readiness проверяет connect и миграции, а Agent временно повторяет разрешённые ранее накопленные окна. Для защиты держу локальный вариант и зафиксированное production evidence. [Health](../../Focus.Api/Hosting/DatabaseHealthCheck.cs) · [Render runbook](../deployment/render.md)

### 58. Почему первый deploy упал?

Образ собрался, но entrypoint ещё до запуска приложений потребовал runtime connection и непустой Secret File. После установки этих элементов и проверки БД контейнер поднялся. Readiness и release endpoint затем показали пригодность и нужную версию. [Entrypoint](../../deployment/start-render.sh) · [Cloud evidence](../submission/stage4-cloud.md)

### 59. Почему Free Render допустим для защиты?

Он даёт реальный HTTPS и отдельный managed PostgreSQL, позволяя показать сценарий извне. Работающий app и DB подтверждены smoke и persistence после замены. Cold start, срок жизни Free DB и отсутствие managed backups ограничивают эксплуатацию. [Render runbook](../deployment/render.md) · [Cloud Plan](../submission/stage4-cloud.md)

### 60. Что уже выполнено в CI/CD?

На exact-SHA есть успешные backend/PG, frontend, Vision и ML проверки. Production LIVE получен через Render API, а отдельный reviewed workflow умеет проверять CI, дождаться LIVE и запустить smoke. На момент проверки было 0 runs GitHub CD, в раннем отчёте указан недостающий ключ. [Stage4 CI/CD](../submission/stage4-cicd.md) · [Workflow](../../.github/workflows/deploy-render.yml)

### 61. Как бы вы масштабировали backend?

Сначала измерил бы SQL и p95, прежде всего запросы с фильтрами владельца и отчёты. При масштабировании HTTP нужны общий key-ring, решение для rate limit и согласованность кеша. PostgreSQL pool и блокировки надо проверить под реальным параллелизмом, чтобы рост числа реплик не исчерпал соединения. [AnalyticsStore](../../Focus.Infrastructure/Persistence/AnalyticsStore.cs) · [Authentication](../../Focus.Api/Hosting/AccountAuthentication.cs) · [Cache](../../Focus.Api/Hosting/AvatarPreferenceCache.cs)

### 62. Как показать отсутствие утечки между аккаунтами?

В коде показываю origin UserId из claims, owner-предикат при выборке сессии, owner scope при чтении телеметрии и composite FK профилактики чужого профиля. Затем показываю тест, где B получает 404 на ID A. Для кеша отдельно проверены два account keys. [SessionStore](../../Focus.Infrastructure/Persistence/SessionStore.cs#L25) · [ResearchWorkflowTests](../../Focus.Api.IntegrationTests/ResearchWorkflowTests.cs#L14) · [Cache test](../../Focus.Api.IntegrationTests/AvatarPreferenceCacheTests.cs#L15)

### 63. Почему Engine нельзя называть моделью внимания?

Он применяет фиксированные пороги к наблюдаемым косвенным сигналам. YuNet локально детектирует лицо, а offline OULAD обучается на другом целевом событии и не получает данные браузерной сессии. На защите я называю результаты оценками состояния с известными ограничениями. [Rules](../../Focus.Engine/FocusClassifier.cs) · [Vision](../../Focus.Vision/vision.py) · [OULAD report](../submission/stage4-machine-learning.md)

### 64. Что осталось и как отвечать на оценку 7/10?

Показываю реально работающий публичный deploy и тестируемый Avatar cache как изменения по двум замечаниям. Exact-SHA CI работает, выполнение production CD через GitHub ещё не подтверждено. Free ресурсы ограничены, результаты физической камеры и долговременной эксплуатации нужно подтверждать отдельно, оценку пересматривает эксперт. [Отчёт улучшений](../submission/backend-expert-feedback-remediation.md)
