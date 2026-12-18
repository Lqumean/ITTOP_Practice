# Задача #723 — Проектирование автономной схемы БД модуля чатов и входного контракта пользователя

> **Статус на 16.12.2026:** автономный проект схемы и контракта до согласования с командой `Echo` и преподавателем. Финальное утверждение и развёртывание БД — на КТ №1 (`17.12.2026`).

---

## 1. Принцип разграничения данных (`Users` vs модуль `India`)
* Таблица пользователей **`Users`** принадлежит модулю `Echo` (общая база **TOP Workspace**).
* Модуль `India` **не создаёт собственную таблицу пользователей** — все ссылки на авторов сообщений, создателей чатов и участников (`CreatedByUserId`, `UserId`, `SenderUserId`) выполняются через внешние ключи (`FOREIGN KEY`) на `Users(UserId)`.
* Если на момент автономной отладки в `17.12` таблица `Users` от `Echo` ещё не развёрнута в общей БД, в тестовом стенде допускается временная stub-таблица `Users` для проверки FK, которая не попадает в продакшн-скрипт общей БД.

---

## 2. Предварительная ER-диаграмма (проект от 16.12)

```mermaid
erDiagram
    USERS_ECHO {
        int UserId PK
        nvarchar Login
        nvarchar DisplayName
        bit IsActive
    }

    CHATS {
        int ChatId PK
        varchar ChatType "Direct | Team | Corporate"
        nvarchar Title "NULL для Direct"
        int TeamId "NULL, FK при наличии Teams"
        int CreatedByUserId FK
        datetime2 CreatedAt
    }

    CHAT_MEMBERS {
        int ChatId PK,FK
        int UserId PK,FK
        varchar MemberRole "Member | Admin"
        datetime2 JoinedAt
    }

    MESSAGES {
        bigint MessageId PK
        int ChatId FK
        int SenderUserId FK
        nvarchar Content
        datetime2 SentAt
    }

    MESSAGE_READ_STATUSES {
        bigint MessageId PK,FK
        int UserId PK,FK
        bit IsRead
        datetime2 ReadAt "NULL пока IsRead = 0"
    }

    USERS_ECHO ||--o{ CHATS : "creates"
    USERS_ECHO ||--o{ CHAT_MEMBERS : "participates"
    CHATS ||--o{ CHAT_MEMBERS : "has members"
    CHATS ||--o{ MESSAGES : "contains"
    USERS_ECHO ||--o{ MESSAGES : "sends"
    MESSAGES ||--o{ MESSAGE_READ_STATUSES : "read tracking"
    USERS_ECHO ||--o{ MESSAGE_READ_STATUSES : "reads"
```

---

## 3. Описание таблиц и ограничений целостности

### 3.1. `Chats` — чаты системы
| Поле | Тип (предв.) | Ограничения | Назначение |
|---|---|---|---|
| `ChatId` | `INT IDENTITY(1,1)` | `PK` | Уникальный идентификатор чата |
| `ChatType` | `VARCHAR(20)` | `NOT NULL`, `CHECK (ChatType IN ('Direct', 'Team', 'Corporate'))` | Тип чата: личный, командный, общий корпоративный |
| `Title` | `NVARCHAR(150)` | `NULL` (обязателен для `Team`/`Corporate`) | Название группового/корпоративного чата |
| `TeamId` | `INT` | `NULL` | Идентификатор команды (для типа `Team`, согласуется со схемой команд) |
| `CreatedByUserId` | `INT` | `NOT NULL`, `FK -> Users(UserId)` | Пользователь, создавший чат |
| `CreatedAt` | `DATETIME2` | `NOT NULL`, `DEFAULT SYSUTCDATETIME()` | Дата и время создания (UTC) |

**Правило для `Direct`:** между двумя пользователями `A` и `B` должен существовать максимум один активный чат типа `Direct` (контролируется на уровне запроса/сервиса перед созданием).

### 3.2. `ChatMembers` — участники чатов
| Поле | Тип (предв.) | Ограничения | Назначение |
|---|---|---|---|
| `ChatId` | `INT` | `PK (часть 1)`, `FK -> Chats(ChatId) ON DELETE CASCADE` | Чат |
| `UserId` | `INT` | `PK (часть 2)`, `FK -> Users(UserId)` | Пользователь из общей таблицы `Users` |
| `MemberRole` | `VARCHAR(20)` | `NOT NULL`, `CHECK (MemberRole IN ('Member', 'Admin'))`, `DEFAULT 'Member'` | Роль участника в чате |
| `JoinedAt` | `DATETIME2` | `NOT NULL`, `DEFAULT SYSUTCDATETIME()` | Дата добавления в чат |

**Инвариант:** составной `PRIMARY KEY (ChatId, UserId)` исключает повторное добавление одного пользователя в тот же чат.

### 3.3. `Messages` — сообщения
| Поле | Тип (предв.) | Ограничения | Назначение |
|---|---|---|---|
| `MessageId` | `BIGINT IDENTITY(1,1)` | `PK` | Уникальный идентификатор сообщения |
| `ChatId` | `INT` | `NOT NULL`, `FK -> Chats(ChatId) ON DELETE CASCADE` | Чат, в который отправлено сообщение |
| `SenderUserId` | `INT` | `NOT NULL`, `FK -> Users(UserId)` | Автор сообщения |
| `Content` | `NVARCHAR(2000)` | `NOT NULL`, `CHECK (LEN(LTRIM(RTRIM(Content))) > 0)` | Текст сообщения (запрет пустых сообщений) |
| `SentAt` | `DATETIME2` | `NOT NULL`, `DEFAULT SYSUTCDATETIME()` | Дата и время отправки (UTC) |

**Индекс:** `IX_Messages_ChatId_SentAt` на `(ChatId, SentAt, MessageId)` для быстрой загрузки ленты и последнего сообщения.

### 3.4. `MessageReadStatuses` — статусы прочтения сообщений
| Поле | Тип (предв.) | Ограничения | Назначение |
|---|---|---|---|
| `MessageId` | `BIGINT` | `PK (часть 1)`, `FK -> Messages(MessageId) ON DELETE CASCADE` | Сообщение |
| `UserId` | `INT` | `PK (часть 2)`, `FK -> Users(UserId)` | Получатель, для которого отслеживается прочтение |
| `IsRead` | `BIT` | `NOT NULL`, `DEFAULT 0` | `0` — не прочитано, `1` — прочитано |
| `ReadAt` | `DATETIME2` | `NULL` | Дата и время прочтения (`NULL`, если `IsRead = 0`) |

**Заметка по бизнес-логике:** при отправке сообщения в чат для всех участников чата из `ChatMembers`, кроме отправителя (`UserId <> SenderUserId`), создаются записи со статусом `IsRead = 0` (или хранится отметка непрочитанных на основе отсутствия `IsRead = 1`). Явное создание/обновление строк в `MessageReadStatuses` даёт прозрачный и лёгкий подсчёт непрочитанных для каждого пользователя.

---

## 4. Входной контракт пользователя (`Echo ↔ India`)

Команда `India` ожидает от модуля **`Echo`** (или общего слоя авторизации **TOP Workspace**) следующие данные и операции (описаны в C#-виде в [`../contracts/ChatContracts.cs`](../contracts/ChatContracts.cs)):

1. **Контекст текущего пользователя** (передаётся при открытии модуля чатов после входа):
   * `UserId` — устойчивый идентификатор пользователя (`int` / `long` — уточнить с `Echo`);
   * `Login` — уникальный логин;
   * `DisplayName` — ФИО / отображаемое имя для UI;
   * `IsActive` — статус учётной записи (заблокированный пользователь не может отправлять сообщения).
2. **Провайдер списка пользователей (`IUserDirectoryProvider`):**
   * `GetActiveUsersAsync()` — получение списка активных пользователей (`UserId`, `Login`, `DisplayName`, `IsActive`) для поиска собеседника и выбора участников группового чата.
   * `GetUserByIdAsync(userId)` — получение данных конкретного пользователя (например, автора в истории чата, если в БД хранится только `UserId`).
   * `GetTeamMemberIdsAsync(teamId)` *(опционально при интеграции с командами)* — состав участников команды для автоматического наполнения чата `Team`.

### Чек-лист вопросов для согласования с `Echo` перед КТ №1 (`17.12`)
- [ ] Точное имя таблицы пользователей в общей БД (`Users` или другое) и имена столбцов (`UserId`, `Login`, `FullName`/`DisplayName`, `IsActive`).
- [ ] Тип данных `UserId` (`INT`, `BIGINT` или `UNIQUEIDENTIFIER`).
- [ ] Наличие таблицы команд (`Teams` / `TeamMembers`), если `TeamId` в `Chats` должен иметь внешний ключ.
- [ ] Выбранная СУБД (SQL Server / PostgreSQL) и способ передачи строки подключения в WPF-модули.
