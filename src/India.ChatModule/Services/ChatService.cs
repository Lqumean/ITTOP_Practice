using TopWorkspace.Chats.Contracts;

namespace TopWorkspace.Chats.Wpf.Services;

/// <summary>
/// Сервисный слой модуля чатов India: валидация ввода, проверка доступа и обработка ошибок БД.
/// </summary>
public sealed class ChatService : IChatService
{
    private const int MaxMessageLength = 2000;
    private const int MaxTitleLength = 150;

    private readonly IChatRepository _repository;

    public ChatService(IChatRepository repository)
    {
        _repository = repository;
    }

    public async Task<ChatOperationResult<IReadOnlyList<ChatSummaryDto>>> GetUserChatsAsync(
        int currentUserId,
        CancellationToken ct = default)
    {
        if (currentUserId <= 0)
            return ChatOperationResult<IReadOnlyList<ChatSummaryDto>>.Fail(
                ChatOperationStatus.ValidationError,
                "Некорректный идентификатор текущего пользователя.");

        try
        {
            var chats = await _repository.GetUserChatsAsync(currentUserId, ct);
            return ChatOperationResult<IReadOnlyList<ChatSummaryDto>>.Success(chats);
        }
        catch (Exception ex)
        {
            return ChatOperationResult<IReadOnlyList<ChatSummaryDto>>.Fail(
                ChatOperationStatus.DatabaseUnavailable,
                $"Не удалось загрузить список чатов: {ex.Message}");
        }
    }

    public async Task<ChatOperationResult<ChatSummaryDto>> OpenOrCreateDirectChatAsync(
        int currentUserId,
        int peerUserId,
        CancellationToken ct = default)
    {
        if (currentUserId <= 0 || peerUserId <= 0)
            return ChatOperationResult<ChatSummaryDto>.Fail(
                ChatOperationStatus.ValidationError,
                "Некорректные идентификаторы участников чата.");

        if (currentUserId == peerUserId)
            return ChatOperationResult<ChatSummaryDto>.Fail(
                ChatOperationStatus.ValidationError,
                "Нельзя создать личный чат с самим собой.");

        try
        {
            var existing = await _repository.FindDirectChatAsync(currentUserId, peerUserId, ct);
            if (existing is not null)
                return ChatOperationResult<ChatSummaryDto>.Success(existing);

            var created = await _repository.CreateChatAsync(
                currentUserId,
                ChatType.Direct,
                null,
                null,
                [currentUserId, peerUserId],
                ct);

            return ChatOperationResult<ChatSummaryDto>.Success(created);
        }
        catch (Exception ex)
        {
            return ChatOperationResult<ChatSummaryDto>.Fail(
                ChatOperationStatus.DatabaseUnavailable,
                $"Не удалось открыть личный чат: {ex.Message}");
        }
    }

    public async Task<ChatOperationResult<ChatSummaryDto>> CreateGroupChatAsync(
        int currentUserId,
        ChatType chatType,
        string title,
        int? teamId,
        IReadOnlyCollection<int> memberUserIds,
        CancellationToken ct = default)
    {
        if (chatType == ChatType.Direct)
            return ChatOperationResult<ChatSummaryDto>.Fail(
                ChatOperationStatus.ValidationError,
                "Для личного чата используйте OpenOrCreateDirectChatAsync.");

        var normalizedTitle = title?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedTitle) || normalizedTitle.Length > MaxTitleLength)
            return ChatOperationResult<ChatSummaryDto>.Fail(
                ChatOperationStatus.ValidationError,
                $"Название чата должно быть от 1 до {MaxTitleLength} символов.");

        try
        {
            var created = await _repository.CreateChatAsync(
                currentUserId,
                chatType,
                normalizedTitle,
                teamId,
                memberUserIds,
                ct);

            return ChatOperationResult<ChatSummaryDto>.Success(created);
        }
        catch (Exception ex)
        {
            return ChatOperationResult<ChatSummaryDto>.Fail(
                ChatOperationStatus.DatabaseUnavailable,
                $"Не удалось создать групповой чат: {ex.Message}");
        }
    }

    public async Task<ChatOperationResult<IReadOnlyList<ChatMessageDto>>> GetMessagesAsync(
        int currentUserId,
        int chatId,
        CancellationToken ct = default)
    {
        if (chatId <= 0 || currentUserId <= 0)
            return ChatOperationResult<IReadOnlyList<ChatMessageDto>>.Fail(
                ChatOperationStatus.ValidationError,
                "Некорректный идентификатор чата или пользователя.");

        try
        {
            if (!await _repository.ChatExistsAsync(chatId, ct))
                return ChatOperationResult<IReadOnlyList<ChatMessageDto>>.Fail(
                    ChatOperationStatus.NotFound,
                    "Выбранный чат не найден.");

            if (!await _repository.IsChatMemberAsync(chatId, currentUserId, ct))
                return ChatOperationResult<IReadOnlyList<ChatMessageDto>>.Fail(
                    ChatOperationStatus.AccessDenied,
                    "Нет доступа к выбранному чату.");

            var messages = await _repository.GetMessagesAsync(chatId, currentUserId, ct);
            return ChatOperationResult<IReadOnlyList<ChatMessageDto>>.Success(messages);
        }
        catch (Exception ex)
        {
            return ChatOperationResult<IReadOnlyList<ChatMessageDto>>.Fail(
                ChatOperationStatus.DatabaseUnavailable,
                $"Не удалось загрузить сообщения: {ex.Message}");
        }
    }

    public async Task<ChatOperationResult<ChatMessageDto>> SendMessageAsync(
        int currentUserId,
        int chatId,
        string content,
        CancellationToken ct = default)
    {
        var normalized = content?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalized))
            return ChatOperationResult<ChatMessageDto>.Fail(
                ChatOperationStatus.ValidationError,
                "Сообщение не может быть пустым.");

        if (normalized.Length > MaxMessageLength)
            return ChatOperationResult<ChatMessageDto>.Fail(
                ChatOperationStatus.ValidationError,
                $"Максимальная длина сообщения — {MaxMessageLength} символов.");

        try
        {
            if (!await _repository.ChatExistsAsync(chatId, ct))
                return ChatOperationResult<ChatMessageDto>.Fail(
                    ChatOperationStatus.NotFound,
                    "Чат не найден.");

            if (!await _repository.IsChatMemberAsync(chatId, currentUserId, ct))
                return ChatOperationResult<ChatMessageDto>.Fail(
                    ChatOperationStatus.AccessDenied,
                    "Вы не являетесь участником этого чата.");

            var message = await _repository.AddMessageAsync(chatId, currentUserId, normalized, ct);
            return ChatOperationResult<ChatMessageDto>.Success(message);
        }
        catch (Exception ex)
        {
            return ChatOperationResult<ChatMessageDto>.Fail(
                ChatOperationStatus.DatabaseUnavailable,
                $"Не удалось отправить сообщение: {ex.Message}");
        }
    }

    public async Task<ChatOperationResult<int>> MarkChatAsReadAsync(
        int currentUserId,
        int chatId,
        CancellationToken ct = default)
    {
        if (chatId <= 0 || currentUserId <= 0)
            return ChatOperationResult<int>.Fail(
                ChatOperationStatus.ValidationError,
                "Некорректный идентификатор чата или пользователя.");

        try
        {
            var updated = await _repository.MarkChatAsReadAsync(chatId, currentUserId, ct);
            return ChatOperationResult<int>.Success(updated);
        }
        catch (Exception ex)
        {
            return ChatOperationResult<int>.Fail(
                ChatOperationStatus.DatabaseUnavailable,
                $"Не удалось обновить статус прочтения: {ex.Message}");
        }
    }

    public async Task<ChatOperationResult<IReadOnlyList<ChatMemberDto>>> GetChatMembersAsync(
        int currentUserId,
        int chatId,
        CancellationToken ct = default)
    {
        if (chatId <= 0 || currentUserId <= 0)
            return ChatOperationResult<IReadOnlyList<ChatMemberDto>>.Fail(
                ChatOperationStatus.ValidationError,
                "Некорректный идентификатор чата или пользователя.");

        try
        {
            if (!await _repository.ChatExistsAsync(chatId, ct))
                return ChatOperationResult<IReadOnlyList<ChatMemberDto>>.Fail(
                    ChatOperationStatus.NotFound,
                    "Чат не найден.");

            if (!await _repository.IsChatMemberAsync(chatId, currentUserId, ct))
                return ChatOperationResult<IReadOnlyList<ChatMemberDto>>.Fail(
                    ChatOperationStatus.AccessDenied,
                    "Нет доступа к списку участников этого чата.");

            var members = await _repository.GetChatMembersAsync(chatId, ct);
            return ChatOperationResult<IReadOnlyList<ChatMemberDto>>.Success(members);
        }
        catch (Exception ex)
        {
            return ChatOperationResult<IReadOnlyList<ChatMemberDto>>.Fail(
                ChatOperationStatus.DatabaseUnavailable,
                $"Не удалось загрузить участников чата: {ex.Message}");
        }
    }

    public async Task<ChatOperationResult<ChatMemberDto>> AddChatMemberAsync(
        int currentUserId,
        int chatId,
        int targetUserId,
        CancellationToken ct = default)
    {
        if (chatId <= 0 || currentUserId <= 0 || targetUserId <= 0)
            return ChatOperationResult<ChatMemberDto>.Fail(
                ChatOperationStatus.ValidationError,
                "Некорректные идентификаторы чата или пользователя.");

        try
        {
            if (!await _repository.ChatExistsAsync(chatId, ct))
                return ChatOperationResult<ChatMemberDto>.Fail(
                    ChatOperationStatus.NotFound,
                    "Чат не найден.");

            if (!await _repository.IsChatMemberAsync(chatId, currentUserId, ct))
                return ChatOperationResult<ChatMemberDto>.Fail(
                    ChatOperationStatus.AccessDenied,
                    "Вы не являетесь участником этого чата.");

            var added = await _repository.AddChatMemberAsync(chatId, targetUserId, ChatMemberRole.Member, ct);
            if (added is null)
                return ChatOperationResult<ChatMemberDto>.Fail(
                    ChatOperationStatus.ValidationError,
                    "Невозможно добавить пользователя (личный чат или уже состоит в чате).");

            return ChatOperationResult<ChatMemberDto>.Success(added);
        }
        catch (Exception ex)
        {
            return ChatOperationResult<ChatMemberDto>.Fail(
                ChatOperationStatus.DatabaseUnavailable,
                $"Не удалось добавить участника: {ex.Message}");
        }
    }
}
