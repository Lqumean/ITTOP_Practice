using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using TopWorkspace.Chats.Contracts;

namespace TopWorkspace.Chats.Wpf.ViewModels;

public sealed class ChatViewModel : INotifyPropertyChanged
{
    private readonly IChatService _chatService;
    private readonly CurrentUserContext _currentUser;

    private ChatSummaryDto? _selectedChat;
    private string _draftMessage = string.Empty;
    private string _statusMessage = "Готово";
    private string _errorMessage = string.Empty;

    public ChatViewModel(IChatService chatService, CurrentUserContext currentUser)
    {
        _chatService = chatService;
        _currentUser = currentUser;

        Chats = [];
        Messages = [];

        RefreshCommand = new RelayCommand(_ => _ = LoadChatsAsync());
        SendMessageCommand = new RelayCommand(_ => _ = SendMessageAsync(), _ => CanSendMessage());
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string CurrentUserDisplay => $"{_currentUser.DisplayName} ({_currentUser.Login})";

    public ObservableCollection<ChatSummaryDto> Chats { get; }

    public ObservableCollection<ChatMessageDto> Messages { get; }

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

    public ICommand SendMessageCommand { get; }

    public async Task LoadChatsAsync()
    {
        ErrorMessage = string.Empty;
        StatusMessage = "Загрузка списка чатов...";

        var result = await _chatService.GetUserChatsAsync(_currentUser.UserId);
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
            SelectedChat = Chats.FirstOrDefault(c => c.ChatId == selectedId.Value);
        else if (Chats.Count > 0)
            SelectedChat = Chats[0];

        StatusMessage = $"Загружено чатов: {Chats.Count}";
    }

    private async Task LoadMessagesAndMarkReadAsync(int chatId)
    {
        ErrorMessage = string.Empty;
        var result = await _chatService.GetMessagesAsync(_currentUser.UserId, chatId);
        if (!result.IsSuccess || result.Data is null)
        {
            ErrorMessage = result.ErrorMessage ?? "Ошибка загрузки сообщений.";
            StatusMessage = "Ошибка";
            return;
        }

        Messages.Clear();
        foreach (var msg in result.Data)
            Messages.Add(msg);

        await _chatService.MarkChatAsReadAsync(_currentUser.UserId, chatId);
        StatusMessage = $"Сообщений в чате: {Messages.Count}";
    }

    private bool CanSendMessage() =>
        _selectedChat is not null && !string.IsNullOrWhiteSpace(_draftMessage);

    private async Task SendMessageAsync()
    {
        if (_selectedChat is null)
            return;

        ErrorMessage = string.Empty;
        var sendResult = await _chatService.SendMessageAsync(_currentUser.UserId, _selectedChat.ChatId, DraftMessage);
        if (!sendResult.IsSuccess || sendResult.Data is null)
        {
            ErrorMessage = sendResult.ErrorMessage ?? "Не удалось отправить сообщение.";
            StatusMessage = "Ошибка отправки";
            return;
        }

        DraftMessage = string.Empty;
        Messages.Add(sendResult.Data);
        StatusMessage = "Сообщение отправлено";
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
