-- ============================================================================
-- ЧЕРНОВОЙ SQL-ШАБЛОН (16.12.2026, задача #725 / #723)
-- Модуль 4.2 «India»: личные и групповые чаты (TOP Workspace)
-- ВНИМАНИЕ: Перед развёртыванием на КТ №1 (17.12.2026) необходимо:
--   1) сверить с командой Echo точное имя таблицы пользователей (Users) и тип UserId;
--   2) уточнить СУБД (MS SQL Server / PostgreSQL) и схему (dbo / public);
--   3) при наличии таблицы Teams добавить внешний ключ на Chats(TeamId).
-- ============================================================================

-- 1. Таблица чатов (Direct | Team | Corporate)
CREATE TABLE dbo.Chats (
    ChatId          INT IDENTITY(1,1) NOT NULL,
    ChatType        VARCHAR(20)       NOT NULL,
    Title           NVARCHAR(150)     NULL,
    TeamId          INT               NULL,
    CreatedByUserId INT               NOT NULL,
    CreatedAt       DATETIME2(0)      NOT NULL CONSTRAINT DF_Chats_CreatedAt DEFAULT (SYSUTCDATETIME()),

    CONSTRAINT PK_Chats PRIMARY KEY (ChatId),
    CONSTRAINT CK_Chats_ChatType CHECK (ChatType IN ('Direct', 'Team', 'Corporate')),
    CONSTRAINT CK_Chats_TitleRequiredForGroup CHECK (
        ChatType = 'Direct' OR (Title IS NOT NULL AND LEN(LTRIM(RTRIM(Title))) > 0)
    ),
    CONSTRAINT FK_Chats_CreatedByUser FOREIGN KEY (CreatedByUserId) REFERENCES dbo.Users (UserId)
);
GO

-- 2. Таблица участников чата (ссылка на общую таблицу Users без дублирования)
CREATE TABLE dbo.ChatMembers (
    ChatId     INT          NOT NULL,
    UserId     INT          NOT NULL,
    MemberRole VARCHAR(20)  NOT NULL CONSTRAINT DF_ChatMembers_Role DEFAULT ('Member'),
    JoinedAt   DATETIME2(0) NOT NULL CONSTRAINT DF_ChatMembers_JoinedAt DEFAULT (SYSUTCDATETIME()),

    CONSTRAINT PK_ChatMembers PRIMARY KEY (ChatId, UserId),
    CONSTRAINT CK_ChatMembers_Role CHECK (MemberRole IN ('Member', 'Admin')),
    CONSTRAINT FK_ChatMembers_Chat FOREIGN KEY (ChatId) REFERENCES dbo.Chats (ChatId) ON DELETE CASCADE,
    CONSTRAINT FK_ChatMembers_User FOREIGN KEY (UserId) REFERENCES dbo.Users (UserId)
);
GO

CREATE INDEX IX_ChatMembers_UserId ON dbo.ChatMembers (UserId);
GO

-- 3. Таблица сообщений
CREATE TABLE dbo.Messages (
    MessageId    BIGINT IDENTITY(1,1) NOT NULL,
    ChatId       INT                  NOT NULL,
    SenderUserId INT                  NOT NULL,
    Content      NVARCHAR(2000)       NOT NULL,
    SentAt       DATETIME2(3)         NOT NULL CONSTRAINT DF_Messages_SentAt DEFAULT (SYSUTCDATETIME()),

    CONSTRAINT PK_Messages PRIMARY KEY (MessageId),
    CONSTRAINT CK_Messages_ContentNotEmpty CHECK (LEN(LTRIM(RTRIM(Content))) > 0),
    CONSTRAINT FK_Messages_Chat FOREIGN KEY (ChatId) REFERENCES dbo.Chats (ChatId) ON DELETE CASCADE,
    CONSTRAINT FK_Messages_SenderUser FOREIGN KEY (SenderUserId) REFERENCES dbo.Users (UserId)
);
GO

CREATE INDEX IX_Messages_ChatId_SentAt ON dbo.Messages (ChatId, SentAt, MessageId);
GO

-- 4. Таблица статусов прочтения сообщений
CREATE TABLE dbo.MessageReadStatuses (
    MessageId BIGINT       NOT NULL,
    UserId    INT          NOT NULL,
    IsRead    BIT          NOT NULL CONSTRAINT DF_MessageReadStatuses_IsRead DEFAULT (0),
    ReadAt    DATETIME2(3) NULL,

    CONSTRAINT PK_MessageReadStatuses PRIMARY KEY (MessageId, UserId),
    CONSTRAINT CK_MessageReadStatuses_ReadAtConsistency CHECK (
        (IsRead = 0 AND ReadAt IS NULL) OR (IsRead = 1 AND ReadAt IS NOT NULL)
    ),
    CONSTRAINT FK_MessageReadStatuses_Message FOREIGN KEY (MessageId) REFERENCES dbo.Messages (MessageId) ON DELETE CASCADE,
    CONSTRAINT FK_MessageReadStatuses_User FOREIGN KEY (UserId) REFERENCES dbo.Users (UserId)
);
GO

CREATE INDEX IX_MessageReadStatuses_UserId_IsRead ON dbo.MessageReadStatuses (UserId, IsRead) INCLUDE (MessageId);
GO
