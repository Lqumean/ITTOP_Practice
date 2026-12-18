-- ============================================================================
-- ЧЕРНОВЫЕ ШАБЛОНЫ SQL-ЗАПРОСОВ (16.12.2026, задача #725)
-- Все запросы параметризованы под ADO.NET / Dapper.
-- Параметры: @CurrentUserId, @PeerUserId, @ChatId, @Content, @Limit
-- ============================================================================

-- 1. Получить список чатов текущего пользователя с последним сообщением и числом непрочитанных
SELECT
    c.ChatId,
    c.ChatType,
    c.Title,
    c.TeamId,
    lastMsg.Content AS LastMessageContent,
    lastMsg.SentAt  AS LastMessageSentAt,
    ISNULL(unread.UnreadCount, 0) AS UnreadCount
FROM dbo.Chats c
INNER JOIN dbo.ChatMembers cm
    ON cm.ChatId = c.ChatId
   AND cm.UserId = @CurrentUserId
OUTER APPLY (
    SELECT TOP (1) m.Content, m.SentAt
    FROM dbo.Messages m
    WHERE m.ChatId = c.ChatId
    ORDER BY m.SentAt DESC, m.MessageId DESC
) lastMsg
OUTER APPLY (
    SELECT COUNT(1) AS UnreadCount
    FROM dbo.MessageReadStatuses mrs
    INNER JOIN dbo.Messages m ON m.MessageId = mrs.MessageId
    WHERE m.ChatId = c.ChatId
      AND mrs.UserId = @CurrentUserId
      AND mrs.IsRead = 0
) unread
ORDER BY ISNULL(lastMsg.SentAt, c.CreatedAt) DESC, c.ChatId DESC;

-- 2. Найти существующий личный (Direct) чат между @CurrentUserId и @PeerUserId
SELECT TOP (1) c.ChatId
FROM dbo.Chats c
INNER JOIN dbo.ChatMembers m1 ON m1.ChatId = c.ChatId AND m1.UserId = @CurrentUserId
INNER JOIN dbo.ChatMembers m2 ON m2.ChatId = c.ChatId AND m2.UserId = @PeerUserId
WHERE c.ChatType = 'Direct';

-- 3. Загрузить историю сообщений выбранного чата (с ФИО отправителя из общей таблицы Users)
SELECT
    m.MessageId,
    m.ChatId,
    m.SenderUserId,
    u.DisplayName AS SenderDisplayName,
    m.Content,
    m.SentAt,
    ISNULL(mrs.IsRead, 1) AS IsReadByCurrentUser
FROM dbo.Messages m
INNER JOIN dbo.Users u
    ON u.UserId = m.SenderUserId
LEFT JOIN dbo.MessageReadStatuses mrs
    ON mrs.MessageId = m.MessageId
   AND mrs.UserId = @CurrentUserId
WHERE m.ChatId = @ChatId
  AND EXISTS (
      SELECT 1 FROM dbo.ChatMembers cm
      WHERE cm.ChatId = @ChatId AND cm.UserId = @CurrentUserId
  )
ORDER BY m.SentAt ASC, m.MessageId ASC;

-- 4. Отправить сообщение и создать непрочитанные статусы для остальных участников чата (в транзакции)
DECLARE @NewMessageId BIGINT;

INSERT INTO dbo.Messages (ChatId, SenderUserId, Content)
VALUES (@ChatId, @CurrentUserId, @Content);

SET @NewMessageId = SCOPE_IDENTITY();

INSERT INTO dbo.MessageReadStatuses (MessageId, UserId, IsRead, ReadAt)
SELECT @NewMessageId, cm.UserId, 0, NULL
FROM dbo.ChatMembers cm
WHERE cm.ChatId = @ChatId
  AND cm.UserId <> @CurrentUserId;

-- 5. Пометить все сообщения в чате прочитанными для @CurrentUserId
UPDATE mrs
SET
    mrs.IsRead = 1,
    mrs.ReadAt = SYSUTCDATETIME()
FROM dbo.MessageReadStatuses mrs
INNER JOIN dbo.Messages m ON m.MessageId = mrs.MessageId
WHERE m.ChatId = @ChatId
  AND mrs.UserId = @CurrentUserId
  AND mrs.IsRead = 0;
