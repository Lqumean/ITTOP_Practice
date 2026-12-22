using System.Windows;
using TopWorkspace.Chats.Contracts;
using TopWorkspace.Chats.Wpf.Services;

namespace TopWorkspace.Chats.Wpf;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        var currentUser = new CurrentUserContext(1, "k.ivanov", "Иванов Кирилл", true);
        var options = new DatabaseOptions();
        var (_, viewModel) = ChatModuleFactory.Create(currentUser, options);

        ChatControl.DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.InitializeAsync();
    }
}
