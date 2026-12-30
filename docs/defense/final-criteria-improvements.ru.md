# Focus Assistant. Итоги технических доработок перед защитой

29 декабря 2026 года. Основа работы — [аудит](final-diploma-audit.ru.md), [264 пункта восьми критериев](final-diploma-criteria.ru.md) и [разбор Database](final-diploma-database.ru.md). Выбран Plan B. Исходные матрицы сохранены как исторический срез. Ниже приведены изменения статусов и доказательства.

## Результат

Все три замечания Front-end воспроизведены и проверены после исправления. В локальной PostgreSQL проверены миграции, SQL-объекты, права и маскирование. В OULAD добавлены журнал экспериментов, измерение задержки и оценка важности признаков. Валидация документации прошла для всех 45 операций и 289 полей. **224 теста прошли, один визуальный тест Unity пропущен.** Публичная версия, GitHub и production DB остались без изменений.

База исходников — `7957e0fcdd2edc48ee5fdf576e10e46c2031dc06`. Проверено рабочее дерево с ранее внесёнными изменениями Reading, сайтов, расширения и Desktop 0.4.1. По аудиту публичная версия использовала десять миграций, локальная начиналась с одиннадцати. Теперь локально двенадцать. В отчёте приведены только прежние оценки. Подтверждение новых баллов остаётся за преподавателями.

| Критерий | Прежняя оценка | Замечание | Изменение | Проверка | Осталось |
|---|---|---|---|---|---|
| Front-end | 9/10 | Завершение, цели, графики | Кеш из POST, точные подписи, прокрутка | 3 новых теста | Ручной показ |
| Adaptive UI | Нет данных | Длинные диапазоны | Минимальная ширина столбца | 45 замеров | Физические экраны и DPI |
| Database OLTP | 5,25/10 | SQL-объекты, masking, индексы | Миграция 12 и документация | PostgreSQL 17, 3 новых теста | Раздельное утверждение прав на реальном стенде |
| Machine Learning | 7/10, рекомендация | Tracking, latency, importance | Журнал, повторное использование, permutation | 4 обучения, 7 тестов | Сверка актуальных формулировок |
| Back-end | 9/10 со слов студента, ранее 7/10 | Публикация, CI/CD, кеш | Проверка готовности релиза и сохранение очереди | Release, 87,59% строк | Проверка CD на GitHub |
| CI/CD | Нет данных | Неполная автоматизация | Preflight, контроль SHA и схемы | actionlint, 5 сценариев | Реальный запуск с разрешением |
| Cloud | 8/10 | IaC, архитектура, CD, scaling, monitoring | Blueprint, проверка доступности и двух экземпляров | Схема, локальный отказ | CLI 401, внешний получатель уведомлений |
| API Documentation | Нет данных | Устаревший отчёт | Сверка схем и примеры | 45 операций, 289 полей | Сверка с текстом записки |

## Front-end и Adaptive UI

В [Detail](../../Focus.Web/src/features/sessions/Detail.tsx) после успешного `unwrap` ответ заполняет запись RTK Query через `updateQueryData`. [Слияние](../../Focus.Web/src/features/sessions/data.ts) защищает Completed от запоздалого Active. Ошибка чтения видна, сохранённые цели и оценки остаются. Try again и возврат фокуса позволяют повторить чтение. При отказе POST форма сохраняет ввод, показывает ошибку и разрешает повторное подтверждение.

[Completion](../../Focus.Web/src/features/sessions/Completion.tsx) и [Desktop](../../Focus.Desktop/CompletionWindow.xaml.cs) показывают Keep current outcome для сохранённого результата и Leave pending для ожидающей цели. Пустой выбор исключает цель из goalOutcomes. Браузерный тест проверяет пустой список, Completed, Partially completed и Pending после сохранения.

[График](../../Focus.Web/src/ui/charts.tsx) выделяет минимум 1,25 rem на день. [CSS](../../Focus.Web/src/styles/features.css) ограничивает прокрутку областью графика. Подписи и раскрываемая таблица доступны отдельно. В Chromium проверены Light, Dark, Ocean, Forest и Sand. Ширина первого видимого столбца в пикселях для Light.

| Дни | 375 | 768 | 1440 |
|---|---:|---:|---:|
| 7 | 36,28 | 48 | 48 |
| 30 | 14,08 | 11,30 | 24,61 |
| 90 до | 0 | 0 | 1,58 |
| 90 после | 14 | 10,66 | 10,39 |

Все 45 измерений подтвердили ширину от 10,39 px, наличие подписей и title, отсутствие переполнения страницы. Для 90 дней проверена прокрутка до конца. [До](audit-evidence-2026-12-29/Light-90-375.png) · [После](improvement-evidence/Light-90-375.png) · [Dark 768](improvement-evidence/Dark-90-768.png) · [Исходные измерения](audit-evidence-2026-12-29/charts.json) · [Новые измерения](improvement-evidence/charts-after.json).

**Показ.** Запустить `npm run test:e2e:completion` из Focus.Web. В [тесте](../../Focus.Web/e2e/completion.spec.ts) сервер действительно сохраняет результат. Playwright возвращает 503 на последующий GET, проверяет единственный POST, отсутствие Finish и успешное повторное чтение. Отдельно имитированы 500 и 403 на POST и 404 на GET. Первый общий прогон вызвал 429 в двух старых тестах из-за 20 запросов авторизации в минуту. Новый набор вынесен в самостоятельный запуск с отдельным API и добавлен в CI. Повторный запуск прошёл.

## Database

[Миграция 12](../../Focus.Infrastructure/Persistence/Migrations/20261229191538_AddReportingSafeguards.cs) добавляет SQL-объекты вне EF-модели. [ERD и 3NF](../database/oltp-verification.md) · [Словарь](../database/oltp-data-dictionary.md) · [DDL](../database/oltp-schema.sql) · [Права и объекты](../database/reporting.md).

- **Индексы.** В public 11 прикладных таблиц и история EF, 81 столбец, 28 ограничений, 30 индексов. В focus_reporting одна таблица и два индекса. В pg_catalog 124 системных индекса. Запрос преподавателя для подсчёта 122 неизвестен. [Перечень всех 32 индексов](../database/indexes.md) содержит SQL выборки, ключи по порядку, ограничения, источники, стоимость записи и запросы.
- **Планы.** На 100 синтетических владельцах проверены 15 000 сессий, 105 000 окон и 90 000 оценок. [Девять планов](improvement-evidence/plans.txt) показывают поиск по PK, выборки по владельцу, профилю и интервалу, агрегации и сортировки. Кандидат по выражению устранил сортировку истории, но один замер недостаточен для оценки нагрузки записи. Пробный индекс откатан. Постоянные индексы сохранены.
- **View и masking.** masked_session_summary выводит дневные агрегаты завершённых сессий и частично скрытый email. security_barrier и сопоставление session_user с owner_access ограничивают выдачу одним владельцем. Без назначения результат пуст. Идентификаторы и исходные строки исключены. Это ограниченное представление для уполномоченного чтения. Оно не даёт гарантии анонимности. Приложение сохраняет существующий экспорт.
- **Функция.** overlap_seconds принимает четыре timestamptz, возвращает numeric. STRICT возвращает NULL для отсутствующих границ, IMMUTABLE отражает чистое вычисление. Для непересекающихся интервалов результат нулевой. View использует вычисление для учёта пауз.
- **Процедура.** audit_session проверяет старые связи по UUID владельца и сессии, выдаёт счётчик несовпадений через INOUT bigint, для недоступной записи возвращает P0002. CALL обозначает отдельную административную проверку без изменения строк. Для вычислений в SELECT используется функция.
- **Триггеры.** validate_estimate_span перед INSERT и изменением ссылки или интервала FocusStateRecords блокирует связанную запись для проверки владельца интервала, границ и вида источника. protect_estimated_span перед UPDATE ActivityAggregates защищает уже оценённый интервал и тип источника. Межтабличное равенство нельзя обеспечить одним CHECK. Ошибка отменяет запись. Старые NULL-ссылки допустимы. Удаление проверено через существующие FK.
- **Роли.** [Bootstrap](../../deployment/bootstrap-managed.sql) подготавливает схему для focus_migrate. [Отдельный grant](../../deployment/grant-report-reader.sql) для группы focus_report_reader требует явной авторизации. У focus_runtime нет USAGE на схему отчётов. Проверены запреты SELECT на Users и owner_access, разрешён SELECT на view. Сопоставление логина выполняется администратором. Права PUBLIC отозваны. Перед выдачей проверить наследуемые права и исключить общие логины.

**Показ.** На отдельном локальном кластере выполнить [инструкцию](../database/oltp-verification.md#reproduce-without-personal-data) для focus_test_task20_ddl. После схемы и [генератора](../database/oltp-seed.sql) запустить [демо](../database/oltp-demo.sql) и [планы](../database/oltp-plans.sql). Получено o***@***, 150 сессий, 270 000 секунд, два ожидаемых отказа 42501. Временная роль откатывается. [Три интеграционных теста](../../Focus.Api.IntegrationTests/ReportingDatabaseTests.cs) проверяют обновление, Down, повторное применение, сохранение строк, NULL, изоляцию, ошибки и rollback. Идемпотентный SQL выполнен дважды с разделением ролей. [Проверка runtime](../../deployment/check-managed-runtime.sql) прошла. Down удаляет вспомогательные объекты и привязки, поэтому доступ нужно согласовать заново.

## ML

[Эксперимент](../ml/stage4-ml-report.md) · [Матрица](../submission/stage4-machine-learning.md) · [История запусков](../ml/evidence/). Университетский портал ML недоступен для текущей проверки. Использована сохранённая матрица. OULAD прогнозирует исход курса по первым 14 дням. Focus Engine и рекомендации продолжают работать по правилам.

[Журнал](../../Focus.ML/experiment.py) сохраняет отдельные каталоги с ID, временем UTC, Git-основой и хешами исходников, хешем датасета, конфигурацией, seeds, разделением, окружением, метриками и артефактами. История проверяет контрольные суммы. Четыре запуска, включая два после добавления опционального `--audit`, воспроизвели исходную модель и метрики. Команда аудита пишет в stderr только схемы и факт принятия или отклонения. Сохранены ограничения по калибровке, смещениям и применимости.

Группы по студенту разделены, 19 548 / 4 178 / 4 164 записей. Logistic выбран по validation macro F1 0,619617. Test macro F1 0,596164 совпадает с исходным 0,5962 после округления. Проверены все 4 164 вероятности. [Результат запуска](../ml/evidence/6a0a1014ee274b1b8c20c4a9ce905637.json).

[Benchmark](../../Focus.ML/benchmark.py) · [Сырые данные](../ml/evidence/latency.json) · [График](../ml/evidence/latency.png). Windows 11, Ryzen 7 5800H, Python 3.12.9. Один вход, 30 прогревов, 1000 пар с чередованием порядка. Первое чтение 137 мкс, первый прогноз 23,1 мкс. Повторные запросы используют загруженную модель. Выход совпал в каждой паре.

| Путь | Медиана, мкс | p95, мкс | SD, мкс |
|---|---:|---:|---:|
| Загрузка | 111,0 | 126,41 | 8,34 |
| Загрузка и прогноз | 125,6 | 151,63 | 12,82 |
| Повторное использование | 5,4 | 6,61 | 1,27 |
| Новый CLI, 20 процессов | 58 581,90 | 61 587,28 | 1 316,81 |

Ускорение медианы в 23,3 раза относится к повторным вызовам внутри процесса. Одноразовый CLI по-прежнему включает запуск Python и чтение файла. Замер проведён без инструмента покрытия.

[Permutation Importance](../ml/evidence/importance.json) · [График](../ml/evidence/importance.png). Только validation, 30 перестановок, seed 20261203. Среднее падение macro F1 и SD.

| Признак | Падение | SD |
|---|---:|---:|
| total_clicks | 0,06999 | 0,00765 |
| active_days | 0,02599 | 0,00432 |
| second_week_clicks | 0,01453 | 0,00376 |
| distinct_sites | 0,00602 | 0,00247 |
| last_day_gap | −0,00075 | 0,00087 |

Число кликов имеет наибольший вклад в этот прогноз. Связанные признаки могут замещать друг друга, а небольшое отрицательное значение близко к нулю. Причинные выводы из перестановок недопустимы.

**Показ.** В окружении с закреплёнными зависимостями выполнить `python -B Focus.ML/experiment.py artifacts/stage4/oulad.zip`, затем запустить без архива для просмотра истории. `python -B Focus.ML/benchmark.py --output artifacts/ml-runs/latency.json` создаёт новую серию. Подробные команды построения графиков приведены в отчёте ML. Исходные наборы и рабочие каталоги хранятся локально.

## Backend, Cloud и CD

[Схема CI/CD](../submission/stage4-cicd.md) · [Render](../deployment/render.md) · [Blueprint](../../render.yaml) · [Workflow](../../.github/workflows/deploy-render.yml). Сохранены единый API, Caddy, внешний PostgreSQL, HTTPS и существующий кеш. Blueprint описывает Docker, Free Frankfurt, отключённый автодеплой, readiness и ссылки на секреты. Схема Render прошла валидацию. CLI 2.40.0 вернул 401. Синхронизация не выполнялась.

**Показ CD.** После отдельного разрешения на размещение workflow в GitHub запустить с main, полным SHA, deploy=false и schema_ready=false. Preflight без production secrets проверяет историю main, Dockerfile и успешные push-проверки Backend, Frontend, Vision для указанного SHA. Локально с имитацией gh проверены успех, провал, отсутствие CI, неверный SHA и отказ без подтверждения схемы. Для production нужны проверка совместимости и отката, настройки reviewers, переменные и секрет production-render, оба флага true и отдельное разрешение. Workflow сверяет хост и ID, ждёт LIVE, проверяет SHA, live, ready и выполняет smoke. Миграции выполняются отдельно. Исторический деплой через Render API не подтверждает запуск нового CD.

**Показ monitoring и scaling.** [Проверка](../../scripts/check-service-health.py) измеряет ответы live и ready, опционально сверяет SHA, возвращает 1 при отказе. [Два процесса](../../scripts/check-local-replicas.py) с общей тестовой БД и ключами приняли токен первого экземпляра на втором. После остановки первого получены два ALERT, второй остался доступен. Продолжение работы подтверждено локально. Для реального оповещения нужен внешний запуск по расписанию и получатель. OTLP опционален. Кеш и ограничения запросов локальны для процесса. Согласованность кеша при масштабировании, нагрузка, ротация ключей и autoscaling требуют отдельной проверки.

## Контракты и совместимость

[OpenAPI](../api/openapi.json) и [ContractNotes](../../Focus.Api/Hosting/ContractNotes.json) уже содержали website и screenGazeMs в ActivityInput и ActivityResponse. Расхождение возникло из-за устаревшей [таблицы](../api/operation-coverage.md). Обновлены таблица, [changelog](../api/changelog.md) и [примеры](../api/integration-tutorial.md) для POST activity/batch и GET activity. Контракты не менялись ради проверки. Проверены схема, генерация TypeScript и интеграционные тесты.

[Agent](../../Focus.Agent/Sync/OfflineSync.cs) сохраняет неподтверждённые записи с новыми полями при 400 и 422. Если отказал пакет, подтверждённые одиночные записи удаляются из очереди, остальные новые записи остаются до повторной попытки. [Три сценария](../../Focus.Backend.Tests/AgentSyncTests.cs) проверяют перечитывание с диска и отправку после восстановления совместимости. Действуют прежние пределы хранения, 24 часа, согласие и отмена сессии. Ошибки валидации этих полей также могут привести к повторным попыткам. Необходимо проверять журналы при повторяющихся отказах.

Локальная сборка `artifacts/improvements-1798571511252/desktop/Focus.Desktop.exe` содержит Agent, Browser, Vision и проверенную по SHA-256 модель YuNet. Это сборка для совместимой локальной API. [Хеши и порядок релиза](../desktop/distribution.md). Перед распространением нужны миграции 11 и 12, совместимые Web/API, проверка старых клиентов, актуальный Unity Player и тест чистой установки. Публичный клиент 0.4.0 остаётся исходной версией по аудиту.

## Проверки

| Набор | Команда | Итог |
|---|---|---|
| .NET | dotnet build с Release и warnaserror для трёх тестовых проектов, dotnet format с verify-no-changes | Успех |
| Backend и Agent | dotnet test Focus.Backend.Tests с XPlat Code Coverage и docs/testing/business-logic.runsettings | 107 |
| API и PostgreSQL | dotnet vstest Focus.Api.IntegrationTests.dll | 21, один пропуск AvatarVisualTests |
| Desktop | dotnet vstest Focus.Desktop.Tests.dll | 27 |
| Web | npm run build, typecheck, lint, format:check, api:check, test | 33 |
| Playwright | npm run test:e2e и варианты agent, zoom, qa, completion | 6 + 2 + 1 + 3 + 3 |
| Browser | node --test Focus.Browser/tests/worker.test.mjs | 3 |
| Vision | python -B -m unittest discover -s Focus.Vision -p test_vision.py | 11 |
| ML | python -B -m unittest discover -s Focus.ML -v | 7 |
| API | python -B -m openapi_spec_validator docs/api/openapi.json и python -B scripts/check-api-documentation.py | 45 операций, 289 полей |
| Инфраструктура | actionlint 1.7.12, bash -n, jsonschema, локальная проверка preflight | Успех, удалённая проверка Render не авторизована |

Общее число выросло с 212 до 224 за счёт 3 тестов Agent, 3 PostgreSQL, 3 Playwright и 3 ML. После исправления изоляции тестов ошибок в итоговых наборах нет. Release coverage по scripts/check-coverage.py составляет 1115/1273 строк, 87,59%, и 80,16% ветвей. Порог 80% CI пройден. [ML coverage](../ml/evidence/coverage.txt) 85% относится к совместному запуску тестов и эксперимента, CLI-подпроцессы не трассировались.

## Изменения по матрицам

- F-M20, F-M24, F-M28, A-M03. Проверены регрессии графиков, ошибки и завершение. Остальные состояния, физический DPI, полный аудит контраста и touch targets требуют отдельной проверки. Клиентский журнал F-M22 не подтверждён.
- DB-M01, DB-M06, DB-M12, DB-M16–18, DB-A01–06. Обновлены словарь и правила, проверены SQL и роли на локальном стенде. Права реальной базы требуют отдельного подтверждения.
- ML-M14, ML-A04, ML-A06, ML-A07, ML-A09–10. Добавлены приватный журнал, измерения и графики. Для A09 отдельно уточнить допустимость совместного покрытия. Полный поиск гиперпараметров и автоматическая доставка моделей остаются открытыми.
- D-M09, D-M10, D-M18, D-A03–05. Актуализированы описания и сценарии. D-M16 требует сверки с запиской.
- CI-M01, CI-M04–05, CI-M18–19, C-A04–07. Обновлены схема, перечень артефактов и проверки. Реальный CD, защита веток, настройки секретов, мониторинг и права требуют проверки в аккаунтах. Публичный ключ расширения следует отличать от секрета при повторном сканировании.
- Дополнительные микросервисы, брокеры, canary, другой IaC-стек и платное масштабирование не входят в выбранный объём. Срок PostgreSQL Render — **DEFERRED BY STUDENT**.

Перед защитой вручную проверить физическую камеру, Windows DPI, трей, Unity и чистую установку. Для защиты подготовить локальный стенд, сверить версии, показать тесты и графики, ограниченную роль и журнал OULAD. Docker Engine недоступен, поэтому сборка контейнера не подтверждена. Текущий Unity Editor и подходящий Player недоступны. Опубликованных изменений нет.

## Матрица замечаний преподавателей

| Критерий | Исходное замечание | До доработок | Изменение | Статус | Доказательства и тесты | Ограничение или показ |
|---|---|---|---|---|---|---|
| Front-end | Update the session screen from the successful completion response. If the follow-up request fails, the screen should still show the session as completed and no longer offer to finish it. | PARTIAL | Ответ POST обновляет RTK Query | RESOLVED AND VERIFIED | Detail.tsx, completion.spec.ts, 503 и отказ POST | Показать Completed и отсутствие второго POST |
| Front-end | Make the goal option match what will be saved. If an existing outcome will be kept, label the option “Keep current outcome” rather than “Leave pending.” | PARTIAL | Подписи зависят от результата | RESOLVED AND VERIFIED | Completion.tsx, CompletionWindow.xaml.cs, проверка payload и 27 Desktop тестов | Вручную сверить Desktop, показать три цели в Web |
| Front-end | Keep the daily Analytics charts readable on mobile for longer date ranges. For example, let the chart scroll horizontally without shrinking the bars to zero. | PARTIAL | Область графика прокручивается | RESOLVED AND VERIFIED | charts.tsx, features.css, 45 измерений | Открыть 90 дней на 375 px |
| Back-end | -1 for no publicly accessible deployed resource. | VERIFIED | Публичный ресурс подтверждён аудитом | ALREADY RESOLVED BEFORE IMPLEMENTATION | Исходный аудит, HTTPS и ready | Сверить версию перед защитой |
| Back-end | -1 for only partial CI/CD automation. | PARTIAL | Preflight, проверка схемы и smoke | REQUIRES PRODUCTION VERIFICATION | deploy-render.yml, actionlint, пять локальных сценариев | Сначала показать dry-run, затем отдельно согласовать релиз |
| Back-end | -1 for no asynchronous communication between services / caching / centralized alerting. | VERIFIED для кеша | Кеш уже существовал, добавлена проверка доступности | PARTIALLY RESOLVED | AvatarPreferenceCache, check-service-health.py, отказ локального экземпляра | Оповещения требуют получателя. Очереди между сервисами не добавлены |
| Cloud | Area for improvement: more complex architecture based on best practices, IaC, CD, scaling, monitoring. | PARTIAL | Blueprint, CD, два экземпляра и проверки отказа | PARTIALLY RESOLVED | render.yaml, check-local-replicas.py, JSON Schema | Показать локальный отказ. Проверить права CLI и действующий мониторинг |
| ML | no experiment tracking | MISSING | Локальные записи с хешами | RESOLVED AND VERIFIED | experiment.py, четыре run.json и проверка истории | Сравнить метрики и файлы двух запусков |
| ML | no before/after inference-latency benchmarks | MISSING | Повторное использование модели | RESOLVED AND VERIFIED | benchmark.py, latency.json, тест совпадения прогнозов | Сравнить медианы и p95 отдельно от CLI |
| ML | no SHAP/permutation feature-importance analysis | MISSING | Перестановки на validation | RESOLVED AND VERIFIED | experiment.py, importance.json и тест воспроизводимости | Показать график и ограничения |
| Database | The database has no triggers, functions, procedures, views or masking, and most of its 122 indexes are not justified in the documentation. | PARTIAL | Миграция 12, маскирование и каталог | RESOLVED AND VERIFIED | ReportingDatabaseTests.cs, oltp-demo.sql, 42501 и EXPLAIN | Показать локальные права. Формула подсчёта 122 неизвестна |

Статус RESOLVED AND VERIFIED относится к указанному локальному сценарию. Реальные Windows-устройства и Unity — REQUIRES MANUAL VERIFICATION. CD требует отдельной проверки production.

## Изменённые файлы

Список получен сравнением контрольных сумм с состоянием до работы. Ранее изменённые пользователем файлы учитываются только при дополнительных правках.

- `.github/workflows` — `deploy-render.yml`, `frontend-ci.yml`
- `Focus.Agent/Sync` — `OfflineSync.cs`
- `Focus.Api.IntegrationTests` — `ReportingDatabaseTests.cs`
- `Focus.Backend.Tests` — `AgentSyncTests.cs`
- `Focus.Desktop` — `CompletionWindow.xaml.cs`
- `Focus.Infrastructure/Persistence/Migrations` — `20261229191538_AddReportingSafeguards.Designer.cs`, `20261229191538_AddReportingSafeguards.cs`
- `Focus.ML` — `benchmark.py`, `experiment.py`, `infer.py`, `plot_evidence.py`, `requirements-plots.txt`, `test_model.py`, `train.py`
- `Focus.Web/e2e` — `completion.spec.ts`
- `Focus.Web` — `package.json`, `playwright.completion.config.ts`, `playwright.config.ts`
- `Focus.Web/src/features/sessions` — `Completion.tsx`, `Detail.tsx`, `data.ts`
- `Focus.Web/src/styles` — `features.css`
- `Focus.Web/src/ui` — `charts.tsx`
- `deployment` — `bootstrap-managed.sql`, `grant-report-reader.sql`
- `docs/api` — `changelog.md`, `integration-tutorial.md`, `operation-coverage.md`
- `docs/database` — `indexes.md`, `oltp-data-dictionary.md`, `oltp-demo.sql`, `oltp-plans.sql`, `oltp-schema.sql`, `oltp-seed.sql`, `oltp-verification.md`, `reporting.md`
- `docs/defense` — `README.md`, `final-criteria-improvements.ru.md`
- `docs/defense/improvement-evidence` — `Dark-90-768.png`, `Light-30-375.png`, `Light-7-375.png`, `Light-90-375.png`, `charts-after.json`, `plans.txt`
- `docs/deployment` — `render.md`
- `docs/desktop` — `distribution.md`
- `docs/ml/evidence` — `5867e10e15e2427cb7bab5488b50f5d9.json`, `5d633d6ad3cb4b30a5c7490730851373.json`, `6a0a1014ee274b1b8c20c4a9ce905637.json`, `75885d82835e487fb1d748592a3861bc.json`, `coverage.txt`, `importance.json`, `importance.png`, `latency.json`, `latency.png`
- `docs/ml` — `stage4-ml-report.md`
- `docs/submission` — `stage4-cicd.md`, `stage4-machine-learning.md`
- `.` — `render.yaml`
- `scripts` — `check-local-replicas.py`, `check-service-health.py`
