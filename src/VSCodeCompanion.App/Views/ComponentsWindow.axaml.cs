using Avalonia.Controls;
namespace VSCodeCompanion.App.Views;
public partial class ComponentsWindow : Window
{
    public ComponentsWindow() { InitializeComponent(); Title = AppVersion.WindowTitle(Title); }
}
