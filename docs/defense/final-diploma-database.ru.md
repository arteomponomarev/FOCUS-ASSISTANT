# Database OLTP — аудит PostgreSQL и план повышения оценки

29.12.2026 · [Сводка](final-diploma-audit.ru.md) · [Матрицы](final-diploma-criteria.ru.md)

**Оценка преподавателя 5,25/10.** Самый быстрый шаг — представить воспроизводимый разбор индексов с границами схемы. Затем дать исследовательской роли ограниченное представление с агрегатами. Все предложения ниже требуют согласования до реализации.

## Что измерено

В отдельном PostgreSQL 17 на loopback применены 11 миграций локального дерева через `Focus.Api.dll --migrate`. Выборка каталога в транзакции READ ONLY. Две базы одного временного кластера использованы для проверки приложения и синтетического набора. Production закрыт для внешних соединений. Запрос через Render MCP отклонён из-за пустого IP allowlist. Права и состав облачного каталога по этой проверке неизвестны.

| Объект | Локальный результат |
|---|---|
| Таблицы | 11 прикладных и служебная __EFMigrationsHistory. 81 столбец. |
| Ограничения | 12 PK, 12 FK, 2 UNIQUE, 2 CHECK. 12 связей, включая составные. |
| Индексы | 30 B-tree в public, из них 21 уникальный, включая 14 под PK/UNIQUE и 7 самостоятельных уникальных. Всего 154, из них 124 в pg_catalog. |
| Представления и код | В public по 0 views, materialized views, функций, процедур и пользовательских триггеров. Системные FK-триггеры исключены. |
| Роли | 16 в тестовом кластере, одна с LOGIN для тестов. Роли приложения проверяются отдельно. |

Число 122 из отзыва близко к числу системных индексов, но исходный запрос эксперта неизвестен. Покажите обе выборки. В базе с иной версией и расширениями числа могут отличаться. Уточните, что 30 включает индекс истории миграций, а 29 относятся к прикладным таблицам.

```sql
BEGIN READ ONLY;
SELECT schemaname, count(*) FROM pg_indexes GROUP BY 1;
SELECT contype, count(*) FROM pg_constraint WHERE connamespace='public'::regnamespace GROUP BY 1;
SELECT s.relname,s.indexrelname,pg_get_indexdef(s.indexrelid),s.idx_scan,c.contype
FROM pg_stat_user_indexes s LEFT JOIN pg_constraint c
 ON c.conindid=s.indexrelid AND c.contype IN ('p','u','x')
WHERE s.schemaname='public' ORDER BY 1,2;
SELECT count(*),max("MigrationId") FROM public."__EFMigrationsHistory";
COMMIT;
```

[Снимок EF](../../Focus.Infrastructure/Persistence/Migrations/FocusDbContextModelSnapshot.cs) · [DDL и словарь на 10 миграций](../database/oltp-verification.md) · [Новая миграция](../../Focus.Infrastructure/Persistence/Migrations/20261229124558_AddWebsiteAndReading.cs)

## Структура и целостность

Цепочка миграций по порядку — InitialCreate, AddTelemetryAndResearchData, AddAccountAuthentication, AddSessionLifecycle, AddTelemetryConsentAndIdempotency, AddWorkProfilesAndPreferences, TrackLoginFamily, AddCameraObservation, AddAccountAppearance, AddSessionTitle, AddWebsiteAndReading. Последняя добавляет два nullable-поля Website и ScreenGazeMs. Старые строки сохраняют null. В main 10 миграций, локально 11. Словарь, DDL, записка и ERD требуют привязки к выбранному релизу.

- Users владеет AccountCredentials, UserPreferences, WorkProfiles и FocusSessions. AccountCredentials владеет AccountLogins. WorkProfiles владеет ProcessRules. Сессия содержит цели, паузы, наблюдения и оценки. Составной FK (UserId, WorkProfileId) запрещает чужой профиль и ограничивает удаление используемого профиля. Остальные FK в каталоге каскадные. Составная ссылка оценки на наблюдение защищает принадлежность одной сессии.
- 1NF. Цели и правила вынесены в строки. Vision — типизированный объект JSONB с фиксированным назначением. Это исключение из строго реляционного разложения. Проверка БД отделяет камеру от счётчиков ввода. Проверки полей, времени и согласия выполняет TelemetryService. Новый CHECK для Website и ScreenGazeMs отсутствует.
- 2NF. У ProcessRules категория зависит от пары профиль и имя. Один процесс может иметь разные категории в разных профилях. В остальных прикладных сущностях основной идентификатор одиночный.
- 3NF. Настройки и учётные данные отделены от сессий. NormalizedEmail повторяет нормализованное значение Users.Email для поиска. Проверить согласованность при смене адреса. Состояние хранит интервал, категорию и версию правила для воспроизведения истории. Составной FK гарантирует связь, но не равенство границ интервалов. Не объявлять строгую нормализацию всех полей без оговорок.
- Пауза имеет CHECK порядка времени и частичный уникальный индекс для единственной незакрытой паузы. Уникальность пары с ClientEventId блокирует повтор события при заполненном ID. Nullable-значения не дают универсального ключа для старых строк. Пересечение интервалов проверяет сервер под блокировкой сессии.
- [SessionStore](../../Focus.Infrastructure/Persistence/SessionStore.cs) блокирует владельца FOR SHARE, затем сессию FOR UPDATE, сохраняет изменения транзакционно. [ReleaseVerificationTests](../../Focus.Api.IntegrationTests/ReleaseVerificationTests.cs) проверяют чужие ссылки, повторы и паузы. [SessionWorkflowTests](../../Focus.Api.IntegrationTests/SessionWorkflowTests.cs) проверяют обновление старой базы. [ResearchWorkflowTests](../../Focus.Api.IntegrationTests/ResearchWorkflowTests.cs) проверяют атомарность, доступ, повтор и домены. В аудите прошли все 18 невизуальных API-тестов.

## Все индексы

Источник — миграции EF. PK и AK создаются под ограничения PostgreSQL, IX — отдельные миграционные индексы, включая индексы FK, создаваемые по соглашению EF. Счётчик — снимок малой тестовой базы до синтетической нагрузки. Ноль означает отсутствие наблюдённого сканирования, а не доказательство бесполезности. Все индексы увеличивают стоимость записи и объём хранения. Уникальные дополнительно проверяют конфликты. Особенно важна цена на двух таблицах телеметрии.

| Таблица | Индекс | Колонки в порядке ключа | Тип / уникальность | Сканирования | Назначение и решение |
|---|---|---|---|---:|---|
| AccountCredentials | `IX_AccountCredentials_NormalizedEmail` | (NormalizedEmail) | IX, уникальный | 1 | Поиск логина по нормализованному адресу. Сохранить уникальность. |
| AccountCredentials | `PK_AccountCredentials` | (UserId) | PK, уникальный | 2 | PK и FK владельца. Сохранить. |
| AccountLogins | `IX_AccountLogins_UserId_ExpiresAt` | (UserId, ExpiresAt) | IX, обычный | 1 | Очистка истёкших логинов по владельцу. Сохранить. |
| AccountLogins | `IX_AccountLogins_UserId_FamilyId` | (UserId, FamilyId) | IX, уникальный | 0 | Семейство при ротации и отзыве. Сохранить ограничение. |
| AccountLogins | `PK_AccountLogins` | (Id) | PK, уникальный | 8 | Поиск проверяемого логина. Сохранить. |
| ActivityAggregates | `AK_ActivityAggregates_FocusSessionId_Id` | (FocusSessionId, Id) | AK, уникальный | 0 | Цель составного FK оценки. Сохранить. |
| ActivityAggregates | `IX_ActivityAggregates_FocusSessionId_ClientEventId` | (FocusSessionId, ClientEventId) | IX, уникальный | 2 | Защита от повторной доставки. По префиксу читаются агрегаты. Сохранить. |
| ActivityAggregates | `IX_ActivityAggregates_FocusSessionId_StartedAt` | (FocusSessionId, StartedAt) | IX, обычный | 0 | Временные диапазоны аналитики. Использован в плане. Сохранить. |
| ActivityAggregates | `PK_ActivityAggregates` | (Id) | PK, уникальный | 0 | Идентификация наблюдения. Сохранить. |
| FocusSessions | `IX_FocusSessions_StartedAt` | (StartedAt) | IX, обычный | 0 | Глобальная дата без владельца. Проверить выгоду для запросов без фильтра аккаунта. |
| FocusSessions | `IX_FocusSessions_UserId` | (UserId) | IX, обычный | 0 | Префикс владельца перекрывается двумя составными индексами. Кандидат на замер. |
| FocusSessions | `IX_FocusSessions_UserId_CreatedAt` | (UserId, CreatedAt) | IX, обычный | 0 | Сортировка по CreatedAt отдельно. Сравнить с выражением COALESCE для истории. |
| FocusSessions | `IX_FocusSessions_UserId_WorkProfileId` | (UserId, WorkProfileId) | IX, обычный | 20 | Профиль и владелец, FK. Поддерживает выборку истории. Сохранить. |
| FocusSessions | `PK_FocusSessions` | (Id) | PK, уникальный | 2 | Сессия по Id, фильтр владельца, блокировка. Сохранить. |
| FocusStateRecords | `IX_FocusStateRecords_ActivityAggregateId` | (ActivityAggregateId) | IX, уникальный | 0 | Одна оценка на наблюдение. Сохранить. |
| FocusStateRecords | `IX_FocusStateRecords_FocusSessionId_ActivityAggregateId` | (FocusSessionId, ActivityAggregateId) | IX, уникальный | 2 | Составной FK. Уникальность перекрывается одиночным ключом для заполненных ID. Проверить необходимость перед изменением модели. |
| FocusStateRecords | `IX_FocusStateRecords_FocusSessionId_StartedAt` | (FocusSessionId, StartedAt) | IX, обычный | 0 | Хронология оценок и поиск последней. Сохранить. |
| FocusStateRecords | `PK_FocusStateRecords` | (Id) | PK, уникальный | 0 | Идентификатор оценки. Сохранить. |
| ProcessRules | `PK_ProcessRules` | (WorkProfileId, ProcessName) | PK, уникальный | 0 | Правила профиля, включая ключ site:. Сохранить. |
| SessionGoals | `IX_SessionGoals_FocusSessionId` | (FocusSessionId) | IX, обычный | 4 | Цели сессии, FK и каскад. Использован. Сохранить. |
| SessionGoals | `PK_SessionGoals` | (Id) | PK, уникальный | 1 | Операции с отдельной целью. Сохранить. |
| SessionPauses | `IX_SessionPauses_FocusSessionId` | (FocusSessionId) WHERE (EndedAt IS NULL) | IX, уникальный | 0 | Одна открытая пауза. Сохранить. |
| SessionPauses | `IX_SessionPauses_FocusSessionId_StartedAt` | (FocusSessionId, StartedAt) | IX, обычный | 4 | История пауз и FK. Сохранить. |
| SessionPauses | `PK_SessionPauses` | (Id) | PK, уникальный | 0 | Идентификатор паузы. Сохранить. |
| UserPreferences | `PK_UserPreferences` | (UserId) | PK, уникальный | 1 | Настройки владельца, PK и FK. Сохранить. |
| Users | `IX_Users_Email` | (Email) | IX, уникальный | 0 | Уникальный исходный адрес. Сравнить с нормализованным ключом, сохранить защиту. |
| Users | `PK_Users` | (Id) | PK, уникальный | 6 | Аккаунт и блокировка владельца. Сохранить. |
| WorkProfiles | `AK_WorkProfiles_UserId_Id` | (UserId, Id) | AK, уникальный | 0 | Цель составного FK профиля. Сохранить. |
| WorkProfiles | `PK_WorkProfiles` | (Id) | PK, уникальный | 0 | Профиль по Id. Сохранить. |
| __EFMigrationsHistory | `PK___EFMigrationsHistory` | (MigrationId) | PK, уникальный | 0 | Версии EF. Сохранить. |

## Планы и стоимость

[Набор](../database/oltp-seed.sql) содержит 100 аккаунтов, 15 000 сессий, 15 000 целей, 105 000 наблюдений и 90 000 оценок. Запущены первые пять SELECT из [oltp-plans.sql](../database/oltp-plans.sql) с EXPLAIN ANALYZE BUFFERS. Первый запуск дошёл до экспериментального DDL, который заблокировала транзакция READ ONLY. Повтор ограничен SELECT. Ещё три запроса выполнены отдельно. Это единичные измерения SQL, без HTTP и без вывода о p95.

| Запрос | Результат |
|---|---|
| История владельца, дата, LIMIT 25 | 0,149 мс. Bitmap по UserId, WorkProfileId, фильтр и сортировка COALESCE(StartedAt, CreatedAt), Id. |
| Цели | 0,049 мс. PK сессии и FK целей. |
| Страница телеметрии | 0,130 мс. Префикс индекса ClientEventId и сортировка StartedAt, Id. |
| Vision | 0,048 мс. Тот же префикс и фильтр Vision IS NOT NULL. |
| Аналитика владельца по датам | 1,244 мс. Индекс владельца и 150 обращений по FocusSessionId, StartedAt. |
| Сессия по Id и владельцу | 0,094 мс. PK и проверка владельца. |
| Сессии профиля | Составной индекс UserId, WorkProfileId. Синтетический профиль отсутствует, проверен только путь доступа. |
| Группировка процесса и сайта | 3,022 мс. 6 строк, фильтр по сессии, сортировка и GroupAggregate. Синтетический набор без доменов. |

Историческое сравнение кандидата индекса по выражению в документации даёт 0,202 → 0,056 мс на другом прогоне. Это небольшой абсолютный эффект. Нет точных дублей ключей с одинаковыми условиями. Перед изменением проверить более крупный набор, разные размеры аккаунтов, p50/p95 и стоимость вставки. Локальный счётчик после перезапуска не отражает нагрузку до перезапуска.

[AnalyticsStore](../../Focus.Infrastructure/Persistence/AnalyticsStore.cs) читает окна по владельцу, датам, профилю и выбранным сессиям. [SessionInsightsEngine](../../Focus.Application/Research/SessionInsightsEngine.cs) строит сравнения в памяти. Рекомендации вычисляются по данным сессий, отдельной таблицы истории рекомендаций нет. Индекс по сайту пока не нужен для показанного пути. Риск роста — чтение длинной истории и повторные запросы при переключении фильтров. Сначала измерить число строк и память на 100, 1 000 и 10 000 сессий одного владельца.

## Роли и конфиденциальность

Проверка преподавателя подтвердила разделение логинов. [Скрипт выдачи](../../deployment/grant-managed-runtime.sql) ограничивает runtime чтением истории EF и DML по таблицам мигратора. [Проверка](../../deployment/check-managed-runtime.sql) контролирует отсутствие CREATE, владения, членства в миграторе, повышенных прав и записи в историю. Предыдущий эксперимент с ролями покрывал 8 миграций. Свежий прогон использовал отдельного тестового владельца. Перед релизом выполнить read-only проверку фактических grants и владельцев через разрешённый внутренний канал. Не менять внешний allowlist в рамках аудита.

[AccountPassword](../../Focus.Infrastructure/Accounts/AccountPassword.cs) использует Identity PasswordHasher. Хеш защищает пароль. TLS защищает транспорт. DPAPI защищает локальные данные Windows. Контроль доступа ограничивает строки по владельцу на уровне приложения. Эти механизмы не маскируют адреса на уровне БД. [Экспорт](../database/oltp-demo-export.sql) агрегирует синтетическую выборку без прямых идентификаторов. Псевдоним оставляет возможность связать записи, а анонимность требует оценки повторной идентификации. Для реального исследования нужны согласие и утверждённые границы выдачи. Шифрование дисков и актуальный режим TLS production отдельно не подтверждены.

## План улучшения Database

Оценки трудозатрат ориентировочные, без обещания баллов. Все варианты сначала проверить в отдельной БД. В локальной матрице DB-A04 допускает функцию **или** процедуру. Обязательность обоих объектов не установлена.

| Порядок | Связь с отзывом и критериями | Реализация и демонстрация | Время / риск |
|---|---|---|---|
| 1 | DB-M01/06/18, DB-A01/02/08. Индексы и версии | Обновить docs/database/oltp-schema.sql, oltp-data-dictionary.md, oltp-verification.md и ERD для выбранной версии. Приложить таблицу выше, планы, запросы каталога, проверку прав. SQL-объекты и API без изменений. | 2–4 ч, низкий |
| 2 | DB-A05/06, DB-M16. Views и masking | В отдельной миграции создать представление агрегатов по неделе и типу результата, подавить малые группы, исключить email, UUID, названия сайтов и свободный текст. Выдавать SELECT только исследовательской роли. Для поддержки при необходимости отдельная проекция с маской email. Проверить доступ к базовым таблицам, малые выборки и повторную идентификацию. Показать запросы под разными ролями. | 5–8 ч, средний |
| 3 | DB-A04. Функции | Версионированная SQL-функция для вычисления длительности пересечения двух интервалов в отчёте. IMMUTABLE, STRICT, SECURITY INVOKER, границы в UTC. Проверить нулевой, частичный, полный и пустой интервал, сопоставить с AnalyticsService. Использовать в представлении только при совпадении семантики. | 2–4 ч, низкий |
| 4 | DB-A03, DB-M10/20. Триггеры | BEFORE INSERT OR UPDATE на ActivityAggregates для проверки взаимоисключения новых полей и Vision, допустимой длины наблюдения. Сначала сравнить с обычным CHECK, который проще для одной строки. Если нужен именно триггер, обосновать межтабличную проверку соответствия границ FocusStateRecords наблюдению при наличии ссылки. Проверить старые строки, пакет, rollback и нагрузку EF. | 4–7 ч, средний |
| 5 | DB-A04. Процедуры | Только при согласованной политике хранения. CALL для пакетной очистки истёкших логинов с ограничением размера, без внутреннего COMMIT, с отдельной ролью обслуживания. Сейчас AccountStore уже очищает истёкшие записи при входе. Нужен замер роста. Проверить гонку ротации и откат. | 4–6 ч, средний |
| 6 | DB-A08. Запросы | Сравнить историю с индексом выражения и без него на отдельной копии. Миграция только при повторяемом улучшении, проверка записи, места и отката. На защите показать план и причину решения. | 3–5 ч, средний |

Для пунктов 2–5 добавить миграции Up/Down в Focus.Infrastructure/Persistence/Migrations, явные grants в deployment, интеграционные проверки в Focus.Api.IntegrationTests и инструкции в docs/database. Для функций и процедур квалифицировать имена схем, ограничить EXECUTE, убрать PUBLIC и проверить search_path. Если понадобится SECURITY DEFINER, выделить владельца без superuser, закрепить доверенные схемы и pg_temp последним, запретить произвольный SQL. Учитывать, что обычное представление может читать таблицы с правами владельца. Проверять утечки при объединении выборок. Отдельно проверить чистую установку, переход с 10 миграций, старые записи, откат на копии, роль runtime и восстановление резервной копии.
