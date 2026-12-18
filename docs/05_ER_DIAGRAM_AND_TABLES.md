# КТ №1 (17.12.2026) — Финальная ER-диаграмма и описание таблиц БД модуля `India`

Модуль **4.2 «Личные и групповые чаты»** (`TOP Workspace`, команда `India`).
Целевая СУБД: **MS SQL Server** (совместимо с `SQL Server 2019+` / `LocalDB`).

## 1. ER-диаграмма

```mermaid
erDiagram
    Users ||--o{ Chats : "создаёт (CreatedByUserId)"
    Users ||--o{ ChatMembers : "участвует (UserId)"
    Users ||--o{ Messages : "отправляет (SenderUserId)"
    Users ||--o{ MessageReadStatuses : "читает (UserId)"
    Chats ||--o{ ChatMembers : "содержит (ChatId)"
    Chats ||--o{ Messages : "хранит (ChatId)"
    Messages ||--o{ MessageReadStatuses : "отмечается (MessageId)"

    Users {
        int UserId PK "Внешняя таблица модуля Echo"
        nvarchar Login "Уникальный логин"
        nvarchar DisplayName "ФИО / отображаемое имя"
        bit IsActive "Статус учётной записи"
    }

    Chats {
        int ChatId PK "IDENTITY(1,1)"
        varchar ChatType "Direct | Team | Corporate"
        nvarchar Title "NULL для Direct, NOT NULL для групп"
        int TeamId "NULL или ID команды"
        int CreatedByUserId FK "Users(UserId)"
        datetime2 CreatedAt "UTC"
    }

    ChatMembers {
        int ChatId PK, FK "Chats(ChatId), ON DELETE CASCADE"
        int UserId PK, FK "Users(UserId)"
        varchar MemberRole "Member | Admin"
        datetime2 JoinedAt "UTC"
    }

    Messages {
        bigint MessageId PK "IDENTITY(1,1)"
        int ChatId FK "Chats(ChatId), ON DELETE CASCADE"
        int SenderUserId FK "Users(UserId)"
        nvarchar Content "1..2000 символов, не пустое"
        datetime2 SentAt "UTC, точность мс"
    }

    MessageReadStatuses {
        bigint MessageId PK, FK "Messages(MessageId), ON DELETE CASCADE"
        int UserId PK, FK "Users(UserId)"
        bit IsRead "0 = не прочитано, 1 = прочитано"
        datetime2 ReadAt "NULL при IsRead=0, UTC при IsRead=1"
    }
```

## 2. Описание таблиц и ограничений

### 2.1. `dbo.Chats`
Хранит все чаты системы: личные (`Direct`), командные (`Team`) и общий корпоративный (`Corporate`).

| Поле | Тип | Nullable | Описание и ограничения |
|---|---|---|---|
| `ChatId` | `INT IDENTITY(1,1)` | Нет | Первичный ключ (`PK_Chats`). |
| `ChatType` | `VARCHAR(20)` | Нет | Тип чата: `CHECK (ChatType IN ('Direct', 'Team', 'Corporate'))`. |
| `Title` | `NVARCHAR(150)` | Да | Название. Для `Team` и `Corporate` обязательно непустое (`CK_Chats_TitleRequiredForGroup`). |
| `TeamId` | `INT` | Да | Ссылка на команду (при появлении общей таблицы `Teams` добавляется `FK`). |
| `CreatedByUserId` | `INT` | Нет | Автор создания чата (`FK_Chats_CreatedByUser` → `dbo.Users(UserId)`). |
| `CreatedAt` | `DATETIME2(0)` | Нет | Дата/время создания в UTC (`DEFAULT SYSUTCDATETIME()`). |

### 2.2. `dbo.ChatMembers`
Связь многие-ко-многим между чатами и пользователями `Echo`.

| Поле | Тип | Nullable | Описание и ограничения |
|---|---|---|---|
| `ChatId` | `INT` | Нет | Часть составного PK и FK → `dbo.Chats(ChatId)` (`ON DELETE CASCADE`). |
| `UserId` | `INT` | Нет | Часть составного PK и FK → `dbo.Users(UserId)`. |
| `MemberRole` | `VARCHAR(20)` | Нет | Роль: `CHECK (MemberRole IN ('Member', 'Admin'))`, по умолчанию `'Member'`. |
| `JoinedAt` | `DATETIME2(0)` | Нет | Дата/время вступления в UTC (`DEFAULT SYSUTCDATETIME()`). |

Индекс: `IX_ChatMembers_UserId (UserId)` — быстрая выборка всех чатов пользователя.

### 2.3. `dbo.Messages`
Хранит историю сообщений.

| Поле | Тип | Nullable | Описание и ограничения |
|---|---|---|---|
| `MessageId` | `BIGINT IDENTITY(1,1)` | Нет | Первичный ключ (`PK_Messages`). |
| `ChatId` | `INT` | Нет | Чат-владелец (`FK_Messages_Chat` → `dbo.Chats(ChatId)`, `ON DELETE CASCADE`). |
| `SenderUserId` | `INT` | Нет | Автор (`FK_Messages_SenderUser` → `dbo.Users(UserId)`). |
| `Content` | `NVARCHAR(2000)` | Нет | Текст сообщения (`CK_Messages_ContentNotEmpty`). |
| `SentAt` | `DATETIME2(3)` | Нет | Время отправки в UTC (`DEFAULT SYSUTCDATETIME()`). |

Индекс: `IX_Messages_ChatId_SentAt (ChatId, SentAt, MessageId)` — быстрая загрузка истории чата по порядку.

### 2.4. `dbo.MessageReadStatuses`
Хранит статус прочтения каждого сообщения каждым получателем (работает одинаково для личных, командных и корпоративного чатов).

| Поле | Тип | Nullable | Описание и ограничения |
|---|---|---|---|
| `MessageId` | `BIGINT` | Нет | Часть составного PK и FK → `dbo.Messages(MessageId)` (`ON DELETE CASCADE`). |
| `UserId` | `INT` | Нет | Часть составного PK и FK → `dbo.Users(UserId)`. |
| `IsRead` | `BIT` | Нет | `0` — не прочитано, `1` — прочитано (`DEFAULT 0`). |
| `ReadAt` | `DATETIME2(3)` | Да | Время прочтения; `CK_MessageReadStatuses_ReadAtConsistency` гарантирует `NULL` при `IsRead = 0` и `NOT NULL` при `IsRead = 1`. |

Индекс: `IX_MessageReadStatuses_UserId_IsRead (UserId, IsRead) INCLUDE (MessageId)` — быстрый подсчёт непрочитанных.

## 3. Порядок запуска SQL-скриптов (КТ №1)
1. На общей серверной БД (где уже создана `dbo.Users` модуля `Echo`):
   * выполнить `sql/02_create_schema_final.sql`;
   * при необходимости тестового наполнения выполнить `sql/03_seed_test_data.sql` (блок создания заглушки `dbo.Users` автоматически пропускается, если таблица уже существует).
2. На чистой локальной БД / LocalDB:
   * выполнить `sql/02_create_schema_final.sql` (заранее создаст совместимую заглушку `dbo.Users`, если её нет);
   * выполнить `sql/03_seed_test_data.sql` — скрипт заполнит 3 пользователей, 3 типа чатов, переписку и статусы прочтения, а в конце выведет проверочные выборки.
