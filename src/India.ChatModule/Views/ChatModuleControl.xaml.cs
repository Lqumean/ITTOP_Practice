using System.Windows.Controls;
using System.Windows.Input;
using TopWorkspace.Chats.Wpf.ViewModels;

namespace TopWorkspace.Chats.Wpf.Views;

public partial class ChatModuleControl : UserControl
{
    public ChatModuleControl()
    {
        InitializeComponent();
        Unloaded += (_, _) =>
        {
            if (DataContext is ChatViewModel vm)
                vm.StopPolling();
        };
    }

    private void MessageBox_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter &&
            Keyboard.Modifiers == ModifierKeys.None &&
            DataContext is ChatViewModel vm &&
            vm.SendMessageCommand.CanExecute(null))
        {
            vm.SendMessageCommand.Execute(null);
            e.Handled = true;
        }
    }
}
