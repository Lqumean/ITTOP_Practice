using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TopWorkspace.Chats.Contracts;

/// <summary>
/// Тип чата в системе TOP Workspace (модуль 4.2 India).
/// </summary>
public enum ChatType
{
    Direct = 0,
    Team = 1,
    Corporate = 2
}

/// <summary>
/// Роль участника внутри чата.
/// </summary>
public enum ChatMemberRole
{
    Member = 0,
    Admin = 1
}

/// <summary>
/// Входной контекст текущего авторизованного пользователя,
/// передаваемый модулем Echo / оболочкой TOP Workspace в модуль чатов India.
/// </summary>
public sealed record CurrentUserContext(
    int UserId,
    string Login,
    string DisplayName,
    bool IsActive);

/// <summary>
/// Краткая модель пользователя из общей таблицы Users (Echo).
/// Модуль India не дублирует пользователей в собственной БД.
/// </summary>
public sealed record ChatUserInfo(
    int UserId,
    string Login,
    string DisplayName,
    bool IsActive);

/// <summary>
/// Интеграционный контракт Echo -> India для получения справочника пользователей и состава команд.
/// </summary>
public interface IUserDirectoryProvider
{
    Task<IReadOnlyList<ChatUserInfo>> GetActiveUsersAsync(CancellationToken ct = default);

    Task<ChatUserInfo?> GetUserByIdAsync(int userId, CancellationToken ct = default);

    Task<IReadOnlyList<int>> GetTeamMemberIdsAsync(int teamId, CancellationToken ct = default);
}

/// <summary>
/// Элемент списка чатов пользователя.
/// </summary>
public sealed record ChatSummaryDto(
    int ChatId,
    ChatType ChatType,
    string Title,
    int? TeamId,
    string? LastMessagePreview,
    DateTime? LastMessageAtUtc,
    int UnreadCount);

/// <summary>
/// Сообщение в ленте чата.
/// </summary>
public sealed record ChatMessageDto(
    long MessageId,
    int ChatId,
    int SenderUserId,
    string SenderDisplayName,
    string Content,
    DateTime SentAtUtc,
    bool IsReadByCurrentUser);

/// <summary>
/// Участник чата.
/// </summary>
public sealed record ChatMemberDto(
    int ChatId,
    int UserId,
    string DisplayName,
    ChatMemberRole Role,
    DateTime JoinedAtUtc);

/// <summary>
/// Унифицированный результат операции для безопасной обработки ошибок в WPF-слое.
/// </summary>
public enum ChatOperationStatus
{
    Ok = 0,
    ValidationError = 1,
    NotFound = 2,
    AccessDenied = 3,
    DatabaseUnavailable = 4
}

public sealed record ChatOperationResult<T>(
    ChatOperationStatus Status,
    T? Data,
    string? ErrorMessage)
{
    public bool IsSuccess => Status == ChatOperationStatus.Ok;

    public static ChatOperationResult<T> Success(T data) =>
        new(ChatOperationStatus.Ok, data, null);

    public static ChatOperationResult<T> Fail(ChatOperationStatus status, string message) =>
        new(status, default, message);
}

/// <summary>
/// Сервисный контракт модуля чатов India для использования из WPF-представления и оболочки TOP Workspace.
/// </summary>
public interface IChatService
{
    Task<ChatOperationResult<IReadOnlyList<ChatSummaryDto>>> GetUserChatsAsync(
        int currentUserId,
        CancellationToken ct = default);

    Task<ChatOperationResult<ChatSummaryDto>> OpenOrCreateDirectChatAsync(
        int currentUserId,
        int peerUserId,
        CancellationToken ct = default);

    Task<ChatOperationResult<ChatSummaryDto>> CreateGroupChatAsync(
        int currentUserId,
        ChatType chatType,
        string title,
        int? teamId,
        IReadOnlyCollection<int> memberUserIds,
        CancellationToken ct = default);

    Task<ChatOperationResult<IReadOnlyList<ChatMessageDto>>> GetMessagesAsync(
        int currentUserId,
        int chatId,
        CancellationToken ct = default);

    Task<ChatOperationResult<ChatMessageDto>> SendMessageAsync(
        int currentUserId,
        int chatId,
        string content,
        CancellationToken ct = default);

    Task<ChatOperationResult<int>> MarkChatAsReadAsync(
        int currentUserId,
        int chatId,
        CancellationToken ct = default);
}
