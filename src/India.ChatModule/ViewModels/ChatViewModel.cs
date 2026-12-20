using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Windows.Threading;
using TopWorkspace.Chats.Contracts;
using TopWorkspace.Chats.Wpf.Services;

namespace TopWorkspace.Chats.Wpf.ViewModels;

public sealed class ChatViewModel : INotifyPropertyChanged, IDisposable
{
    public const int MaxMessageLength = 2000;

    private readonly ChatService _chatService;
    private readonly IUserDirectoryProvider _userDirectory;
    private readonly DispatcherTimer _pollingTimer;

    private ChatUserInfo? _selectedCurrentUser;
    private ChatUserInfo? _selectedPeerUser;
    private ChatUserInfo? _selectedCandidateMember;
    private ChatSummaryDto? _selectedChat;
    private ChatType _newGroupType = ChatType.Team;
    private string _newGroupTitle = string.Empty;
    private string _draftMessage = string.Empty;
    private string _statusMessage = "Готово";
    private string _errorMessage = string.Empty;
    private bool _isAutoRefreshEnabled = true;
    private bool _isInitializing;
    private bool _isRefreshing;

    public ChatViewModel(
        ChatService chatService,
        IUserDirectoryProvider userDirectory,
        CurrentUserContext initialUser)
    {
        _chatService = chatService;
        _userDirectory = userDirectory;

        AvailableUsers = [];
        PeerUsers = [];
        CandidateMembers = [];
        Members = [];
        Chats = [];
        Messages = [];
        GroupChatTypes = [ChatType.Team, ChatType.Corporate];

        _selectedCurrentUser = new ChatUserInfo(
            initialUser.UserId,
            initialUser.Login,
            initialUser.DisplayName,
            initialUser.IsActive);

        RefreshCommand = new RelayCommand(_ => _ = LoadChatsAsync());
        OpenDirectChatCommand = new RelayCommand(_ => _ = OpenOrCreateDirectChatAsync(), _ => CanOpenDirectChat());
        CreateGroupChatCommand = new RelayCommand(_ => _ = CreateGroupChatAsync(), _ => CanCreateGroupChat());
        AddMemberCommand = new RelayCommand(_ => _ = AddMemberAsync(), _ => CanAddMember());
        SendMessageCommand = new RelayCommand(_ => _ = SendMessageAsync(), _ => CanSendMessage());

        _pollingTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3)
        };
        _pollingTimer.Tick += async (_, _) => await PollUpdatesAsync();
        _pollingTimer.Start();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string CurrentUserDisplay => _selectedCurrentUser is null
        ? "Пользователь не выбран"
        : $"{_selectedCurrentUser.DisplayName} ({_selectedCurrentUser.Login})";

    public ObservableCollection<ChatUserInfo> AvailableUsers { get; }

    public ObservableCollection<ChatUserInfo> PeerUsers { get; }

    public ObservableCollection<ChatUserInfo> CandidateMembers { get; }

    public ObservableCollection<ChatMemberDto> Members { get; }

    public ObservableCollection<ChatSummaryDto> Chats { get; }

    public ObservableCollection<ChatMessageDto> Messages { get; }

    public IReadOnlyList<ChatType> GroupChatTypes { get; }

    public int TotalUnreadCount => Chats.Sum(c => c.UnreadCount);

    public string TotalUnreadDisplay => $"Непрочитанных: {TotalUnreadCount}";

    public string DraftCharCountDisplay => $"{(_draftMessage?.Length ?? 0)} / {MaxMessageLength}";

    public bool IsGroupChatSelected => _selectedChat is not null && _selectedChat.ChatType != ChatType.Direct;

    public bool IsAutoRefreshEnabled
    {
        get => _isAutoRefreshEnabled;
        set
        {
            if (_isAutoRefreshEnabled == value)
                return;

            _isAutoRefreshEnabled = value;
            if (value)
                _pollingTimer.Start();
            else
                _pollingTimer.Stop();

            OnPropertyChanged();
            StatusMessage = value ? "Автообновление включено (3 сек)" : "Автообновление выключено";
        }
    }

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
                OnPropertyChanged(nameof(IsGroupChatSelected));
                Messages.Clear();
                Members.Clear();
                CandidateMembers.Clear();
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

    public ChatUserInfo? SelectedCandidateMember
    {
        get => _selectedCandidateMember;
        set
        {
            if (_selectedCandidateMember?.UserId == value?.UserId)
                return;

            _selectedCandidateMember = value;
            OnPropertyChanged();
            ((RelayCommand)AddMemberCommand).RaiseCanExecuteChanged();
        }
    }

    public ChatType NewGroupType
    {
        get => _newGroupType;
        set
        {
            if (_newGroupType == value)
                return;

            _newGroupType = value;
            OnPropertyChanged();
        }
    }

    public string NewGroupTitle
    {
        get => _newGroupTitle;
        set
        {
            if (_newGroupTitle == value)
                return;

            _newGroupTitle = value;
            OnPropertyChanged();
            ((RelayCommand)CreateGroupChatCommand).RaiseCanExecuteChanged();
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
            OnPropertyChanged(nameof(IsGroupChatSelected));
            ((RelayCommand)SendMessageCommand).RaiseCanExecuteChanged();
            ((RelayCommand)AddMemberCommand).RaiseCanExecuteChanged();
            if (value is not null)
            {
                _ = LoadMessagesAndMembersAsync(value.ChatId);
            }
            else
            {
                Messages.Clear();
                Members.Clear();
                CandidateMembers.Clear();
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
            OnPropertyChanged(nameof(DraftCharCountDisplay));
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

    public ICommand CreateGroupChatCommand { get; }

    public ICommand AddMemberCommand { get; }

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
        NotifyUnreadChanged();

        if (selectedId.HasValue)
            SelectedChat = Chats.FirstOrDefault(c => c.ChatId == selectedId.Value) ?? Chats.FirstOrDefault();
        else if (Chats.Count > 0)
            SelectedChat = Chats[0];

        StatusMessage = $"Загружено чатов: {Chats.Count}";
    }

    public void StopPolling() => _pollingTimer.Stop();

    public void Dispose() => _pollingTimer.Stop();

    private async Task PollUpdatesAsync()
    {
        if (_isRefreshing || _isInitializing || _selectedCurrentUser is null)
            return;

        _isRefreshing = true;
        try
        {
            var chatsResult = await _chatService.GetUserChatsAsync(_selectedCurrentUser.UserId);
            if (chatsResult.IsSuccess && chatsResult.Data is not null)
            {
                var selectedId = _selectedChat?.ChatId;
                var newCounts = chatsResult.Data.ToDictionary(c => c.ChatId);
                for (var i = 0; i < Chats.Count; i++)
                {
                    if (newCounts.TryGetValue(Chats[i].ChatId, out var updated) && Chats[i] != updated)
                        Chats[i] = updated;
                }

                foreach (var chat in chatsResult.Data.Where(c => Chats.All(existing => existing.ChatId != c.ChatId)))
                    Chats.Insert(0, chat);

                NotifyUnreadChanged();

                if (selectedId.HasValue)
                {
                    var messagesResult = await _chatService.GetMessagesAsync(_selectedCurrentUser.UserId, selectedId.Value);
                    if (messagesResult.IsSuccess && messagesResult.Data is not null && messagesResult.Data.Count != Messages.Count)
                    {
                        Messages.Clear();
                        foreach (var msg in messagesResult.Data)
                            Messages.Add(msg);

                        var mark = await _chatService.MarkChatAsReadAsync(_selectedCurrentUser.UserId, selectedId.Value);
                        if (mark.IsSuccess && mark.Data > 0)
                            ResetUnreadCountInList(selectedId.Value);
                    }
                }
            }
        }
        finally
        {
            _isRefreshing = false;
        }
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

    private bool CanCreateGroupChat() =>
        _selectedCurrentUser is not null &&
        !string.IsNullOrWhiteSpace(_newGroupTitle) &&
        _newGroupTitle.Trim().Length <= 150;

    private bool CanAddMember() =>
        _selectedCurrentUser is not null &&
        _selectedChat is not null &&
        _selectedChat.ChatType != ChatType.Direct &&
        _selectedCandidateMember is not null;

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

    private async Task CreateGroupChatAsync()
    {
        if (_selectedCurrentUser is null)
            return;

        ErrorMessage = string.Empty;
        var memberIds = _newGroupType == ChatType.Corporate
            ? AvailableUsers.Select(u => u.UserId).ToList()
            : [_selectedCurrentUser.UserId];

        var result = await _chatService.CreateGroupChatAsync(
            _selectedCurrentUser.UserId,
            _newGroupType,
            NewGroupTitle,
            _newGroupType == ChatType.Team ? 1 : null,
            memberIds);

        if (!result.IsSuccess || result.Data is null)
        {
            ErrorMessage = result.ErrorMessage ?? "Не удалось создать групповой чат.";
            StatusMessage = "Ошибка";
            return;
        }

        NewGroupTitle = string.Empty;
        Chats.Insert(0, result.Data);
        SelectedChat = result.Data;
        NotifyUnreadChanged();
        StatusMessage = $"Создан чат ({result.Data.ChatType}): {result.Data.Title}";
    }

    private async Task AddMemberAsync()
    {
        if (_selectedCurrentUser is null || _selectedChat is null || _selectedCandidateMember is null)
            return;

        ErrorMessage = string.Empty;
        var result = await _chatService.AddChatMemberAsync(
            _selectedCurrentUser.UserId,
            _selectedChat.ChatId,
            _selectedCandidateMember.UserId);

        if (!result.IsSuccess || result.Data is null)
        {
            ErrorMessage = result.ErrorMessage ?? "Не удалось добавить участника.";
            StatusMessage = "Ошибка";
            return;
        }

        await LoadMembersAsync(_selectedChat.ChatId);
        StatusMessage = $"Добавлен участник: {result.Data.DisplayName}";
    }

    private async Task LoadMessagesAndMembersAsync(int chatId)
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

        await LoadMembersAsync(chatId);
        StatusMessage = $"Сообщений: {Messages.Count} | Участников: {Members.Count}";
    }

    private async Task LoadMembersAsync(int chatId)
    {
        if (_selectedCurrentUser is null)
            return;

        var membersResult = await _chatService.GetChatMembersAsync(_selectedCurrentUser.UserId, chatId);
        if (!membersResult.IsSuccess || membersResult.Data is null)
            return;

        Members.Clear();
        foreach (var member in membersResult.Data)
            Members.Add(member);

        var existingIds = Members.Select(m => m.UserId).ToHashSet();
        CandidateMembers.Clear();
        foreach (var user in AvailableUsers.Where(u => !existingIds.Contains(u.UserId)))
            CandidateMembers.Add(user);

        SelectedCandidateMember = CandidateMembers.FirstOrDefault();
        ((RelayCommand)AddMemberCommand).RaiseCanExecuteChanged();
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

        NotifyUnreadChanged();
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

    private void NotifyUnreadChanged()
    {
        OnPropertyChanged(nameof(TotalUnreadCount));
        OnPropertyChanged(nameof(TotalUnreadDisplay));
    }

    private bool CanSendMessage() =>
        _selectedCurrentUser is not null &&
        _selectedChat is not null &&
        !string.IsNullOrWhiteSpace(_draftMessage) &&
        _draftMessage.Trim().Length <= MaxMessageLength;

    private async Task SendMessageAsync()
    {
        if (_selectedCurrentUser is null || _selectedChat is null)
            return;

        ErrorMessage = string.Empty;
        if (string.IsNullOrWhiteSpace(DraftMessage))
        {
            ErrorMessage = "Сообщение не может быть пустым.";
            return;
        }

        if (DraftMessage.Trim().Length > MaxMessageLength)
        {
            ErrorMessage = $"Превышен лимит длины ({MaxMessageLength} символов).";
            return;
        }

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
