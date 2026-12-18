-- ============================================================================
-- КТ №1 (17.12.2026) — ТЕСТОВЫЕ ДАННЫЕ (SEED) МОДУЛЯ INDIA
-- Запускается после sql/02_create_schema_final.sql
-- ============================================================================

SET NOCOUNT ON;

-- 1. Тестовые пользователи (добавляются только при отсутствии логинов)
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Login = N'k.ivanov')
    INSERT INTO dbo.Users (Login, DisplayName, IsActive) VALUES (N'k.ivanov', N'Иванов Кирилл', 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Login = N'm.mustafaev')
    INSERT INTO dbo.Users (Login, DisplayName, IsActive) VALUES (N'm.mustafaev', N'Мустафаев Максим', 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Login = N'a.gossen')
    INSERT INTO dbo.Users (Login, DisplayName, IsActive) VALUES (N'a.gossen', N'Госсен Александр', 1);

DECLARE @KirillId INT = (SELECT UserId FROM dbo.Users WHERE Login = N'k.ivanov');
DECLARE @MaximId  INT = (SELECT UserId FROM dbo.Users WHERE Login = N'm.mustafaev');
DECLARE @AlexId   INT = (SELECT UserId FROM dbo.Users WHERE Login = N'a.gossen');

-- 2. Если чатов ещё нет — создаём 3 типа чатов (Direct, Team, Corporate)
IF NOT EXISTS (SELECT 1 FROM dbo.Chats)
BEGIN
    DECLARE @DirectChatId INT;
    DECLARE @TeamChatId   INT;
    DECLARE @CorpChatId   INT;

    -- Личный чат 1-на-1 (Кирилл <-> Максим)
    INSERT INTO dbo.Chats (ChatType, Title, TeamId, CreatedByUserId)
    VALUES ('Direct', NULL, NULL, @KirillId);
    SET @DirectChatId = SCOPE_IDENTITY();

    INSERT INTO dbo.ChatMembers (ChatId, UserId, MemberRole) VALUES
        (@DirectChatId, @KirillId, 'Member'),
        (@DirectChatId, @MaximId,  'Member');

    -- Командный чат команды India
    INSERT INTO dbo.Chats (ChatType, Title, TeamId, CreatedByUserId)
    VALUES ('Team', N'Команда India (9/3-РПО-24/2)', 1, @KirillId);
    SET @TeamChatId = SCOPE_IDENTITY();

    INSERT INTO dbo.ChatMembers (ChatId, UserId, MemberRole) VALUES
        (@TeamChatId, @KirillId, 'Admin'),
        (@TeamChatId, @MaximId,  'Member'),
        (@TeamChatId, @AlexId,   'Member');

    -- Общий корпоративный чат
    INSERT INTO dbo.Chats (ChatType, Title, TeamId, CreatedByUserId)
    VALUES ('Corporate', N'Общий чат TOP Workspace', NULL, @KirillId);
    SET @CorpChatId = SCOPE_IDENTITY();

    INSERT INTO dbo.ChatMembers (ChatId, UserId, MemberRole) VALUES
        (@CorpChatId, @KirillId, 'Admin'),
        (@CorpChatId, @MaximId,  'Member'),
        (@CorpChatId, @AlexId,   'Member');

    -- 3. Тестовые сообщения
    DECLARE @Msg1 BIGINT, @Msg2 BIGINT, @Msg3 BIGINT, @Msg4 BIGINT;

    INSERT INTO dbo.Messages (ChatId, SenderUserId, Content)
    VALUES (@DirectChatId, @KirillId, N'Привет! Проверь, пожалуйста, структуру таблиц для КТ №1.');
    SET @Msg1 = SCOPE_IDENTITY();

    INSERT INTO dbo.Messages (ChatId, SenderUserId, Content)
    VALUES (@DirectChatId, @MaximId, N'Привет! Посмотрел, связи PK/FK сходятся.');
    SET @Msg2 = SCOPE_IDENTITY();

    INSERT INTO dbo.Messages (ChatId, SenderUserId, Content)
    VALUES (@TeamChatId, @KirillId, N'Команда India, схема БД готова к тестированию.');
    SET @Msg3 = SCOPE_IDENTITY();

    INSERT INTO dbo.Messages (ChatId, SenderUserId, Content)
    VALUES (@CorpChatId, @AlexId, N'Всем добрый день! Общий чат TOP Workspace запущен.');
    SET @Msg4 = SCOPE_IDENTITY();

    -- 4. Статусы прочтения
    INSERT INTO dbo.MessageReadStatuses (MessageId, UserId, IsRead, ReadAt) VALUES
        (@Msg1, @MaximId,  1, SYSUTCDATETIME()),
        (@Msg2, @KirillId, 0, NULL),
        (@Msg3, @MaximId,  1, SYSUTCDATETIME()),
        (@Msg3, @AlexId,   0, NULL),
        (@Msg4, @KirillId, 0, NULL),
        (@Msg4, @MaximId,  0, NULL);
END;
GO

-- 5. Проверочные выборки для скриншота КТ №1
SELECT 'Users' AS TableName, COUNT(*) AS RowCount FROM dbo.Users
UNION ALL SELECT 'Chats', COUNT(*) FROM dbo.Chats
UNION ALL SELECT 'ChatMembers', COUNT(*) FROM dbo.ChatMembers
UNION ALL SELECT 'Messages', COUNT(*) FROM dbo.Messages
UNION ALL SELECT 'MessageReadStatuses', COUNT(*) FROM dbo.MessageReadStatuses;

SELECT c.ChatId, c.ChatType, c.Title, u.DisplayName AS Sender, m.Content, m.SentAt
FROM dbo.Messages m
JOIN dbo.Chats c ON c.ChatId = m.ChatId
JOIN dbo.Users u ON u.UserId = m.SenderUserId
ORDER BY m.ChatId, m.SentAt;
GO
