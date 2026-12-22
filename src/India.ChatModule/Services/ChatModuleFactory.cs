using TopWorkspace.Chats.Contracts;
using TopWorkspace.Chats.Wpf.ViewModels;
using TopWorkspace.Chats.Wpf.Views;

namespace TopWorkspace.Chats.Wpf.Services;

/// <summary>
/// Фабрика встраивания модуля чатов India (4.2) в общую оболочку TOP Workspace.
/// Принимает контекст текущего пользователя и провайдер пользователей от модуля Echo.
/// При пустой строке подключения автоматически использует автономный InMemory-стенд.
/// </summary>
public static class ChatModuleFactory
{
    public static (ChatModuleControl Control, ChatViewModel ViewModel) Create(
        CurrentUserContext currentUser,
        DatabaseOptions? databaseOptions = null,
        IUserDirectoryProvider? externalUserDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(currentUser);

        var options = databaseOptions ?? new DatabaseOptions();
        var userDirectory = externalUserDirectory ?? new InMemoryUserDirectoryProvider();

        // Пока общая серверная БД TOP Workspace не подключена (ConnectionString пуст),
        // модуль безопасно запускается на автономном InMemory-репозитории с теми же данными, что и seed SQL.
        IChatRepository repository = new InMemoryChatRepository(userDirectory);
        var chatService = new ChatService(repository);
        var viewModel = new ChatViewModel(chatService, userDirectory, currentUser);

        var control = new ChatModuleControl
        {
            DataContext = viewModel
        };

        return (control, viewModel);
    }

    public static string GetModeDescription(DatabaseOptions? databaseOptions) =>
        databaseOptions is null || databaseOptions.UseInMemoryFallback
            ? "Автономный стенд (InMemory)"
            : "Серверная БД (MS SQL Server — ожидает подключения SqlChatRepository)";
}
