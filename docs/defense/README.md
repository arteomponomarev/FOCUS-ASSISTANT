# Подготовка к защите Focus Assistant

[Итоги Plan B и демонстрации](final-criteria-improvements.ru.md) · [Исходный аудит](final-diploma-audit.ru.md)

Начни со [шпаргалки](backend-defense-cheatsheet.ru.md). За 10 минут она поможет назвать роли проектов, показать главные методы и дать точные ответы по восьми миграциям, кешу и Render.

| Порядок | Материал | Результат |
|---:|---|---|
| 1 | [Шпаргалка перед встречей](backend-defense-cheatsheet.ru.md) | 20 методов, 15 endpoints, 25 коротких ответов. |
| 2 | [Полное пособие backend](backend-complete-study-guide.ru.md) | Архитектура, middleware, DI, SOLID, сценарии выступления и план обучения. |
| 3 | [REST API и цепочки запросов](backend-request-flows.ru.md) | 42 операции, служебные URL, 18 действий и JSON. |
| 4 | [База и безопасность](backend-database-and-security.ru.md) | ER-диаграмма, LINQ, транзакции, миграции и полный lifecycle токенов. |
| 5 | [Telemetry, Engine и Vision](backend-focus-engine.ru.md) | Реальные thresholds, числовые примеры, согласия и пределы обработки. |
| 6 | [Тесты и развёртывание](backend-testing-and-deployment.ru.md) | Имена и смысл тестов, Coverlet, cache, real Render и CI/CD. |
| 7 | [64 вопроса и ответы](backend-defense-qa.ru.md) | Прогон с ростом сложности, включая возражения эксперта. |

## На каких фактах построено пособие

- **Реализация** сверена по исходникам `3a1a3a505f21b37c38330073bd4159c22a998625`; `main` и `origin/main` совпадали. Существующие локальные правки сохранены. Когда релевантная документация отличается от исходника, описание опирается на код. [GitHub commit](https://github.com/arteomponomarev/FOCUS-ASSISTANT/commit/3a1a3a505f21b37c38330073bd4159c22a998625)
- **Локальные тесты** имеют историческое доказательство Stage 4: сверены TRX, пересчитан Coverlet. Нового прогона с миграциями не проводилось. [Evidence](backend-testing-and-deployment.ru.md)
- **Публичная проверка** read-only GET подтвердила 200 health, release SHA `e9e7b3c22d8529dd72ae480610afc8ad4484fec1`. Исторические smoke/redeploy и восемь облачных миграций описаны отдельно. [Release](https://focus-assistant-5rnu.onrender.com/health/release) · [Smoke](../submission/stage4-cloud.md)
- **CI/CD** GitHub API показал четыре success на release SHA и HEAD, deployment workflow — 0 runs. Пользовательские данные, секреты и облачные настройки в этой работе не менялись. [CI/CD evidence](../submission/stage4-cicd.md)
- **Пределы.** Работа физической камеры, отрисовка Windows Avatar и долговременная доступность Free cloud заново не проверялись. Облачные тесты и сравнение с OULAD следует объяснять по их фактическому объёму. [Engine и Vision](backend-focus-engine.ru.md)

**Контроль перед встречей.** Произнеси [60-секундное вступление](backend-complete-study-guide.ru.md#60-секунд), выполни [10-минутный прогон](backend-complete-study-guide.ru.md#10-минут-демонстрации) и выбери пять вопросов из продвинутого раздела. Держи локальный OpenAPI, test report и доказательство production SHA открытыми отдельно.
