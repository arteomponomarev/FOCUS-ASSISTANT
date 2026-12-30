# Матрицы требований — Focus Assistant

[Отчёт](final-diploma-audit.ru.md) · [Database](final-diploma-database.ru.md)

Срез на 29.12.2026. Список восьми технических направлений совпадает в [руководстве](../../README.md), [аудите](../audit/diploma-full-evaluation.md) и приложении 5 [записки](../letter/Focus-Assistant-Explanatory-Note.pdf). Business Analysis рассмотрен отдельно. Подписанный список и актуальная редакция полной рубрики недоступны. [Страница ML](https://fictional-parakeet-5v5zgoe.pages.github.io/04-technical-requirements/04g-specialized/machine-learning/) и её родительская страница возвращают форму входа GitHub. Дословно перенесены **локальные** формулировки из [матрицы Task 17](../audit/requirements-traceability.md). В ней Advanced соответствует рабочей группе Maximum. Это сопоставление для подготовки, без утверждения об официальной эквивалентности, весах и обязательности альтернатив.

В каждой таблице приведены проверка и оставшаяся работа. Для общей группы источники и команды названы перед таблицей. Номера исходных требований сохранены. Время в часах — порядок величины, пересекающиеся задачи не складывать. Влияние означает риск для минимума или возможность расширить доказательства. Риск — вероятность регрессии при вмешательстве. Для закрытых пунктов достаточно сохранить доказательство без изменения продукта.

## Back-end

[Program](../../Focus.Api/Program.cs), [DI](../../Focus.Infrastructure/DependencyInjection.cs), [SessionStore](../../Focus.Infrastructure/Persistence/SessionStore.cs), [API](../../Focus.Api/Controllers/SessionsController.cs), [Auth](../../Focus.Api/Hosting/AccountAuthentication.cs), [AccountPassword](../../Focus.Infrastructure/Accounts/AccountPassword.cs), [ApiErrorHandler](../../Focus.Api/Hosting/ApiErrorHandler.cs), [ApiObservability](../../Focus.Api/Hosting/ApiObservability.cs). Проверка Release, 104 модульных и 18 интеграционных тестов. [Backend CI](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/52148731839).

| ID | Уровень | Формулировка из проекта | Статус | Проверка, пробел и действие | Часы | Влияние | Риск |
|---|---|---|---|---|---|---|---|
| B-M01 | Minimum | Modern supported backend framework, such as ASP.NET Core | VERIFIED | ASP.NET Core 10, сборка Release | — | подтверждение | — |
| B-M02 | Minimum | Real persistent database for application state | VERIFIED | Реальная PostgreSQL, повторное чтение сессии | — | подтверждение | — |
| B-M03 | Minimum | ORM, such as Entity Framework Core | VERIFIED | EF Core, Npgsql и 11 миграций | — | подтверждение | — |
| B-M04 | Minimum | Layered architecture separating API/presentation, business logic and persistence | VERIFIED | Контроллеры вызывают Application, хранилища реализованы в Infrastructure | — | подтверждение | — |
| B-M05 | Minimum | SOLID principles demonstrated in actual code | PARTIAL | DI, ISessionStore и TimeProvider проверены, для SOLID показать границы и контрпримеры | 2–5 | минимум | средний |
| B-M06 | Minimum | Clear API description | VERIFIED | OpenAPI, ContractTests и клиент | — | подтверждение | — |
| B-M07 | Minimum | Centralized error handling | VERIFIED | Problem Details, ошибочные запросы ReleaseVerificationTests | — | подтверждение | — |
| B-M08 | Minimum | Structured application logging | VERIFIED | JSON и traceId в реальном журнале API | — | подтверждение | — |
| B-M09 | Minimum | Production deployment accessible to external users | VERIFIED | HTTPS, ready и внешний 401 | — | подтверждение | — |
| B-M10 | Minimum | At least 70% business-logic unit test coverage | VERIFIED | 87,59% строк в Domain, Application, Engine | — | подтверждение | — |
| B-M11 | Minimum | No required paid-only or non-reproducible libraries | VERIFIED | Locked restore на Windows и CI | — | подтверждение | — |
| B-M12 | Minimum | Dependency vulnerability auditing | VERIFIED | NuGet audit gate успешен на main | — | подтверждение | — |
| B-M13 | Minimum | Git repository and visible development history | VERIFIED | Публичный GitHub main и история | — | подтверждение | — |
| B-M14 | Minimum | JSON as primary API data format | VERIFIED | JSON API, проверен клиентом | — | подтверждение | — |
| B-M15 | Minimum | Secure secrets management | PARTIAL | Секреты Render и DPAPI, актуальную конфигурацию подтвердить без значений | 2–5 | минимум | средний |
| B-M16 | Minimum | Reproducible deployment from repository | PARTIAL | Render runbook и CI smoke, повторить развёртывание в тестовой среде | 2–5 | минимум | средний |
| B-M17 | Minimum | Standardized cryptography and secure password hashing | VERIFIED | Identity hash и Bearer Data Protection, вход и отзыв проверены | — | подтверждение | — |
| B-M18 | Minimum | No obsolete or educational-only production dependencies | EVIDENCE GAP | Сверить lifecycle платформ и сторонних пакетов с поддерживаемыми версиями | 1–3 | минимум | низкий |
| B-M19 | Minimum | Real API and persistence, not fabricated static JSON | VERIFIED | Реальная запись и чтение после перезагрузки через Playwright | — | подтверждение | — |
| B-M20 | Minimum | Modular, maintainable code | IMPLEMENTED | Модули и тестовые границы, провести ревью сложных классов | 1–2 | минимум | низкий |
| B-A01 | Maximum* | CI/CD for backend build, test, packaging and deployment | PARTIAL | CI и реальный API deploy, отсутствует сквозной GitHub run | 2–5 | расширение | средний |
| B-A02 | Maximum* | Container image publication to registry | EVIDENCE GAP | Publish workflow без запусков, нужен подтверждённый digest | 1–3 | расширение | низкий |
| B-A03 | Maximum* | Automatically executed production deployment | MISSING | Auto-Deploy выключен, запуск через Render API | 8–24+ | расширение | высокий |
| B-A04 | Maximum* | Independent deployable microservices | MISSING | Единый API, самостоятельных серверных микросервисов нет | 8–24+ | расширение | высокий |
| B-A05 | Maximum* | Asynchronous interservice communication or message queues | MISSING | Очередь Agent на клиенте, межсервисного брокера нет | 8–24+ | расширение | высокий |
| B-A06 | Maximum* | Caching such as Redis where justified | VERIFIED | AvatarPreferenceCacheTests, изоляция, hit и invalidation | — | подтверждение | — |
| B-A07 | Maximum* | Application and infrastructure monitoring | PARTIAL | Render metrics и health, проверить OTLP на целевой среде | 2–5 | расширение | средний |
| B-A08 | Maximum* | Centralized log management | PARTIAL | Логи провайдера, внешнее централизованное хранение не доказано | 2–5 | расширение | средний |
| B-A09 | Maximum* | Distributed tracing and correlation IDs | PARTIAL | TraceId есть, сквозной trace нескольких сервисов не показан | 2–5 | расширение | средний |
| B-A10 | Maximum* | Operational alerting | EVIDENCE GAP | notifyOnFail default, проверить адресата и доставку | 1–3 | расширение | низкий |
| B-A11 | Maximum* | Automated code-quality gates | VERIFIED | Build, формат, аудит и тесты в CI | — | подтверждение | — |
| B-A12 | Maximum* | Test coverage quality gate of at least 80% | VERIFIED | CI требует 80%, локально 87,59% | — | подтверждение | — |
| B-A13 | Maximum* | Deployment blocked on failed quality checks | PARTIAL | check-release-ci.sh проверяет SHA, прямой вызов Render обходит GitHub gate | 2–5 | расширение | средний |

## Front-end

[App](../../Focus.Web/src/app/App.tsx), [store](../../Focus.Web/src/app/store.ts), [transport](../../Focus.Web/src/api/transport.ts), [sessionApi](../../Focus.Web/src/features/sessions/data.ts), [Thunk](../../Focus.Web/src/features/settings/accountExport.ts), [Saga](../../Focus.Web/src/features/sessions/signalsSaga.ts), [сценарии](../../Focus.Web/e2e/), [тесты](../../Focus.Web/src/tests/). Проверены Vite, TypeScript, ESLint, Prettier, 33 Vitest и 12 Playwright.

| ID | Уровень | Формулировка из проекта | Статус | Проверка, пробел и действие | Часы | Влияние | Риск |
|---|---|---|---|---|---|---|---|
| F-M01 | Minimum | Real React/Vue/Angular SPA | VERIFIED | React 19 и навигация SPA | — | подтверждение | — |
| F-M02 | Minimum | Frontend architecture diagram including modules, components, routes and state management | IMPLEMENTED | Схема frontend/architecture.md, обновить для Progress и Download | 1–2 | минимум | низкий |
| F-M03 | Minimum | Documented architecture approach | IMPLEMENTED | Описание архитектуры и состояния, сверить новый поток сайтов | 1–2 | минимум | низкий |
| F-M04 | Minimum | Documented API schemas, methods and examples used by frontend | VERIFIED | Генерируемая схема и runtime contract | — | подтверждение | — |
| F-M05 | Minimum | User navigation and flow diagram | IMPLEMENTED | navigation-and-user-flows.md, дополнить переходами Desktop | 1–2 | минимум | низкий |
| F-M06 | Minimum | Technology and UI stack justification | IMPLEMENTED | technology-decisions.md, актуализировать выбор библиотек | 1–2 | минимум | низкий |
| F-M07 | Minimum | Separation between components, pages, hooks/services and models | VERIFIED | Features, hooks, UI и API, сборка и сценарии | — | подтверждение | — |
| F-M08 | Minimum | At least 3–4 functional routes | VERIFIED | Dashboard, история, детали, настройки, Analytics | — | подтверждение | — |
| F-M09 | Minimum | Local state and appropriate global state | VERIFIED | Redux и локальные формы | — | подтверждение | — |
| F-M10 | Minimum | Modular directory structure | VERIFIED | Разделение по функциям, проверено сборкой | — | подтверждение | — |
| F-M11 | Minimum | Real API or legitimate test mock server integration | VERIFIED | Playwright с реальным API и БД | — | подтверждение | — |
| F-M12 | Minimum | Typed data models and justified TypeScript choices | VERIFIED | TypeScript и generated types, проверка типов | — | подтверждение | — |
| F-M13 | Minimum | Centralized HTTP request handling | VERIFIED | transport.ts, тесты обновления токенов | — | подтверждение | — |
| F-M14 | Minimum | Error and loading states | VERIFIED | Ошибки, загрузка, пустое состояние, QA и 503 | — | подтверждение | — |
| F-M15 | Minimum | Supported frontend bundler and reproducible production build | VERIFIED | Vite и npm ci в CI | — | подтверждение | — |
| F-M16 | Minimum | Reusable and layout components | VERIFIED | Общие поля, диалог и layout, браузерный тест | — | подтверждение | — |
| F-M17 | Minimum | UI library or coherent custom component system | VERIFIED | UI primitives, пять тем, settings.spec | — | подтверждение | — |
| F-M18 | Minimum | Controlled/reactive forms and validation | VERIFIED | Zod и React Hook Form, валидация профиля | — | подтверждение | — |
| F-M19 | Minimum | Data tables/lists and filtering/search/sorting | VERIFIED | Фильтр статуса, сортировка, страницы и сравнение | — | подтверждение | — |
| F-M20 | Minimum | Responsive desktop/mobile layout | PARTIAL | Адаптивные маршруты работают, график 90 дней теряет столбец | 1–3 | минимум | средний |
| F-M21 | Minimum | Clean code, linting and formatting | VERIFIED | Lint и формат прошли | — | подтверждение | — |
| F-M22 | Minimum | Basic error logging | EVIDENCE GAP | Проверить журнал клиентских ошибок и отсутствие персональных данных | 1–3 | минимум | низкий |
| F-M23 | Minimum | Global error boundary/interceptor | VERIFIED | RouteError и транспорт, тесты ошибочных ответов | — | подтверждение | — |
| F-M24 | Minimum | User-friendly 401/403/404/500 errors | PARTIAL | 401, 503 и восстановление проверены, добавить браузерные 403 и 404 | 2–5 | минимум | средний |
| F-M25 | Minimum | Loading/skeleton states for asynchronous screens | VERIFIED | Skeleton и Busy, Playwright QA | — | подтверждение | — |
| F-M26 | Minimum | At least three meaningful unit tests | VERIFIED | 33 теста, включая формы и метрики | — | подтверждение | — |
| F-M27 | Minimum | At least one or two integration/e2e tests | VERIFIED | 12 браузерных сценариев | — | подтверждение | — |
| F-M28 | Minimum | No unjustified inline styles, giant components, exposed credentials, ignored API errors or unjustified any | PARTIAL | Ошибка follow-up GET оставляет Finish, разделить крупный Progress.tsx при необходимости | 1–3 | минимум | средний |
| F-A11 | Maximum* | Feature modularity | VERIFIED | Функциональные модули, типизированная сборка | — | подтверждение | — |
| F-A12 | Maximum* | Lazy loading | VERIFIED | Lazy imports и отдельные chunks | — | подтверждение | — |
| F-A13 | Maximum* | Clean Architecture or Feature-Sliced Design | IMPLEMENTED | Разделение по feature, полная методология FSD не заявлена | 1–2 | расширение | низкий |
| F-A14 | Maximum* | BFF or micro frontends if actually implemented | NOT APPLICABLE | Единый React SPA и прямой API, BFF и micro frontend не требуются продукту | — | вне задачи | — |
| F-A21 | Maximum* | Redux Toolkit slices | VERIFIED | Redux Toolkit, redux.test.ts | — | подтверждение | — |
| F-A22 | Maximum* | RTK Query | VERIFIED | RTK Query, реальные запросы и инвалидация | — | подтверждение | — |
| F-A23 | Maximum* | Selectors, memoization and reactive effects | IMPLEMENTED | useMemo и selectors, измерить стоимость повторных рендеров | 1–2 | расширение | низкий |
| F-A24 | Maximum* | Meaningful complex asynchronous workflows | PARTIAL | Экспорт и обновление сессии работают, проверить сценарий 503 | 2–5 | расширение | средний |
| F-A25 | Maximum* | Real Thunk and Saga use | VERIFIED | signalsSaga и createAsyncThunk, Redux tests | — | подтверждение | — |
| F-A26 | Maximum* | Correct cancellation and lifecycle management | PARTIAL | AbortController и отмена при выходе, тесты гонок расширить | 2–5 | расширение | средний |
| F-A31 | Maximum* | Code splitting | VERIFIED | Vite разбил routes на chunks | — | подтверждение | — |
| F-A32 | Maximum* | Lazy route loading | VERIFIED | Lazy routes, переходы через браузер | — | подтверждение | — |
| F-A33 | Maximum* | Memoization where useful | IMPLEMENTED | Меморизация диапазона, профилировать до дальнейшего усложнения | 1–2 | расширение | низкий |
| F-A34 | Maximum* | Bundle size optimization | PARTIAL | Отдельные chunks, проверить бюджет основной загрузки | 2–5 | расширение | средний |
| F-A35 | Maximum* | Performance analysis | EVIDENCE GAP | Снять актуальные замеры авторизованного экрана | 1–3 | расширение | низкий |
| F-A36 | Maximum* | Lighthouse at least 90 on desktop and mobile | EVIDENCE GAP | Lighthouse 90+ на двух режимах не проверен | 1–3 | расширение | низкий |
| F-A41 | Maximum* | Animations | IMPLEMENTED | CSS переходы, проверить reduced motion | 1–2 | расширение | низкий |
| F-A42 | Maximum* | Custom design system | VERIFIED | Общие токены и пять тем проверены | — | подтверждение | — |
| F-A43 | Maximum* | Analytics charts | PARTIAL | Графики есть, 90 дней на 375 и 768 дают нулевую ширину | 1–3 | расширение | средний |
| F-A44 | Maximum* | Dashboard | VERIFIED | Dashboard, QA и история | — | подтверждение | — |
| F-A45 | Maximum* | Dark/light theme | VERIFIED | Светлая и тёмная темы, настройки | — | подтверждение | — |
| F-A46 | Maximum* | Accessibility, keyboard navigation and semantic ARIA | PARTIAL | Axe и фокус прошли на выборке, проверить экранный диктор | 2–5 | расширение | средний |

## Adaptive UI

[PDF](../design/focus-assistant-adaptive-ui.pdf), [система дизайна](../design/design-system.md), [CSS](../../Focus.Web/src/styles/features.css), [темы](../../Focus.Web/src/app/appearance.ts), [responsive](../../Focus.Web/e2e/responsive.spec.ts), [zoom](../../Focus.Web/e2e/zoom.spec.ts). Выполнены responsive, zoom, 45 измерений Trend.

| ID | Уровень | Формулировка из проекта | Статус | Проверка, пробел и действие | Часы | Влияние | Риск |
|---|---|---|---|---|---|---|---|
| A-M01 | Minimum | Mobile, tablet and desktop variants | VERIFIED | 375, 768 и 1440 CSS px в Chromium | — | подтверждение | — |
| A-M02 | Minimum | Portrait and landscape compatibility | VERIFIED | Портрет и ландшафт в responsive.spec.ts | — | подтверждение | — |
| A-M03 | Minimum | No visual overlaps, clipping or inaccessible controls | PARTIAL | На 90 днях исчезает столбец, проверить перекрытия при прокрутке | 1–3 | минимум | средний |
| A-M04 | Minimum | Responsive CSS and relative units | VERIFIED | CSS rem, clamp и grid, размеры измерены | — | подтверждение | — |
| A-M05 | Minimum | Functionality under browser zoom and display scaling | PARTIAL | Zoom 125/150/200 прошёл, физический DPI не проверен | 2–5 | минимум | средний |
| A-M06 | Minimum | Responsive fonts, icons and images | PARTIAL | Проверить масштабирование новых полей, иконок и длинных подписей | 2–5 | минимум | средний |
| A-M07 | Minimum | Minimum 44px interactive targets on touch layouts | PARTIAL | Выборочный тест 44 px, проверить все варианты | 2–5 | минимум | средний |
| A-M08 | Minimum | WCAG 2.1 AA contrast including 4.5:1 for normal text | PARTIAL | Подписи 6,51–13,88, проверить остальные пары и состояния | 2–5 | минимум | средний |
| A-M09 | Minimum | Consistent typography and color system | VERIFIED | Общие токены и пресеты, проверены в Chromium | — | подтверждение | — |
| A-M10 | Minimum | Responsive grids and layout blocks | VERIFIED | Сетка и переходы между размерами | — | подтверждение | — |
| A-M11 | Minimum | Navigation always accessible | PARTIAL | Навигация и фокус прошли, нужен реальный мобильный ввод | 2–5 | минимум | средний |
| A-M12 | Minimum | Proper design documentation | IMPLEMENTED | Документы есть, обновить для новой аналитики | 1–2 | минимум | низкий |
| A-M13 | Minimum | Figma/XD/Sketch or acceptable PDF mockup deliverable | IMPLEMENTED | PDF в Git, сверить версии макета и продукта | 1–2 | минимум | низкий |
| A-M14 | Minimum | Three clearly labeled device variants | IMPLEMENTED | Три варианта в design, актуализировать скриншоты | 1–2 | минимум | низкий |
| A-M15 | Minimum | Reusable component library | VERIFIED | primitives.tsx, браузерный сценарий | — | подтверждение | — |
| A-M16 | Minimum | Interaction states documented for important components | PARTIAL | Описаны базовые состояния, дополнить ошибку завершения и сайты | 2–5 | минимум | средний |
| A-A01 | Maximum* | 4K, ultrawide and other screen types | EVIDENCE GAP | 4K и ultrawide не проверены | 1–3 | расширение | низкий |
| A-A02 | Maximum* | Pixel-density and orientation adaptation | PARTIAL | Ориентация проверена, разные физические плотности нет | 2–5 | расширение | средний |
| A-A03 | Maximum* | Documented design system | IMPLEMENTED | Документировать новые элементы и режимы | 1–2 | расширение | низкий |
| A-A04 | Maximum* | Light/dark themes | VERIFIED | Light и Dark, измерены подписи | — | подтверждение | — |
| A-A05 | Maximum* | SVG icons | IMPLEMENTED | Lucide, проверить доступные имена всех кнопок | 1–2 | расширение | низкий |
| A-A06 | Maximum* | User display customization | VERIFIED | Пять пресетов, сохранение Ocean и Dark | — | подтверждение | — |
| A-A07 | Maximum* | Dynamic layout restructuring | VERIFIED | Изменение сетки и навигации проходит сценарий | — | подтверждение | — |
| A-A08 | Maximum* | Mobile one-handed navigation | PARTIAL | Нижняя навигация, проверить физический хват | 2–5 | расширение | средний |
| A-A09 | Maximum* | Mobile keyboard avoidance | EVIDENCE GAP | Нет теста экранной клавиатуры | 1–3 | расширение | низкий |
| A-A10 | Maximum* | Platform-appropriate navigation conventions | PARTIAL | Навигация по платформе, проверить Back и мобильный ввод | 2–5 | расширение | средний |

## API Documentation

[Контракт](../api/openapi.json), [ContractTests](../../Focus.Api.IntegrationTests/ContractTests.cs), [генератор](../../scripts/check-api-documentation.py), [инструкции](../api/README.md), [OpenApiDocumentation](../../Focus.Api/Hosting/OpenApiDocumentation.cs). Выполнены сравнение runtime, проверка типов, валидатор и проверка примеров.

| ID | Уровень | Формулировка из проекта | Статус | Проверка, пробел и действие | Часы | Влияние | Риск |
|---|---|---|---|---|---|---|---|
| D-M01 | Minimum | Structured, navigable API documentation | IMPLEMENTED | Markdown индекс, проверить навигацию по новым сценариям | 1–2 | минимум | низкий |
| D-M02 | Minimum | Complete and version-controlled OpenAPI specification | VERIFIED | 45 операций, JSON совпадает с runtime | — | подтверждение | — |
| D-M03 | Minimum | Schema validation with appropriate tools | VERIFIED | openapi_spec_validator прошёл | — | подтверждение | — |
| D-M04 | Minimum | Every endpoint documented | VERIFIED | 45 операций, проверены описания и безопасность | — | подтверждение | — |
| D-M05 | Minimum | Meaningful request examples for applicable operations | VERIFIED | 17 примеров запросов прошли проверку схем | — | подтверждение | — |
| D-M06 | Minimum | Meaningful response examples for every relevant operation | VERIFIED | 40 успешных ответов, 204 без тела | — | подтверждение | — |
| D-M07 | Minimum | HTTP status codes | VERIFIED | HTTP-коды отражены в контракте | — | подтверждение | — |
| D-M08 | Minimum | Error messages and error response examples | VERIFIED | 206 примеров ошибок, проверка Problem Details | — | подтверждение | — |
| D-M09 | Minimum | Complete and understandable data model descriptions | DOCUMENTATION GAP | 289 описаний, в таблице 285 | 0,5–2 | минимум | низкий |
| D-M10 | Minimum | Typical and edge-case examples | PARTIAL | Добавить домен, отказ по согласию и повтор Reading | 2–5 | минимум | средний |
| D-M11 | Minimum | Getting Started guide | IMPLEMENTED | getting-started.md, проверить с чистого окружения | 1–2 | минимум | низкий |
| D-M12 | Minimum | Step-by-step integration tutorial | IMPLEMENTED | integration-tutorial.md, добавить новый сценарий | 1–2 | минимум | низкий |
| D-M13 | Minimum | System context overview | IMPLEMENTED | Архитектурный обзор, обновить браузерный мост | 1–2 | минимум | низкий |
| D-M14 | Minimum | Request flow and resource/module explanation | IMPLEMENTED | Описать согласие и приоритет правил | 1–2 | минимум | низкий |
| D-M15 | Minimum | Developer-accessible Markdown or online documentation | VERIFIED | Markdown и Swagger в Development, ContractTests | — | подтверждение | — |
| D-M16 | Minimum | Documentation strategy in written report | PARTIAL | Сверить записку и стратегию публикации версий | 2–5 | минимум | средний |
| D-M17 | Minimum | Naming, organization and versioning conventions | IMPLEMENTED | Версия v1 и versioning.md, актуализировать changelog | 1–2 | минимум | низкий |
| D-M18 | Minimum | Traceability and maintainability | DOCUMENTATION GAP | Проверка таблицы покрытия вернула exit 1 | 0,5–2 | минимум | низкий |
| D-A01 | Maximum* | Conceptual documentation and best practices | IMPLEMENTED | contract-guide.md и правила ошибок, сверить примеры | 1–2 | расширение | низкий |
| D-A02 | Maximum* | Developer onboarding flow | IMPLEMENTED | Onboarding есть, провести внешнее прохождение | 1–2 | расширение | низкий |
| D-A03 | Maximum* | Detailed tutorials | PARTIAL | Не хватает связного примера сайтов и камеры | 2–5 | расширение | средний |
| D-A04 | Maximum* | Release notes and changelog | DOCUMENTATION GAP | Обновить changelog для 11-й миграции | 0,5–2 | расширение | низкий |
| D-A05 | Maximum* | Complex request flows | PARTIAL | Добавить последовательность Agent, расширения и API | 2–5 | расширение | средний |
| D-A06 | Maximum* | Pagination strategies | VERIFIED | Pagination и несколько страниц в QA | — | подтверждение | — |
| D-A07 | Maximum* | Rate limits | IMPLEMENTED | 20 запросов в минуту для политики аутентификации, проверить 429 | 1–2 | расширение | низкий |
| D-A08 | Maximum* | Authentication and authorization deep dive | VERIFIED | Auth guide, изоляция и ротация проверены | — | подтверждение | — |
| D-A09 | Maximum* | Error taxonomy | VERIFIED | Ошибки и статус-коды, проверены тестами | — | подтверждение | — |
| D-A10 | Maximum* | Idempotency | VERIFIED | Повтор clientEventId и конфликт в ResearchWorkflowTests | — | подтверждение | — |
| D-A11 | Maximum* | Versioning strategy | IMPLEMENTED | v1, указать совместимость разных клиентов | 1–2 | расширение | низкий |
| D-A12 | Maximum* | Sequence diagrams | PARTIAL | Есть диаграммы, добавить новый процесс | 2–5 | расширение | средний |
| D-A13 | Maximum* | Component and dependency diagrams | IMPLEMENTED | Описать новый компонент Browser | 1–2 | расширение | низкий |
| D-A14 | Maximum* | Request-response lifecycle documentation | PARTIAL | Добавить успешный POST с ошибкой GET | 2–5 | расширение | средний |
| D-A15 | Maximum* | API linting or advanced schema validation | VERIFIED | Валидатор и проверка схем примеров | — | подтверждение | — |
| D-A16 | Maximum* | Contract tests | VERIFIED | ContractTests и api:check | — | подтверждение | — |
| D-A17 | Maximum* | Generated examples, mocks or developer sandbox where appropriate | VERIFIED | Локальный Contract host, примеры и Swagger Development | — | подтверждение | — |

## Database OLTP

[Отдельный разбор](final-diploma-database.ru.md), [EF](../../Focus.Infrastructure/Persistence/Migrations/), [проверки](../../Focus.Api.IntegrationTests/ReleaseVerificationTests.cs), [скрипты](../database/oltp-verification.md). Реальная тестовая БД, каталог и 8 планов.

| ID | Уровень | Формулировка из проекта | Статус | Проверка, пробел и действие | Часы | Влияние | Риск |
|---|---|---|---|---|---|---|---|
| DB-M01 | Minimum | Data dictionary covering tables, columns, types, keys and quality expectations | DOCUMENTATION GAP | Словарь на 79 столбцов, локально 81 | 0,5–2 | минимум | низкий |
| DB-M02 | Minimum | Data integrity and transaction documentation | IMPLEMENTED | Транзакции и ограничения описаны, уточнить камеру | 1–2 | минимум | низкий |
| DB-M03 | Minimum | Clear logical database schema | IMPLEMENTED | ERD актуализировать для локальной версии | 1–2 | минимум | низкий |
| DB-M04 | Minimum | Reproducible DDL SQL or migration-generated SQL | VERIFIED | EF применил 11 миграций к пустой БД | — | подтверждение | — |
| DB-M05 | Minimum | Modern relational DBMS | VERIFIED | PostgreSQL 17 локально и в Render | — | подтверждение | — |
| DB-M06 | Minimum | Normalization to 3NF with documented exceptions | PARTIAL | Описаны исключения JSONB и provenance, добавить новые поля | 2–5 | минимум | средний |
| DB-M07 | Minimum | Sufficient relational complexity | VERIFIED | 11 прикладных таблиц и 12 FK | — | подтверждение | — |
| DB-M08 | Minimum | Appropriate primary keys | VERIFIED | 12 PK в каталоге | — | подтверждение | — |
| DB-M09 | Minimum | Foreign keys and relationship constraints | VERIFIED | Составные FK, тест чужого профиля | — | подтверждение | — |
| DB-M10 | Minimum | NOT NULL, UNIQUE, CHECK and appropriate constraints | VERIFIED | 2 CHECK, 2 UNIQUE и 7 уникальных IX, проверка пауз | — | подтверждение | — |
| DB-M11 | Minimum | Meaningful data types | VERIFIED | UUID, даты, интервалы, JSONB, тест загрузки | — | подтверждение | — |
| DB-M12 | Minimum | Version-controlled SQL scripts or migrations | PARTIAL | 10 миграций опубликованы, 11-я только локально | 2–5 | минимум | средний |
| DB-M13 | Minimum | Reproducible database creation | VERIFIED | Пустая база и обновление ранней версии | — | подтверждение | — |
| DB-M14 | Minimum | Representative test data including edge cases | VERIFIED | 105000 окон плюс проверки граничных случаев | — | подтверждение | — |
| DB-M15 | Minimum | Reference data/seed scripts where appropriate | VERIFIED | Детерминированный seed выполнен, каталог обязательных справочников не требуется | — | подтверждение | — |
| DB-M16 | Minimum | Meaningful database roles and permissions | PARTIAL | Скрипт grants и отзыв, актуальные роли production закрыты | 2–5 | минимум | средний |
| DB-M17 | Minimum | No application superuser | EVIDENCE GAP | Проверить runtime через разрешённый внутренний канал | 1–3 | минимум | низкий |
| DB-M18 | Minimum | Permissions updated when database objects change | PARTIAL | Повторить проверку grants после обновления | 2–5 | минимум | средний |
| DB-M19 | Minimum | Secure password storage | VERIFIED | Identity hash и авторизация | — | подтверждение | — |
| DB-M20 | Minimum | Integrity enforced through constraints and transactions | VERIFIED | Откат ошибок пакета и целостность FK | — | подтверждение | — |
| DB-M21 | Minimum | No unstructured JSON dumping without a deliberate model and justification | VERIFIED | VisionAggregate, JSONB, CHECK и тесты | — | подтверждение | — |
| DB-A01 | Maximum* | Database architecture and versioning documentation | DOCUMENTATION GAP | Обновить словарь, DDL, ERD и версии | 0,5–2 | расширение | низкий |
| DB-A02 | Maximum* | Meaningful index selection and justification | PARTIAL | 30 индексов разобраны в аудите, внедрить в материалы защиты | 2–5 | расширение | средний |
| DB-A03 | Maximum* | Triggers for appropriate database business logic | MISSING | Пользовательских триггеров 0 | 3–8 | расширение | средний |
| DB-A04 | Maximum* | Stored procedures or user-defined functions where useful | MISSING | Пользовательских функций и процедур 0 | 3–8 | расширение | средний |
| DB-A05 | Maximum* | Views or materialized views | MISSING | Представлений 0 | 3–8 | расширение | средний |
| DB-A06 | Maximum* | Personal-data masking or anonymization | PARTIAL | Обезличенный синтетический экспорт, добавить ограниченное представление | 3–8 | расширение | средний |
| DB-A07 | Maximum* | Justified additional DBMS or data layer where project needs support them | NOT APPLICABLE | OLTP покрывает задачу, отдельное хранилище не обосновано | — | вне задачи | — |
| DB-A08 | Maximum* | Database query and indexing optimization evidence | VERIFIED | Восемь измерений SQL, оценить нагрузку на запись | — | подтверждение | — |

## CI/CD

[Workflows](../../.github/workflows/), [проверка SHA](../../deployment/check-release-ci.sh), [Render CD](../../.github/workflows/deploy-render.yml), [доказательства Stage 4](../submission/stage4-cicd.md). GitHub API, пять успешных CI, фактические deploys Render и сравнение SHA.

| ID | Уровень | Формулировка из проекта | Статус | Проверка, пробел и действие | Часы | Влияние | Риск |
|---|---|---|---|---|---|---|---|
| CI-M01 | Minimum | CI/CD pipeline diagram | DOCUMENTATION GAP | Схема должна показывать ручной запуск Render и Windows | 0,5–2 | минимум | низкий |
| CI-M02 | Minimum | Documentation of chosen tools | IMPLEMENTED | Состав инструментов описан в stage4-cicd.md | 1–2 | минимум | низкий |
| CI-M03 | Minimum | Explanation of automated stages | IMPLEMENTED | Разграничить автоматические и ручные шаги | 1–2 | минимум | низкий |
| CI-M04 | Minimum | Artifact inventory | DOCUMENTATION GAP | Добавить Desktop 0.4.0, хеши и источники артефактов | 0,5–2 | минимум | низкий |
| CI-M05 | Minimum | Dev/Test/Production environment documentation | PARTIAL | Уточнить расхождение main, локальной версии и Render | 2–5 | минимум | средний |
| CI-M06 | Minimum | Meaningful code-check stage | VERIFIED | Backend verify и secret-scan прошли | — | подтверждение | — |
| CI-M07 | Minimum | Lint and formatting checks | VERIFIED | ESLint, Prettier, dotnet format в CI | — | подтверждение | — |
| CI-M08 | Minimum | Build stage | VERIFIED | Release, Vite, Docker и Windows CI | — | подтверждение | — |
| CI-M09 | Minimum | Unit test stage | VERIFIED | Тесты в автоматических workflow | — | подтверждение | — |
| CI-M10 | Minimum | Integration/e2e where available | VERIFIED | PostgreSQL и Playwright | — | подтверждение | — |
| CI-M11 | Minimum | At least one actual CD mechanism | PARTIAL | Render API выполняет деплой, workflow без запусков | 2–5 | минимум | средний |
| CI-M12 | Minimum | Automatic workflow triggers on push/PR | VERIFIED | Push на main, PR прописаны с фильтрами | — | подтверждение | — |
| CI-M13 | Minimum | Manual deployment trigger where appropriate | IMPLEMENTED | workflow_dispatch, нужен одобренный запуск | 1–2 | минимум | низкий |
| CI-M14 | Minimum | Dependency caching | IMPLEMENTED | npm и pip cache, проверять эффективность по журналам | 1–2 | минимум | низкий |
| CI-M15 | Minimum | Published/stored build artifacts or container images | VERIFIED | GitHub Release, ZIP и EXE подтверждены хешами | — | подтверждение | — |
| CI-M16 | Minimum | Deployment through Docker/server/cloud or other allowed approach | VERIFIED | Render Docker, SHA проверен снаружи | — | подтверждение | — |
| CI-M17 | Minimum | Correct pipeline failure on test/build errors | IMPLEMENTED | Код завершает job при ошибках, проверить отрицательный путь | 1–2 | минимум | низкий |
| CI-M18 | Minimum | Readable logs and test counts | PARTIAL | Доступны шаги и результаты, собрать отчёты тестов для комиссии | 2–5 | минимум | средний |
| CI-M19 | Minimum | Deployment cancellation if quality checks fail | PARTIAL | Ручной API-вызов не обеспечивает gate GitHub | 2–5 | минимум | средний |
| CI-M20 | Minimum | Application/container health verification | VERIFIED | CI runtime smoke и публичные live/ready | — | подтверждение | — |
| CI-M21 | Minimum | Secure GitHub Secrets or equivalent | PARTIAL | GitHub Secrets и Render Secret Files, актуальные права закрыты | 2–5 | минимум | средний |
| CI-M22 | Minimum | No secrets committed in YAML or source | PARTIAL | Git scan успешен, локальное срабатывание на публичный ключ расширения | 2–5 | минимум | средний |
| CI-M23 | Minimum | Static dependency/security analysis | VERIFIED | NuGet, npm audit и Gitleaks на main | — | подтверждение | — |
| CI-M24 | Minimum | Actual reproducibility rather than decorative workflow | PARTIAL | CI и локальная сборка работают, проверить воспроизводимость CD | 2–5 | минимум | средний |
| CI-A11 | Maximum* | Blue/Green deployment | MISSING | Управляемый Blue/Green отсутствует | 8–24+ | расширение | высокий |
| CI-A12 | Maximum* | Canary deployment | MISSING | Canary отсутствует | 8–24+ | расширение | высокий |
| CI-A13 | Maximum* | Zero downtime | EVIDENCE GAP | Нет измерений доступности при смене версий | 8–24+ | расширение | высокий |
| CI-A14 | Maximum* | Rollback | IMPLEMENTED | Порядок отката описан, нет текущего прогона | 1–2 | расширение | низкий |
| CI-A15 | Maximum* | Automated controlled migrations | PARTIAL | EF миграции управляются отдельно | 8–24+ | расширение | высокий |
| CI-A21 | Maximum* | Multi-stage Docker build | VERIFIED | Многостадийный Dockerfile, сборка CI | — | подтверждение | — |
| CI-A22 | Maximum* | Multi-service Docker Compose | VERIFIED | Compose и проверка CI, локальный Docker недоступен | — | подтверждение | — |
| CI-A23 | Maximum* | Kubernetes if appropriate | NOT APPLICABLE | Один экземпляр Render, Kubernetes не требуется | — | вне задачи | — |
| CI-A31 | Maximum* | Monitoring/log aggregation | PARTIAL | Метрики Render и JSON, нет подтверждённого внешнего агрегатора | 2–5 | расширение | средний |
| CI-A32 | Maximum* | Versioned container tagging | IMPLEMENTED | Версии образов в publish workflow, публикаций нет | 1–2 | расширение | низкий |
| CI-A33 | Maximum* | CI notifications | EVIDENCE GAP | Подтвердить доставку уведомлений | 1–3 | расширение | низкий |
| CI-A41 | Maximum* | Code quality analysis | VERIFIED | Проверки качества в CI | — | подтверждение | — |
| CI-A42 | Maximum* | Coverage greater than 70% | VERIFIED | Локально 87,59% строк | — | подтверждение | — |
| CI-A43 | Maximum* | PR gating | PARTIAL | PR workflows есть, принудительное блокирование не подтверждено | 2–5 | расширение | средний |
| CI-A44 | Maximum* | Required review or protected branch rules | MISSING | main не защищена по GitHub API, политика окружения отдельная | 4–8 | расширение | средний |
| CI-A51 | Maximum* | Terraform | MISSING | Terraform отсутствует | 8–16 | расширение | высокий |
| CI-A52 | Maximum* | Pulumi | MISSING | Pulumi отсутствует | 8–16 | расширение | высокий |
| CI-A53 | Maximum* | Ansible | MISSING | Ansible отсутствует | 8–16 | расширение | высокий |
| CI-A54 | Maximum* | Automated environment provisioning | MISSING | Автоматического provisioning Render нет | 8–24+ | расширение | высокий |

## Cloud

[Runbook](../deployment/render.md), [Dockerfile](../../deployment/render.Dockerfile), [Caddy](../../deployment/Caddyfile.render), [Render service](https://dashboard.render.com/web/srv-dc8ubk9ksfps73ca66n0), [Postgres](https://dashboard.render.com/d/dpg-dc8tba67bikc73dneb7g-a). Метаданные Render, HTTPS, health и SHA проверены.

| ID | Уровень | Формулировка из проекта | Статус | Проверка, пробел и действие | Часы | Влияние | Риск |
|---|---|---|---|---|---|---|---|
| C-M01 | Minimum | Real cloud deployment | VERIFIED | LIVE dep-dcol2fv40ujc73c5r8p0 | — | подтверждение | — |
| C-M02 | Minimum | At least one application component externally accessible via a public URL/IP | VERIFIED | Публичный HTTPS, SPA и protected 401 | — | подтверждение | — |
| C-M03 | Minimum | Reproducible deployment documentation | IMPLEMENTED | Описан запуск, обновить актуальную версию | 1–2 | минимум | низкий |
| C-M04 | Minimum | At least one actual managed cloud service | VERIFIED | Render managed PostgreSQL 17 Available | — | подтверждение | — |
| C-M05 | Minimum | Secrets stored securely | PARTIAL | Регламент секретов присутствует, проверить текущие права | 2–5 | минимум | средний |
| C-M06 | Minimum | Git history and documented cloud architecture | IMPLEMENTED | Git и архитектура, заменить старые SHA | 1–2 | минимум | низкий |
| C-M07 | Minimum | Secure network and firewall configuration | VERIFIED | Публичный web, внешний доступ к БД заблокирован | — | подтверждение | — |
| C-M08 | Minimum | Reachability and availability during evaluation | PARTIAL | Сервис доступен сейчас, БД истекает 2 января | 2–5 | минимум | средний |
| C-M09 | Minimum | Cost management and cleanup plan | PARTIAL | Есть план очистки, согласовать резерв и дату защиты | 2–5 | минимум | средний |
| C-A01 | Maximum* | Containerized full-stack cloud deployment | VERIFIED | Docker Web + API, подтверждены метаданные и HTTP | — | подтверждение | — |
| C-A02 | Maximum* | Integrated automated CI/CD | PARTIAL | CI и deployment существуют отдельно | 2–5 | расширение | средний |
| C-A03 | Maximum* | At least two managed cloud services | PARTIAL | Управляемые Web и Postgres есть, отдельное трактование PaaS уточнить | 2–5 | расширение | средний |
| C-A04 | Maximum* | Infrastructure as Code | MISSING | Нет Blueprint или Terraform для Render | 8–24+ | расширение | высокий |
| C-A05 | Maximum* | Cloud monitoring and logs | PARTIAL | Render CPU, память, HTTP и подключения, проверить алерты | 2–5 | расширение | средний |
| C-A06 | Maximum* | Restarts, scaling or appropriate recovery strategy | PARTIAL | Одна реплика, HA отключена, стратегия восстановления есть | 8–24+ | расширение | высокий |
| C-A07 | Maximum* | Fault-tolerance testing | EVIDENCE GAP | Нужна воспроизводимая проверка отказа на стенде | 8–24+ | расширение | высокий |
| C-A08 | Maximum* | IAM and least privilege | PARTIAL | Скрипты ролей и ограничение сети, нужен актуальный receipt | 2–5 | расширение | средний |
| C-A09 | Maximum* | Security and cost analysis | PARTIAL | Free, срок истечения и ограничения, обновить смету | 2–5 | расширение | средний |
| C-A10 | Maximum* | Screenshots/evidence redacted | EVIDENCE GAP | Приложить свежие обезличенные доказательства | 1–3 | расширение | низкий |
| C-A11 | Maximum* | Reproducible deployment scripts/configuration | IMPLEMENTED | Dockerfile и стартовый скрипт, проверить новую миграцию | 1–2 | расширение | низкий |

## Machine Learning

[train.py](../../Focus.ML/train.py), [infer.py](../../Focus.ML/infer.py), [тесты](../../Focus.ML/test_model.py), [метрики](../../Focus.ML/metrics.json), [отчёт](../ml/stage4-ml-report.md). Выполнены 4 теста, повтор обучения и сравнение файлов.

| ID | Уровень | Формулировка из проекта | Статус | Проверка, пробел и действие | Часы | Влияние | Риск |
|---|---|---|---|---|---|---|---|
| ML-M01 | Minimum | At least one actual modern ML method implemented with a suitable framework | VERIFIED | sklearn logistic regression и дерево | — | подтверждение | — |
| ML-M02 | Minimum | Documented dataset with at least 1,000 records or justified equivalent complexity | VERIFIED | 27890 зачислений, включая 4164 тестовых | — | подтверждение | — |
| ML-M03 | Minimum | Explained dataset source and provenance | VERIFIED | OULAD, источник, лицензия и SHA-256 архива | — | подтверждение | — |
| ML-M04 | Minimum | Proper train/validation/test split | VERIFIED | GroupShuffleSplit и тест непересечения участников | — | подтверждение | — |
| ML-M05 | Minimum | Data cleaning | VERIFIED | Обработка пропусков и проверка соединений | — | подтверждение | — |
| ML-M06 | Minimum | Scaling/normalization where appropriate | VERIFIED | log1p и StandardScaler только на train | — | подтверждение | — |
| ML-M07 | Minimum | Encoding and feature extraction/selection | VERIFIED | Пять агрегатов за дни 0–13 | — | подтверждение | — |
| ML-M08 | Minimum | At least one genuinely trained model | VERIFIED | Повторное обучение, совпадение весов | — | подтверждение | — |
| ML-M09 | Minimum | Hyperparameter choices documented | VERIFIED | C, итерации и параметры дерева описаны | — | подтверждение | — |
| ML-M10 | Minimum | Suitable evaluation metrics | VERIFIED | Macro F1, accuracy, ROC AUC, precision и recall | — | подтверждение | — |
| ML-M11 | Minimum | Validation results such as confusion matrix or learning curves | VERIFIED | Матрица ошибок и повтор оценки | — | подтверждение | — |
| ML-M12 | Minimum | Working inference interface receiving new input | VERIFIED | CLI принимает новый JSON | — | подтверждение | — |
| ML-M13 | Minimum | Actual predictions, not hardcoded results | VERIFIED | Результат и сверка 4164 прогнозов | — | подтверждение | — |
| ML-M14 | Minimum | Structured model input/output logging with privacy controls | PARTIAL | JSON ответа и negative echo, нет отдельного журнала входа и выхода | 2–5 | минимум | средний |
| ML-M15 | Minimum | Runtime exception handling | VERIFIED | Некорректный ввод и общий текст ошибки | — | подтверждение | — |
| ML-M16 | Minimum | Git history and reproducible installation/training instructions | VERIFIED | Закреплённые версии и воспроизводимый прогон | — | подтверждение | — |
| ML-M17 | Minimum | Report describing dataset, preprocessing, model and usage | VERIFIED | Отчёт и модель сверены с результатом | — | подтверждение | — |
| ML-A01 | Maximum* | Deployed or interactable inference application | VERIFIED | Интерактивный CLI через stdin | — | подтверждение | — |
| ML-A02 | Maximum* | Hyperparameter optimization | PARTIAL | Сравнение моделей, полноценного поиска параметров нет | 2–5 | расширение | средний |
| ML-A03 | Maximum* | Comparison of multiple models | VERIFIED | Dummy, logistic, tree | — | подтверждение | — |
| ML-A04 | Maximum* | MLflow, TensorBoard or equivalent experiment tracking | MISSING | Нет tracking отдельных запусков | 3–8 | расширение | средний |
| ML-A05 | Maximum* | Automated ML testing and delivery | PARTIAL | CI проверяет inference, обучение запускается вручную | 2–5 | расширение | средний |
| ML-A06 | Maximum* | Measured inference optimization | MISSING | Нет сравнения latency до и после | 3–8 | расширение | средний |
| ML-A07 | Maximum* | Feature importance or SHAP/LIME | MISSING | Нет permutation importance, SHAP или LIME | 3–8 | расширение | средний |
| ML-A08 | Maximum* | Bias and ethical limitations | VERIFIED | Документированы ограничения, ошибки классов и этика | — | подтверждение | — |
| ML-A09 | Maximum* | At least 70% relevant test coverage | EVIDENCE GAP | Измерить Python coverage отдельно | 1–3 | расширение | низкий |
| ML-A10 | Maximum* | Meaningful evaluation visualizations | PARTIAL | Матрица есть, добавить график ошибок и важности | 2–5 | расширение | средний |
| ML-A11 | Maximum* | Critical comparison and future improvement recommendations | VERIFIED | Описаны ограничения и сравнение с baseline | — | подтверждение | — |
