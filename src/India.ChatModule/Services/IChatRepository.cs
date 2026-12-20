using TopWorkspace.Chats.Contracts;

namespace TopWorkspace.Chats.Wpf.Services;

/// <summary>
/// Абстракция хранилища данных модуля чатов India.
/// Позволяет менять реализацию (MS SQL Server / InMemory-стенд) без правок UI.
/// </summary>
public interface IChatRepository
{
    Task<IReadOnlyList<ChatSummaryDto>> GetUserChatsAsync(int userId, CancellationToken ct = default);

    Task<ChatSummaryDto?> FindDirectChatAsync(int userAId, int userBId, CancellationToken ct = default);

    Task<ChatSummaryDto> CreateChatAsync(
        int creatorUserId,
        ChatType chatType,
        string? title,
        int? teamId,
        IReadOnlyCollection<int> memberUserIds,
        CancellationToken ct = default);

    Task<bool> IsChatMemberAsync(int chatId, int userId, CancellationToken ct = default);

    Task<bool> ChatExistsAsync(int chatId, CancellationToken ct = default);

    Task<IReadOnlyList<ChatMemberDto>> GetChatMembersAsync(int chatId, CancellationToken ct = default);

    Task<ChatMemberDto?> AddChatMemberAsync(int chatId, int userId, ChatMemberRole role = ChatMemberRole.Member, CancellationToken ct = default);

    Task<IReadOnlyList<ChatMessageDto>> GetMessagesAsync(int chatId, int currentUserId, CancellationToken ct = default);

    Task<ChatMessageDto> AddMessageAsync(int chatId, int senderUserId, string content, CancellationToken ct = default);

    Task<int> MarkChatAsReadAsync(int chatId, int userId, CancellationToken ct = default);
}
