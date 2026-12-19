using System.Windows;
using TopWorkspace.Chats.Contracts;
using TopWorkspace.Chats.Wpf.Services;
using TopWorkspace.Chats.Wpf.ViewModels;

namespace TopWorkspace.Chats.Wpf;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        var userDirectory = new InMemoryUserDirectoryProvider();
        var repository = new InMemoryChatRepository(userDirectory);
        var chatService = new ChatService(repository);
        var currentUser = new CurrentUserContext(1, "k.ivanov", "Иванов Кирилл", true);

        var viewModel = new ChatViewModel(chatService, userDirectory, currentUser);
        ChatControl.DataContext = viewModel;

        Loaded += async (_, _) => await viewModel.InitializeAsync();
    }
}
