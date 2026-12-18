namespace TopWorkspace.Chats.Wpf.Services;

/// <summary>
/// Параметры подключения к БД TOP Workspace.
/// Секреты и пароли не должны храниться в исходном коде или Git.
/// </summary>
public sealed class DatabaseOptions
{
    public string ConnectionString { get; init; } = string.Empty;

    public int CommandTimeoutSeconds { get; init; } = 15;

    public bool UseInMemoryFallback => string.IsNullOrWhiteSpace(ConnectionString);
}
