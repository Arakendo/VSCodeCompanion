using Avalonia.Controls;
using VSCodeCompanion.App.ViewModels;

namespace VSCodeCompanion.App.Views;

public partial class ScratchpadWindow : Window
{
    private bool saved, saving;
    public ScratchpadWindow() => InitializeComponent();
    public ScratchpadWindow(GitWorkspaceViewModel model) : this()
    {
        DataContext = model;
        Closing += async (_, args) =>
        {
            if (saved) return;
            args.Cancel = true;
            if (saving) return;
            saving = true;
            try { if (await model.SaveAsync()) { saved = true; Close(); } }
            finally { saving = false; }
        };
    }
}
