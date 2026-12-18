-- ============================================================================
-- КТ №1 (17.12.2026) — ФИНАЛЬНЫЙ SQL-СКРИПТ СОЗДАНИЯ СХЕМЫ МОДУЛЯ INDIA
-- Модуль 4.2 «Личные и групповые чаты» (TOP Workspace)
-- СУБД: MS SQL Server 2019+ / LocalDB
-- Скрипт идемпотентен: его можно безопасно запускать повторно.
-- ============================================================================

-- 0. Автономная заглушка dbo.Users (создаётся ТОЛЬКО если нет таблицы Echo)
IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users (
        UserId      INT IDENTITY(1,1) NOT NULL,
        Login       NVARCHAR(64)      NOT NULL,
        DisplayName NVARCHAR(150)     NOT NULL,
        IsActive    BIT               NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),

        CONSTRAINT PK_Users PRIMARY KEY (UserId),
        CONSTRAINT UQ_Users_Login UNIQUE (Login)
    );
END;
GO

-- 1. Таблица чатов (Direct | Team | Corporate)
IF OBJECT_ID(N'dbo.Chats', N'U') IS NULL
BEGIN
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
END;
GO

-- 2. Таблица участников чата
IF OBJECT_ID(N'dbo.ChatMembers', N'U') IS NULL
BEGIN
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

    CREATE INDEX IX_ChatMembers_UserId ON dbo.ChatMembers (UserId);
END;
GO

-- 3. Таблица сообщений
IF OBJECT_ID(N'dbo.Messages', N'U') IS NULL
BEGIN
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

    CREATE INDEX IX_Messages_ChatId_SentAt ON dbo.Messages (ChatId, SentAt, MessageId);
END;
GO

-- 4. Таблица статусов прочтения сообщений
IF OBJECT_ID(N'dbo.MessageReadStatuses', N'U') IS NULL
BEGIN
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

    CREATE INDEX IX_MessageReadStatuses_UserId_IsRead ON dbo.MessageReadStatuses (UserId, IsRead) INCLUDE (MessageId);
END;
GO
