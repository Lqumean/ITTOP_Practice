using TopWorkspace.Chats.Contracts;

namespace TopWorkspace.Chats.Wpf.Services;

/// <summary>
/// Автономный провайдер пользователей и команд-заглушка до подключения модуля Echo.
/// </summary>
public sealed class InMemoryUserDirectoryProvider : IUserDirectoryProvider
{
    private readonly List<ChatUserInfo> _users =
    [
        new(1, "k.ivanov", "Иванов Кирилл", true),
        new(2, "m.mustafaev", "Мустафаев Максим", true),
        new(3, "a.gossen", "Госсен Александр", true)
    ];

    public Task<IReadOnlyList<ChatUserInfo>> GetActiveUsersAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ChatUserInfo>>(_users.Where(u => u.IsActive).ToList());

    public Task<ChatUserInfo?> GetUserByIdAsync(int userId, CancellationToken ct = default) =>
        Task.FromResult(_users.FirstOrDefault(u => u.UserId == userId));

    public Task<IReadOnlyList<int>> GetTeamMemberIdsAsync(int teamId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<int>>(_users.Where(u => u.IsActive).Select(u => u.UserId).ToList());
}

/// <summary>
/// Автономное хранилище в памяти для локальной проверки каркаса WPF без запущенного SQL Server.
/// Начальные данные соответствуют sql/03_seed_test_data.sql.
/// </summary>
public sealed class InMemoryChatRepository : IChatRepository
{
    private sealed record ChatEntity(int ChatId, ChatType ChatType, string? Title, int? TeamId, int CreatedByUserId, DateTime CreatedAtUtc);
    private sealed record MemberEntity(int ChatId, int UserId, ChatMemberRole Role, DateTime JoinedAtUtc);
    private sealed record MessageEntity(long MessageId, int ChatId, int SenderUserId, string Content, DateTime SentAtUtc);
    private sealed class ReadStatusEntity
    {
        public long MessageId { get; init; }
        public int UserId { get; init; }
        public bool IsRead { get; set; }
        public DateTime? ReadAtUtc { get; set; }
    }

    private readonly IUserDirectoryProvider _userDirectory;
    private readonly List<ChatEntity> _chats = [];
    private readonly List<MemberEntity> _members = [];
    private readonly List<MessageEntity> _messages = [];
    private readonly List<ReadStatusEntity> _readStatuses = [];
    private readonly object _sync = new();
    private int _nextChatId = 1;
    private long _nextMessageId = 1;

    public InMemoryChatRepository(IUserDirectoryProvider userDirectory)
    {
        _userDirectory = userDirectory;
        Seed();
    }

    private void Seed()
    {
        var now = DateTime.UtcNow;

        var directId = _nextChatId++;
        _chats.Add(new(directId, ChatType.Direct, null, null, 1, now.AddMinutes(-30)));
        _members.Add(new(directId, 1, ChatMemberRole.Member, now.AddMinutes(-30)));
        _members.Add(new(directId, 2, ChatMemberRole.Member, now.AddMinutes(-30)));

        var teamId = _nextChatId++;
        _chats.Add(new(teamId, ChatType.Team, "Команда India (9/3-РПО-24/2)", 1, 1, now.AddMinutes(-25)));
        _members.Add(new(teamId, 1, ChatMemberRole.Admin, now.AddMinutes(-25)));
        _members.Add(new(teamId, 2, ChatMemberRole.Member, now.AddMinutes(-25)));
        _members.Add(new(teamId, 3, ChatMemberRole.Member, now.AddMinutes(-25)));

        var corpId = _nextChatId++;
        _chats.Add(new(corpId, ChatType.Corporate, "Общий чат TOP Workspace", null, 1, now.AddMinutes(-20)));
        _members.Add(new(corpId, 1, ChatMemberRole.Admin, now.AddMinutes(-20)));
        _members.Add(new(corpId, 2, ChatMemberRole.Member, now.AddMinutes(-20)));
        _members.Add(new(corpId, 3, ChatMemberRole.Member, now.AddMinutes(-20)));

        var m1 = _nextMessageId++;
        _messages.Add(new(m1, directId, 1, "Привет! Проверь, пожалуйста, структуру таблиц для КТ №1.", now.AddMinutes(-15)));
        _readStatuses.Add(new ReadStatusEntity { MessageId = m1, UserId = 2, IsRead = true, ReadAtUtc = now.AddMinutes(-14) });

        var m2 = _nextMessageId++;
        _messages.Add(new(m2, directId, 2, "Привет! Посмотрел, связи PK/FK сходятся.", now.AddMinutes(-12)));
        _readStatuses.Add(new ReadStatusEntity { MessageId = m2, UserId = 1, IsRead = false });

        var m3 = _nextMessageId++;
        _messages.Add(new(m3, teamId, 1, "Команда India, схема БД готова к тестированию.", now.AddMinutes(-8)));
        _readStatuses.Add(new ReadStatusEntity { MessageId = m3, UserId = 2, IsRead = true, ReadAtUtc = now.AddMinutes(-7) });
        _readStatuses.Add(new ReadStatusEntity { MessageId = m3, UserId = 3, IsRead = false });

        var m4 = _nextMessageId++;
        _messages.Add(new(m4, corpId, 3, "Всем добрый день! Общий чат TOP Workspace запущен.", now.AddMinutes(-3)));
        _readStatuses.Add(new ReadStatusEntity { MessageId = m4, UserId = 1, IsRead = false });
        _readStatuses.Add(new ReadStatusEntity { MessageId = m4, UserId = 2, IsRead = false });
    }

    public async Task<IReadOnlyList<ChatSummaryDto>> GetUserChatsAsync(int userId, CancellationToken ct = default)
    {
        var users = (await _userDirectory.GetActiveUsersAsync(ct)).ToDictionary(u => u.UserId, u => u.DisplayName);
        lock (_sync)
        {
            var chatIds = _members.Where(m => m.UserId == userId).Select(m => m.ChatId).ToHashSet();
            var result = new List<ChatSummaryDto>();

            foreach (var chat in _chats.Where(c => chatIds.Contains(c.ChatId)))
            {
                result.Add(BuildSummary(chat, userId, users));
            }

            return result
                .OrderByDescending(c => c.LastMessageAtUtc ?? DateTime.MinValue)
                .ThenBy(c => c.ChatId)
                .ToList();
        }
    }

    public async Task<ChatSummaryDto?> FindDirectChatAsync(int userAId, int userBId, CancellationToken ct = default)
    {
        var users = (await _userDirectory.GetActiveUsersAsync(ct)).ToDictionary(u => u.UserId, u => u.DisplayName);
        lock (_sync)
        {
            foreach (var chat in _chats.Where(c => c.ChatType == ChatType.Direct))
            {
                var members = _members.Where(m => m.ChatId == chat.ChatId).Select(m => m.UserId).ToHashSet();
                if (members.Count == 2 && members.Contains(userAId) && members.Contains(userBId))
                {
                    return BuildSummary(chat, userAId, users);
                }
            }

            return null;
        }
    }

    public async Task<ChatSummaryDto> CreateChatAsync(
        int creatorUserId,
        ChatType chatType,
        string? title,
        int? teamId,
        IReadOnlyCollection<int> memberUserIds,
        CancellationToken ct = default)
    {
        var users = (await _userDirectory.GetActiveUsersAsync(ct)).ToDictionary(u => u.UserId, u => u.DisplayName);
        lock (_sync)
        {
            var chatId = _nextChatId++;
            var chat = new ChatEntity(chatId, chatType, chatType == ChatType.Direct ? null : title?.Trim(), teamId, creatorUserId, DateTime.UtcNow);
            _chats.Add(chat);

            foreach (var memberId in memberUserIds.Append(creatorUserId).Distinct())
            {
                var role = memberId == creatorUserId && chatType != ChatType.Direct
                    ? ChatMemberRole.Admin
                    : ChatMemberRole.Member;
                _members.Add(new(chatId, memberId, role, DateTime.UtcNow));
            }

            return BuildSummary(chat, creatorUserId, users);
        }
    }

    public Task<bool> IsChatMemberAsync(int chatId, int userId, CancellationToken ct = default)
    {
        lock (_sync)
        {
            return Task.FromResult(_members.Any(m => m.ChatId == chatId && m.UserId == userId));
        }
    }

    public Task<bool> ChatExistsAsync(int chatId, CancellationToken ct = default)
    {
        lock (_sync)
        {
            return Task.FromResult(_chats.Any(c => c.ChatId == chatId));
        }
    }

    public async Task<IReadOnlyList<ChatMemberDto>> GetChatMembersAsync(int chatId, CancellationToken ct = default)
    {
        var users = (await _userDirectory.GetActiveUsersAsync(ct)).ToDictionary(u => u.UserId, u => u.DisplayName);
        lock (_sync)
        {
            return _members
                .Where(m => m.ChatId == chatId)
                .OrderByDescending(m => m.Role)
                .ThenBy(m => m.JoinedAtUtc)
                .Select(m => new ChatMemberDto(
                    m.ChatId,
                    m.UserId,
                    users.GetValueOrDefault(m.UserId, $"Пользователь #{m.UserId}"),
                    m.Role,
                    m.JoinedAtUtc))
                .ToList();
        }
    }

    public async Task<ChatMemberDto?> AddChatMemberAsync(
        int chatId,
        int userId,
        ChatMemberRole role = ChatMemberRole.Member,
        CancellationToken ct = default)
    {
        var users = (await _userDirectory.GetActiveUsersAsync(ct)).ToDictionary(u => u.UserId, u => u.DisplayName);
        lock (_sync)
        {
            var chat = _chats.FirstOrDefault(c => c.ChatId == chatId);
            if (chat is null || chat.ChatType == ChatType.Direct)
                return null;

            if (_members.Any(m => m.ChatId == chatId && m.UserId == userId))
                return null;

            var member = new MemberEntity(chatId, userId, role, DateTime.UtcNow);
            _members.Add(member);

            return new ChatMemberDto(
                member.ChatId,
                member.UserId,
                users.GetValueOrDefault(userId, $"Пользователь #{userId}"),
                member.Role,
                member.JoinedAtUtc);
        }
    }

    public async Task<IReadOnlyList<ChatMessageDto>> GetMessagesAsync(int chatId, int currentUserId, CancellationToken ct = default)
    {
        var users = (await _userDirectory.GetActiveUsersAsync(ct)).ToDictionary(u => u.UserId, u => u.DisplayName);
        lock (_sync)
        {
            return _messages
                .Where(m => m.ChatId == chatId)
                .OrderBy(m => m.SentAtUtc)
                .ThenBy(m => m.MessageId)
                .Select(m =>
                {
                    var isRead = m.SenderUserId == currentUserId ||
                                 _readStatuses.Any(r => r.MessageId == m.MessageId && r.UserId == currentUserId && r.IsRead);
                    var senderName = users.GetValueOrDefault(m.SenderUserId, $"Пользователь #{m.SenderUserId}");
                    return new ChatMessageDto(m.MessageId, m.ChatId, m.SenderUserId, senderName, m.Content, m.SentAtUtc, isRead);
                })
                .ToList();
        }
    }

    public async Task<ChatMessageDto> AddMessageAsync(int chatId, int senderUserId, string content, CancellationToken ct = default)
    {
        var users = (await _userDirectory.GetActiveUsersAsync(ct)).ToDictionary(u => u.UserId, u => u.DisplayName);
        lock (_sync)
        {
            var msgId = _nextMessageId++;
            var now = DateTime.UtcNow;
            var msg = new MessageEntity(msgId, chatId, senderUserId, content.Trim(), now);
            _messages.Add(msg);

            foreach (var recipientId in _members.Where(m => m.ChatId == chatId && m.UserId != senderUserId).Select(m => m.UserId))
            {
                _readStatuses.Add(new ReadStatusEntity { MessageId = msgId, UserId = recipientId, IsRead = false });
            }

            var senderName = users.GetValueOrDefault(senderUserId, $"Пользователь #{senderUserId}");
            return new ChatMessageDto(msgId, chatId, senderUserId, senderName, msg.Content, now, true);
        }
    }

    public Task<int> MarkChatAsReadAsync(int chatId, int userId, CancellationToken ct = default)
    {
        lock (_sync)
        {
            var chatMessageIds = _messages.Where(m => m.ChatId == chatId).Select(m => m.MessageId).ToHashSet();
            var unread = _readStatuses
                .Where(r => r.UserId == userId && !r.IsRead && chatMessageIds.Contains(r.MessageId))
                .ToList();

            var now = DateTime.UtcNow;
            foreach (var item in unread)
            {
                item.IsRead = true;
                item.ReadAtUtc = now;
            }

            return Task.FromResult(unread.Count);
        }
    }

    private ChatSummaryDto BuildSummary(ChatEntity chat, int currentUserId, IReadOnlyDictionary<int, string> users)
    {
        var lastMessage = _messages
            .Where(m => m.ChatId == chat.ChatId)
            .OrderByDescending(m => m.SentAtUtc)
            .ThenByDescending(m => m.MessageId)
            .FirstOrDefault();

        var chatMessageIds = _messages.Where(m => m.ChatId == chat.ChatId).Select(m => m.MessageId).ToHashSet();
        var unreadCount = _readStatuses.Count(r => r.UserId == currentUserId && !r.IsRead && chatMessageIds.Contains(r.MessageId));

        string displayTitle;
        if (chat.ChatType == ChatType.Direct)
        {
            var peerId = _members.FirstOrDefault(m => m.ChatId == chat.ChatId && m.UserId != currentUserId)?.UserId ?? currentUserId;
            displayTitle = users.GetValueOrDefault(peerId, $"Пользователь #{peerId}");
        }
        else
        {
            displayTitle = chat.Title ?? "Групповой чат";
        }

        return new ChatSummaryDto(
            chat.ChatId,
            chat.ChatType,
            displayTitle,
            chat.TeamId,
            lastMessage?.Content,
            lastMessage?.SentAtUtc,
            unreadCount);
    }
}
