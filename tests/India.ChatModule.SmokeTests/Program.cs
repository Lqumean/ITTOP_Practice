using TopWorkspace.Chats.Contracts;
using TopWorkspace.Chats.Wpf.Services;

var passed = 0;
var failed = 0;

async Task RunTest(string id, string name, Func<Task> test)
{
    try
    {
        await test();
        passed++;
        Console.WriteLine($"[PASS] {id}: {name}");
    }
    catch (Exception ex)
    {
        failed++;
        Console.WriteLine($"[FAIL] {id}: {name} -> {ex.Message}");
    }
}

void Assert(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static ChatService CreateService()
{
    var users = new InMemoryUserDirectoryProvider();
    var repo = new InMemoryChatRepository(users);
    return new ChatService(repo);
}

await RunTest("TC-01", "Direct chat opens without duplication and rejects self-chat", async () =>
{
    var service = CreateService();
    var first = await service.OpenOrCreateDirectChatAsync(1, 2);
    var second = await service.OpenOrCreateDirectChatAsync(1, 2);
    var self = await service.OpenOrCreateDirectChatAsync(1, 1);

    Assert(first.IsSuccess && first.Data is not null, "Expected existing/new direct chat");
    Assert(second.IsSuccess && second.Data is not null, "Expected second call to succeed");
    Assert(first.Data!.ChatId == second.Data!.ChatId, "Duplicate direct chat was created");
    Assert(self.Status == ChatOperationStatus.ValidationError, "Self-chat should return ValidationError");
});

await RunTest("TC-02", "Team chat creation, adding member, and rejecting duplicate member", async () =>
{
    var service = CreateService();
    var created = await service.CreateGroupChatAsync(1, ChatType.Team, "Тестовая команда", 42, [1]);
    Assert(created.IsSuccess && created.Data is not null, "Team chat creation failed");

    var addResult = await service.AddChatMemberAsync(1, created.Data!.ChatId, 2);
    Assert(addResult.IsSuccess && addResult.Data?.UserId == 2, "Adding member 2 failed");

    var duplicate = await service.AddChatMemberAsync(1, created.Data.ChatId, 2);
    Assert(duplicate.Status == ChatOperationStatus.ValidationError, "Duplicate member should fail validation");
});

await RunTest("TC-03", "Corporate chat creation visible to all added members", async () =>
{
    var service = CreateService();
    var created = await service.CreateGroupChatAsync(1, ChatType.Corporate, "Новости компании", null, [1, 2, 3]);
    Assert(created.IsSuccess && created.Data is not null, "Corporate chat creation failed");

    var user3Chats = await service.GetUserChatsAsync(3);
    Assert(user3Chats.IsSuccess && user3Chats.Data!.Any(c => c.ChatId == created.Data!.ChatId),
        "User 3 should see corporate chat");
});

await RunTest("TC-04", "Unread counter increments on send and resets after MarkChatAsReadAsync", async () =>
{
    var service = CreateService();
    var direct = await service.OpenOrCreateDirectChatAsync(1, 3);
    Assert(direct.IsSuccess && direct.Data is not null, "Direct chat creation failed");

    var sent = await service.SendMessageAsync(1, direct.Data!.ChatId, "Привет, Александр!");
    Assert(sent.IsSuccess, "Message send failed");

    var user3Chats = await service.GetUserChatsAsync(3);
    var chatForUser3 = user3Chats.Data!.First(c => c.ChatId == direct.Data.ChatId);
    Assert(chatForUser3.UnreadCount == 1, $"Expected 1 unread, got {chatForUser3.UnreadCount}");

    var mark = await service.MarkChatAsReadAsync(3, direct.Data.ChatId);
    Assert(mark.IsSuccess && mark.Data == 1, "Expected 1 message marked as read");

    var afterRead = (await service.GetUserChatsAsync(3)).Data!.First(c => c.ChatId == direct.Data.ChatId);
    Assert(afterRead.UnreadCount == 0, $"Expected 0 unread after read, got {afterRead.UnreadCount}");
});

await RunTest("TC-05", "Validation rejects empty, whitespace, and >2000 char messages", async () =>
{
    var service = CreateService();
    var empty = await service.SendMessageAsync(1, 1, "");
    var spaces = await service.SendMessageAsync(1, 1, "   \t  ");
    var tooLong = await service.SendMessageAsync(1, 1, new string('A', 2001));

    Assert(empty.Status == ChatOperationStatus.ValidationError, "Empty message must fail");
    Assert(spaces.Status == ChatOperationStatus.ValidationError, "Whitespace message must fail");
    Assert(tooLong.Status == ChatOperationStatus.ValidationError, "Too long message must fail");
});

await RunTest("TC-06", "NotFound and AccessDenied errors returned properly", async () =>
{
    var service = CreateService();
    var missing = await service.GetMessagesAsync(1, 9999);
    Assert(missing.Status == ChatOperationStatus.NotFound, "Missing chat must return NotFound");

    var forbidden = await service.GetMessagesAsync(3, 1);
    Assert(forbidden.Status == ChatOperationStatus.AccessDenied, "Non-member must get AccessDenied");
});

await RunTest("TC-07", "Adding member to Direct chat is rejected", async () =>
{
    var service = CreateService();
    var result = await service.AddChatMemberAsync(1, 1, 3);
    Assert(result.Status == ChatOperationStatus.ValidationError, "Direct chat must reject AddChatMember");
});

await RunTest("TC-08", "Database failure returns DatabaseUnavailable without crashing", async () =>
{
    var service = new ChatService(new FailingChatRepository());
    var chats = await service.GetUserChatsAsync(1);
    var send = await service.SendMessageAsync(1, 1, "Проверка сбоя БД");

    Assert(chats.Status == ChatOperationStatus.DatabaseUnavailable, "Expected DatabaseUnavailable on GetUserChats");
    Assert(send.Status == ChatOperationStatus.DatabaseUnavailable, "Expected DatabaseUnavailable on SendMessage");
});

Console.WriteLine($"Summary: {passed} passed, {failed} failed.");
return failed == 0 ? 0 : 1;

sealed class FailingChatRepository : IChatRepository
{
    private static Exception DbError() => new InvalidOperationException("Simulated SQL Server connection timeout");

    public Task<IReadOnlyList<ChatSummaryDto>> GetUserChatsAsync(int userId, CancellationToken ct = default) => throw DbError();
    public Task<ChatSummaryDto?> FindDirectChatAsync(int userAId, int userBId, CancellationToken ct = default) => throw DbError();
    public Task<ChatSummaryDto> CreateChatAsync(int creatorUserId, ChatType chatType, string? title, int? teamId, IReadOnlyCollection<int> memberUserIds, CancellationToken ct = default) => throw DbError();
    public Task<bool> IsChatMemberAsync(int chatId, int userId, CancellationToken ct = default) => throw DbError();
    public Task<bool> ChatExistsAsync(int chatId, CancellationToken ct = default) => throw DbError();
    public Task<IReadOnlyList<ChatMemberDto>> GetChatMembersAsync(int chatId, CancellationToken ct = default) => throw DbError();
    public Task<ChatMemberDto?> AddChatMemberAsync(int chatId, int userId, ChatMemberRole role = ChatMemberRole.Member, CancellationToken ct = default) => throw DbError();
    public Task<IReadOnlyList<ChatMessageDto>> GetMessagesAsync(int chatId, int currentUserId, CancellationToken ct = default) => throw DbError();
    public Task<ChatMessageDto> AddMessageAsync(int chatId, int senderUserId, string content, CancellationToken ct = default) => throw DbError();
    public Task<int> MarkChatAsReadAsync(int chatId, int userId, CancellationToken ct = default) => throw DbError();
}
