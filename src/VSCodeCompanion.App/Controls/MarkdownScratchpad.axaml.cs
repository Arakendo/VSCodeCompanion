using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Threading;
using VSCodeCompanion.App.Localization;

namespace VSCodeCompanion.App.Controls;

public partial class MarkdownScratchpad : UserControl
{
    public static readonly StyledProperty<string> TextProperty = AvaloniaProperty.Register<MarkdownScratchpad, string>(nameof(Text), "", defaultBindingMode: BindingMode.TwoWay);
    public string Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    private readonly DispatcherTimer debounce = new() { Interval = TimeSpan.FromMilliseconds(200) };
    public bool IsPreview { get; private set; }
    public MarkdownScratchpad()
    {
        InitializeComponent();
        debounce.Tick += (_, _) => { debounce.Stop(); RefreshPreview(); };
        SetPreview(false);
    }
    public void SetPreview(bool preview)
    {
        IsPreview = preview;
        SourceEditor.IsVisible = !preview; PreviewScroller.IsVisible = preview;
        EditButton.IsEnabled = preview; PreviewButton.IsEnabled = !preview;
        ModeLabel.Text = Loc.Get(preview ? "Markdown.Preview" : "Markdown.Edit");
        if (preview) RefreshPreview(); else debounce.Stop();
    }
    private void EditClick(object? sender, RoutedEventArgs e) => SetPreview(false);
    private void PreviewClick(object? sender, RoutedEventArgs e) => SetPreview(true);
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty && IsPreview) { debounce.Stop(); debounce.Start(); }
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e); Loc.Source.PropertyChanged += LanguageChanged;
        SetPreview(IsPreview);
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        debounce.Stop(); Loc.Source.PropertyChanged -= LanguageChanged;
        base.OnDetachedFromVisualTree(e);
    }
    private void LanguageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LanguageSource.Revision)) SetPreview(IsPreview);
    }
    private void RefreshPreview()
    {
        try { PreviewScroller.Content = MarkdownPreview.Render(Text ?? ""); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        { PreviewScroller.Content = new TextBlock { Text = Loc.Get("Markdown.Failed"), TextWrapping = Avalonia.Media.TextWrapping.Wrap }; }
    }
}
