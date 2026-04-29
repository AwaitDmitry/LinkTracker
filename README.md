# LinkTracker

<p align="center">
  <img alt=".NET" src="https://img.shields.io/badge/.NET-9.0-512BD4?style=for-the-badge&logo=dotnet">
  <img alt="ASP.NET Core" src="https://img.shields.io/badge/ASP.NET_Core-Web_API-512BD4?style=for-the-badge&logo=dotnet">
  <img alt="gRPC" src="https://img.shields.io/badge/gRPC-transport-244c5a?style=for-the-badge&logo=grpc">
  <img alt="PostgreSQL" src="https://img.shields.io/badge/PostgreSQL-17-4169E1?style=for-the-badge&logo=postgresql&logoColor=white">
  <img alt="Apache Kafka" src="https://img.shields.io/badge/Apache_Kafka-async-231F20?style=for-the-badge&logo=apachekafka&logoColor=white">
  <img alt="Docker" src="https://img.shields.io/badge/Docker-ready-2496ED?style=for-the-badge&logo=docker&logoColor=white">
</p>

**LinkTracker** - агрегатор обновлений от веб-ресурсов, который собирает события из GitHub, Stack Overflow и других источников в одном Telegram-боте.  
Проект решает проблему фрагментации уведомлений: вместо ручной проверки страниц пользователь подписывается на ссылки и получает новые события в Telegram.

Проект находится в активной разработке. Сейчас реализованы два сервиса: `Bot` и `Scrapper`; `AI Agent` и кэширование запланированы на следующие этапы.

## Содержание

- [Возможности](#возможности)
- [Архитектура](#архитектура)
- [Стек технологий](#стек-технологий)
- [Структура проекта](#структура-проекта)
- [Быстрый старт](#быстрый-старт)
- [API](#api)
- [Конфигурация](#конфигурация)
- [Тестирование](#тестирование)
- [Roadmap](#roadmap)

## Возможности

- Telegram-бот с командами `/start`, `/help`, `/track`, `/untrack`, `/list`, `/cancel`.
- Отслеживание GitHub-репозиториев и Stack Overflow-вопросов.
- Периодическая проверка ссылок через Quartz scheduler.
- Синхронная коммуникация между сервисами через HTTP или gRPC.
- Асинхронная доставка уведомлений через Apache Kafka.
- Outbox в `Scrapper` для гарантированной публикации событий.
- Inbox в `Bot` для идемпотентной обработки входящих Kafka-сообщений.
- DLQ topic для сообщений, которые не удалось обработать.
- Retry-политики с настраиваемой задержкой для Outbox и Inbox.
- Переключаемый доступ к БД: `EF Core` или `Dapper`.
- Автоматическое применение SQL migrations при старте сервисов с помоью `Evolve`.
- Docker Compose окружение: PostgreSQL, Kafka cluster из 3 брокеров, Kafka UI, Bot, Scrapper.
- Unit и integration tests с xUnit, NSubstitute, Testcontainers.

### Поддерживаемые источники

| Источник | Что отслеживается | Формат ссылки |
| --- | --- | --- |
| GitHub | Новые issues и pull requests | `https://github.com/{owner}/{repo}` |
| Stack Overflow | Новые answers и comments | `https://stackoverflow.com/questions/{id}/...` |

## Архитектура

```mermaid
flowchart LR
    User[Telegram user] --> Telegram[Telegram Bot API]
    Telegram --> Bot[LinkTracker.Bot]

    Bot <-->|HTTP or gRPC| Scrapper[LinkTracker.Scrapper]
    Bot --> BotDb[(PostgreSQL schema: bot)]

    Scrapper --> Db[(PostgreSQL)]
    Scrapper --> GitHub[GitHub API]
    Scrapper --> StackOverflow[Stack Overflow API]

    Scrapper --> Outbox[(outbox_messages)]
    Outbox -->|Outbox dispatcher| Kafka[(Kafka topic<br/>linktracker.scrapper.link.updated)]
    Kafka -->|Kafka consumer| Inbox[(bot.inbox_messages)]
    Inbox -->|Inbox dispatcher| Bot
    Bot --> Dlq[(Kafka DLQ<br/>linktracker.bot.link.updated.dlq)]
```

### Сервисы

| Сервис | Назначение                                                                                                             |
| --- |------------------------------------------------------------------------------------------------------------------------|
| `LinkTracker.Bot` | Telegram polling, обработка команд, отправка уведомлений, REST `/updates`, gRPC `BotUpdatesService`, Kafka Inbox, DLQ. |
| `LinkTracker.Scrapper` | REST/gRPC API для управления подписками, Quartz job для проверки ссылок, взаимодействие с внешними API.                |
| `AI Agent Service` | Not Implemented                                                                                                        |

## Стек технологий

| Направление        | Технологии                                      |
|--------------------|-------------------------------------------------|
| Runtime            | .NET 9, C#                                      |
| Web API            | ASP.NET Core Controllers                        |
| Transport          | HTTP, gRPC, Stub mode                           |
| Telegram           | Telegram.Bot                                    |
| Scheduler          | Quartz                                          |
| База данных        | PostgreSQL 17                                   |
| Persistence        | Entity Framework Core 9, Dapper                 |
| Migrations         | Evolve, SQL migrations                          |
| Messaging          | Apache Kafka - KRaft cluster                    |
| Reliability        | Outbox, Inbox, idempotency keys, retry, DLQ     |
| Result/Error model | CSharpFunctionalExtensions + shared error model |
| Тестирование       | xUnit, NSubstitute, Testcontainers              |
| Инфраструктура     | Docker, Docker Compose, GitLab CI               |

## Структура проекта

| Проект | Назначение                                                                  |
| --- |-----------------------------------------------------------------------------|
| `LinkTracker.Bot` | Telegram-бот, команды, прием обновлений, Inbox/DLQ, миграции bot-схемы.     |
| `LinkTracker.Scrapper` | Web host Scrapper-сервиса, controllers, gRPC, Quartz job.                   |
| `LinkTracker.Scrapper.Application` | Use cases, сервисы сканирования ссылок, Outbox dispatching, политики retry. |
| `LinkTracker.Scrapper.Domain` | Доменные модели.                                                            |
| `LinkTracker.Scrapper.Infrastructure.EF` | EF Core-репозитории.                                                        |
| `LinkTracker.Scrapper.Infrastructure.Dapper` | Dapper-репозитории.                                                         |
| `LinkTracker.Scrapper.Infrastructure.Migrations` | SQL migrations для основной схемы Scrapper.                                 |
| `LinkTracker.Scrapper.Infrastructure.ExternalSources` | Клиенты GitHub и Stack Overflow.                                            |
| `LinkTracker.Scrapper.Infrastructure.Messaging.Kafka` | Kafka producer, настройки публикации событий.                               |
| `LinkTracker.Scrapper.Infrastructure.Delivery.Bot` | HTTP/gRPC клиенты для доставки уведомлений в Bot.                           |
| `LinkTracker.Shared` | Общие contracts, protobuf`s, модели ошибок.                                 |
| `LinkTracker.Tests` | Unit и integration tests.                                                   |

## Быстрый старт

### Требования

- .NET SDK 9.0
- Docker и Docker Compose
- Telegram Bot token

### 1. Подготовить переменные окружения

```powershell
Copy-Item .env.example .env
```

Минимально нужно указать:

```dotenv
Bot__Token=YOUR_TELEGRAM_BOT_TOKEN
ScrapperClient__SecretToken=superpupersecret
BotClient__SecretToken=superpupersecret
```

Токены GitHub и StackExchange необязательны, но помогут не упирется в лимиты.

### 2. Запустить весь контур в Docker

```powershell
docker compose up -d --build
```

После старта будут доступны:

| Компонент | URL |
| --- | --- |
| Kafka UI | `http://localhost:8080` |
| Scrapper HTTP | `http://localhost:8081` |
| Scrapper gRPC | `http://localhost:8082` |
| Bot HTTP | `http://localhost:5205` |
| Bot gRPC | `http://localhost:5206` |
| PostgreSQL | `localhost:5432` |

Сервисы применяют migrations при запуске. Kafka topics создаются контейнером `kafka-topic-init`.

## API

HTTP и gRPC вызовы между сервисами защищаются заголовком `X-Secret-Token`, если secret token задан в конфигурации.

### Scrapper Service

| Метод | Endpoint | Описание |
| --- | --- | --- |
| `POST` | `/tg-chat/{id}` | Регистрация Telegram-чата |
| `DELETE` | `/tg-chat/{id}` | Удаление Telegram-чата и его подписок |
| `GET` | `/links` | Получение ссылок чата. Требует header `Tg-Chat-Id` |
| `POST` | `/links` | Добавление ссылки. Требует header `Tg-Chat-Id` |
| `DELETE` | `/links` | Удаление ссылки. Требует header `Tg-Chat-Id` |

### Bot Service

| Метод | Endpoint | Описание |
| --- | --- | --- |
| `POST` | `/updates` | Прием обновления от Scrapper при синхронной доставке |

### gRPC

| Service | Методы |
| --- | --- |
| `ScrapperService` | `RegisterChat`, `DeleteChat`, `GetLinks`, `AddLink`, `RemoveLink` |
| `BotUpdatesService` | `SendUpdate` |

## Telegram команды

| Команда | Назначение |
| --- | --- |
| `/start` | Зарегистрировать чат и начать работу |
| `/help` | Показать список доступных команд |
| `/track` | Начать интерактивное добавление ссылки и тегов |
| `/untrack <link>` | Удалить ссылку из отслеживания |
| `/list` | Показать все отслеживаемые ссылки |
| `/list <tag>` | Показать ссылки с конкретным тегом |
| `/cancel` | Отменить текущий ввод |

## Конфигурация

| Переменная | Назначение |
| --- | --- |
| `Bot__Token` | Telegram Bot token. |
| `Database__ConnectionString` | Подключение Scrapper к PostgreSQL |
| `BotServiceDatabase__ConnectionString` | Подключение Bot к PostgreSQL для Inbox |
| `BotServiceDatabase__Schema` | Схема для таблицы `inbox_messages`, по умолчанию `bot` |
| `Database__AccessType` | Реализация репозиториев Scrapper: `Orm` или `Sql` |
| `ScrapperClient__TransportMode` | Как Bot обращается к Scrapper: `Http`, `Grpc`, `Stub` |
| `BotClient__TransportMode` | Как Scrapper отправляет обновления: `Http`, `Grpc`, `Stub`, `DirectKafka`, `OutboxKafka` |
| `Scheduler__IntervalSeconds` | Интервал проверки ссылок |
| `Scheduler__BatchSize` | Размер batch для проверки ссылок |
| `Scheduler__MaxDegreeOfParallelism` | Параллелизм проверки batch |
| `Messaging__Kafka__Topic` | Topic обновлений от Scrapper |
| `Messaging__KafkaConsumer__Topic` | Topic, который читает Bot |
| `Messaging__KafkaDlq__Topic` | DLQ topic для невалидных или исчерпавших retry сообщений |
| `ExternalApi__GitHub__Token` | GitHub token для внешнего API |
| `ExternalApi__StackExchange__Key` | StackExchange key для внешнего API |

## Тестирование

Запуск unit-тестов:

```powershell
dotnet test --filter "Category!=Integration"
```

Запуск integration-тестов:

```powershell
dotnet test --filter "Category=Integration"
```

Integration tests используют Testcontainers для PostgreSQL/Kafka.

## Roadmap

- Добавить кэширование для частых запросов и списков подписок.
- Выделить `AI Agent Service` для суммаризации, фильтрации и группировки обновлений.
- Добавить мониторинг, метрики и dashboards.
- Подготовить production-ready deployment.
- Расширить список источников: Reddit, YouTube и другие веб-ресурсы.
