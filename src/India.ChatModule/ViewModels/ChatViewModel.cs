using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using TopWorkspace.Chats.Contracts;

namespace TopWorkspace.Chats.Wpf.ViewModels;

public sealed class ChatViewModel : INotifyPropertyChanged
{
    private readonly IChatService _chatService;
    private readonly IUserDirectoryProvider _userDirectory;

    private ChatUserInfo? _selectedCurrentUser;
    private ChatUserInfo? _selectedPeerUser;
    private ChatSummaryDto? _selectedChat;
    private string _draftMessage = string.Empty;
    private string _statusMessage = "Готово";
    private string _errorMessage = string.Empty;
    private bool _isInitializing;

    public ChatViewModel(
        IChatService chatService,
        IUserDirectoryProvider userDirectory,
        CurrentUserContext initialUser)
    {
        _chatService = chatService;
        _userDirectory = userDirectory;

        AvailableUsers = [];
        PeerUsers = [];
        Chats = [];
        Messages = [];

        _selectedCurrentUser = new ChatUserInfo(
            initialUser.UserId,
            initialUser.Login,
            initialUser.DisplayName,
            initialUser.IsActive);

        RefreshCommand = new RelayCommand(_ => _ = LoadChatsAsync());
        OpenDirectChatCommand = new RelayCommand(_ => _ = OpenOrCreateDirectChatAsync(), _ => CanOpenDirectChat());
        SendMessageCommand = new RelayCommand(_ => _ = SendMessageAsync(), _ => CanSendMessage());
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string CurrentUserDisplay => _selectedCurrentUser is null
        ? "Пользователь не выбран"
        : $"{_selectedCurrentUser.DisplayName} ({_selectedCurrentUser.Login})";

    public ObservableCollection<ChatUserInfo> AvailableUsers { get; }

    public ObservableCollection<ChatUserInfo> PeerUsers { get; }

    public ObservableCollection<ChatSummaryDto> Chats { get; }

    public ObservableCollection<ChatMessageDto> Messages { get; }

    public ChatUserInfo? SelectedCurrentUser
    {
        get => _selectedCurrentUser;
        set
        {
            if (_selectedCurrentUser?.UserId == value?.UserId || value is null)
                return;

            _selectedCurrentUser = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CurrentUserDisplay));
            RebuildPeerUsers();

            if (!_isInitializing)
            {
                _selectedChat = null;
                OnPropertyChanged(nameof(SelectedChat));
                Messages.Clear();
                _ = LoadChatsAsync();
            }
        }
    }

    public ChatUserInfo? SelectedPeerUser
    {
        get => _selectedPeerUser;
        set
        {
            if (_selectedPeerUser?.UserId == value?.UserId)
                return;

            _selectedPeerUser = value;
            OnPropertyChanged();
            ((RelayCommand)OpenDirectChatCommand).RaiseCanExecuteChanged();
        }
    }

    public ChatSummaryDto? SelectedChat
    {
        get => _selectedChat;
        set
        {
            if (Equals(_selectedChat, value))
                return;

            _selectedChat = value;
            OnPropertyChanged();
            ((RelayCommand)SendMessageCommand).RaiseCanExecuteChanged();
            if (value is not null)
            {
                _ = LoadMessagesAndMarkReadAsync(value.ChatId);
            }
            else
            {
                Messages.Clear();
            }
        }
    }

    public string DraftMessage
    {
        get => _draftMessage;
        set
        {
            if (_draftMessage == value)
                return;

            _draftMessage = value;
            OnPropertyChanged();
            ((RelayCommand)SendMessageCommand).RaiseCanExecuteChanged();
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (_statusMessage == value)
                return;

            _statusMessage = value;
            OnPropertyChanged();
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (_errorMessage == value)
                return;

            _errorMessage = value;
            OnPropertyChanged();
        }
    }

    public ICommand RefreshCommand { get; }

    public ICommand OpenDirectChatCommand { get; }

    public ICommand SendMessageCommand { get; }

    public async Task InitializeAsync()
    {
        _isInitializing = true;
        ErrorMessage = string.Empty;
        StatusMessage = "Загрузка пользователей...";

        try
        {
            var users = await _userDirectory.GetActiveUsersAsync();
            AvailableUsers.Clear();
            foreach (var user in users)
                AvailableUsers.Add(user);

            var initialId = _selectedCurrentUser?.UserId;
            _selectedCurrentUser = AvailableUsers.FirstOrDefault(u => u.UserId == initialId)
                                   ?? AvailableUsers.FirstOrDefault();
            OnPropertyChanged(nameof(SelectedCurrentUser));
            OnPropertyChanged(nameof(CurrentUserDisplay));

            RebuildPeerUsers();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Не удалось загрузить пользователей: {ex.Message}";
            StatusMessage = "Ошибка";
            return;
        }
        finally
        {
            _isInitializing = false;
        }

        await LoadChatsAsync();
    }

    public async Task LoadChatsAsync()
    {
        if (_selectedCurrentUser is null)
            return;

        ErrorMessage = string.Empty;
        StatusMessage = "Загрузка списка чатов...";

        var result = await _chatService.GetUserChatsAsync(_selectedCurrentUser.UserId);
        if (!result.IsSuccess || result.Data is null)
        {
            ErrorMessage = result.ErrorMessage ?? "Ошибка загрузки чатов.";
            StatusMessage = "Ошибка";
            return;
        }

        var selectedId = _selectedChat?.ChatId;
        Chats.Clear();
        foreach (var chat in result.Data)
            Chats.Add(chat);

        if (selectedId.HasValue)
            SelectedChat = Chats.FirstOrDefault(c => c.ChatId == selectedId.Value) ?? Chats.FirstOrDefault();
        else if (Chats.Count > 0)
            SelectedChat = Chats[0];

        StatusMessage = $"Загружено чатов: {Chats.Count}";
    }

    private void RebuildPeerUsers()
    {
        PeerUsers.Clear();
        if (_selectedCurrentUser is null)
            return;

        foreach (var user in AvailableUsers.Where(u => u.UserId != _selectedCurrentUser.UserId))
            PeerUsers.Add(user);

        SelectedPeerUser = PeerUsers.FirstOrDefault();
    }

    private bool CanOpenDirectChat() =>
        _selectedCurrentUser is not null &&
        _selectedPeerUser is not null &&
        _selectedCurrentUser.UserId != _selectedPeerUser.UserId;

    private async Task OpenOrCreateDirectChatAsync()
    {
        if (_selectedCurrentUser is null || _selectedPeerUser is null)
            return;

        ErrorMessage = string.Empty;
        StatusMessage = "Открытие личного чата...";

        var result = await _chatService.OpenOrCreateDirectChatAsync(
            _selectedCurrentUser.UserId,
            _selectedPeerUser.UserId);

        if (!result.IsSuccess || result.Data is null)
        {
            ErrorMessage = result.ErrorMessage ?? "Не удалось открыть личный чат.";
            StatusMessage = "Ошибка";
            return;
        }

        var targetChat = result.Data;
        var existingInList = Chats.FirstOrDefault(c => c.ChatId == targetChat.ChatId);
        if (existingInList is null)
        {
            Chats.Insert(0, targetChat);
            existingInList = targetChat;
        }

        SelectedChat = existingInList;
        StatusMessage = $"Открыт личный чат: {existingInList.Title}";
    }

    private async Task LoadMessagesAndMarkReadAsync(int chatId)
    {
        if (_selectedCurrentUser is null)
            return;

        ErrorMessage = string.Empty;
        var result = await _chatService.GetMessagesAsync(_selectedCurrentUser.UserId, chatId);
        if (!result.IsSuccess || result.Data is null)
        {
            ErrorMessage = result.ErrorMessage ?? "Ошибка загрузки сообщений.";
            StatusMessage = "Ошибка";
            return;
        }

        Messages.Clear();
        foreach (var msg in result.Data)
            Messages.Add(msg);

        var markResult = await _chatService.MarkChatAsReadAsync(_selectedCurrentUser.UserId, chatId);
        if (markResult.IsSuccess && markResult.Data > 0)
            ResetUnreadCountInList(chatId);

        StatusMessage = $"Сообщений в чате: {Messages.Count}";
    }

    private void ResetUnreadCountInList(int chatId)
    {
        var index = Chats.ToList().FindIndex(c => c.ChatId == chatId);
        if (index < 0)
            return;

        var current = Chats[index];
        if (current.UnreadCount == 0)
            return;

        var updated = current with { UnreadCount = 0 };
        Chats[index] = updated;
        if (_selectedChat?.ChatId == chatId)
        {
            _selectedChat = updated;
            OnPropertyChanged(nameof(SelectedChat));
        }
    }

    private void UpdateLastMessageInList(int chatId, ChatMessageDto message)
    {
        var index = Chats.ToList().FindIndex(c => c.ChatId == chatId);
        if (index < 0)
            return;

        var current = Chats[index];
        var updated = current with
        {
            LastMessagePreview = message.Content,
            LastMessageAtUtc = message.SentAtUtc
        };

        Chats[index] = updated;
        if (_selectedChat?.ChatId == chatId)
        {
            _selectedChat = updated;
            OnPropertyChanged(nameof(SelectedChat));
        }
    }

    private bool CanSendMessage() =>
        _selectedCurrentUser is not null &&
        _selectedChat is not null &&
        !string.IsNullOrWhiteSpace(_draftMessage);

    private async Task SendMessageAsync()
    {
        if (_selectedCurrentUser is null || _selectedChat is null)
            return;

        ErrorMessage = string.Empty;
        var sendResult = await _chatService.SendMessageAsync(
            _selectedCurrentUser.UserId,
            _selectedChat.ChatId,
            DraftMessage);

        if (!sendResult.IsSuccess || sendResult.Data is null)
        {
            ErrorMessage = sendResult.ErrorMessage ?? "Не удалось отправить сообщение.";
            StatusMessage = "Ошибка отправки";
            return;
        }

        DraftMessage = string.Empty;
        Messages.Add(sendResult.Data);
        UpdateLastMessageInList(_selectedChat.ChatId, sendResult.Data);
        StatusMessage = "Сообщение отправлено";
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
