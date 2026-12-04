using VSCodeCompanion.App.Localization;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace VSCodeCompanion.App.ViewModels;

public partial class ManageProjectViewModel : LocalizedViewModel, IDisposable
{
    private readonly MainWindowViewModel host;
    public Guid ProjectId { get; }
    [ObservableProperty] private ProjectViewModel project;
    [ObservableProperty] private string displayName;
    [ObservableProperty] private string status = Loc.Get("Project.EditHelp");
    [ObservableProperty] private bool isWorking;
    public bool CanEdit => host.CanEdit && !IsWorking && host.FindProject(ProjectId) is not null;
    public event Action? Removed;
    public ManageProjectViewModel(MainWindowViewModel host, ProjectViewModel project)
    {
        this.host = host; this.project = project; displayName = project.Name; ProjectId = project.Entry.Id;
        host.PropertyChanged += HostChanged;
    }
    private void HostChanged(object? sender, PropertyChangedEventArgs args) => OnPropertyChanged(nameof(CanEdit));
    partial void OnIsWorkingChanged(bool value) => OnPropertyChanged(nameof(CanEdit));
    [RelayCommand]
    private async Task SaveAsync()
    {
        if (!CanEdit) return;
        IsWorking = true;
        try
        {
            var saved = await host.RenameProjectByIdAsync(ProjectId, DisplayName);
            Project = host.FindProject(ProjectId) ?? Project;
            Status = saved ? Loc.Get("Project.NameSaved") : host.Notice;
        }
        finally { IsWorking = false; }
    }
    [RelayCommand]
    private async Task RemoveAsync()
    {
        if (!CanEdit) return;
        IsWorking = true;
        try
        {
            if (await host.RemoveProjectByIdAsync(ProjectId)) Removed?.Invoke();
            else Status = host.Notice;
        }
        finally { IsWorking = false; }
    }
    public async Task LocateAsync(string path)
    {
        if (!CanEdit) return;
        IsWorking = true;
        try
        {
            await host.RelocateProjectAsync(ProjectId, path);
            Project = host.FindProject(ProjectId) ?? Project;
            Status = host.StatusMessage + (host.HasNotice ? $" · {host.Notice}" : "");
        }
        finally { IsWorking = false; }
    }
    public void Dispose() => host.PropertyChanged -= HostChanged;
}
