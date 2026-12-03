using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using VSCodeCompanion.Core;

namespace VSCodeCompanion.App.Controls;

/// <summary>Offline, read-only Monaco host. No repository commands are exposed to JavaScript.</summary>
public sealed class CodeViewer : UserControl
{
    public static readonly StyledProperty<string> TextProperty = AvaloniaProperty.Register<CodeViewer, string>(nameof(Text), "");
    public static readonly StyledProperty<string> FileNameProperty = AvaloniaProperty.Register<CodeViewer, string>(nameof(FileName), "");
    public static readonly StyledProperty<bool> IsPatchProperty = AvaloniaProperty.Register<CodeViewer, bool>(nameof(IsPatch), true);
    public static readonly StyledProperty<GitFileDiff?> DiffProperty = AvaloniaProperty.Register<CodeViewer, GitFileDiff?>(nameof(Diff));
    public GitFileDiff? Diff { get => GetValue(DiffProperty); set => SetValue(DiffProperty, value); }
    public string Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public string FileName { get => GetValue(FileNameProperty); set => SetValue(FileNameProperty, value); }
    public bool IsPatch { get => GetValue(IsPatchProperty); set => SetValue(IsPatchProperty, value); }
    private readonly TextBox fallback = new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, FontFamily = new FontFamily("Consolas"), FontSize = 13 };
    private readonly TextBlock status = new() { FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
    private readonly Grid surface = new();
    private NativeWebView? web;
    private bool ready, attached, plain;
    private int generation;
    private readonly Button previous, next;

    public CodeViewer()
    {
        AutomationProperties.SetName(fallback, "Read-only source fallback");
        ScrollViewer.SetHorizontalScrollBarVisibility(fallback, Avalonia.Controls.Primitives.ScrollBarVisibility.Auto);
        surface.Children.Add(fallback);
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 0, 0, 5) };
        previous = ActionButton("circle-arrow-up", "Previous change", () => Move(-1));
        next = ActionButton("circle-arrow-up", "Next change", () => Move(1));
        ((LucideIcon)next.Content!).RenderTransform = new RotateTransform(180);
        toolbar.Children.Add(previous); toolbar.Children.Add(next);
        toolbar.Children.Add(ActionButton("code-xml", "Toggle plain text fallback", () => { plain = !plain; UpdateVisibility(); }));
        toolbar.Children.Add(status);
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        grid.Children.Add(toolbar); Grid.SetRow(surface, 1); grid.Children.Add(surface); Content = grid;
        SizeChanged += (_, _) => UpdateVisibility();
        UpdateVisibility();
    }

    private static Button ActionButton(string icon, string label, Action action)
    {
        var button = new Button { Content = new LucideIcon { Kind = icon, Width = 16, Height = 16 }, Padding = new Thickness(6) };
        ToolTip.SetTip(button, label); AutomationProperties.SetName(button, label);
        button.Click += (_, _) => action(); return button;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty || change.Property == FileNameProperty || change.Property == IsPatchProperty || change.Property == DiffProperty)
        { fallback.Text = Diff is { } diff ? diff.Available ? $"BEFORE\n{diff.Before}\n\nAFTER\n{diff.After}" : diff.Description : Text; _ = SendDocumentAsync(); UpdateVisibility(); }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e); attached = true;
        var version = ++generation;
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            var page = new Uri(Path.Combine(AppContext.BaseDirectory, "WebAssets", "index.html"));
            if (!File.Exists(page.LocalPath)) { status.Text = "Editor assets missing · plain text"; return; }
            web = new NativeWebView();
            web.EnvironmentRequested += (_, args) =>
            {
                args.EnableDevTools = false;
                if (args is WindowsWebView2EnvironmentRequestedEventArgs windows)
                {
                    windows.UserDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VSCodeCompanion", "webview");
                    windows.IsInPrivateModeEnabled = true;
                }
            };
            web.NavigationStarted += (_, args) => { if (args.Request != page) args.Cancel = true; };
            web.NewWindowRequested += (_, args) => args.Handled = true;
            web.ProcessTerminated += (_, _) => Fail(new IOException("The editor browser process stopped."));
            web.WebMessageReceived += (_, args) =>
            {
                if (args.Body != "ready" || !attached || version != generation) return;
                ready = true; UpdateVisibility(); _ = SendDocumentAsync();
            };
            surface.Children.Add(web); web.Source = page; UpdateVisibility();
            _ = CheckStartupAsync(version);
        }
        catch (Exception ex) { Fail(ex); }
    }

    private async Task CheckStartupAsync(int version)
    {
        await Task.Delay(TimeSpan.FromSeconds(12));
        if (attached && generation == version && !ready)
        { plain = true; UpdateVisibility(); status.Text = "Monaco unavailable · plain text (WebView2 required)"; }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        attached = ready = false; generation++;
        if (web is not null) surface.Children.Remove(web);
        web = null;
        base.OnDetachedFromVisualTree(e);
    }

    private async Task SendDocumentAsync()
    {
        if (!ready || web is null) return;
        try
        {
            var payload = JsonSerializer.Serialize(new { text = Diff is { Available: false } ? Diff.Description : Text, name = Diff?.Name ?? FileName, patch = Diff is null && IsPatch, diff = Diff?.Available == true, before = Diff?.Before, after = Diff?.After });
            await web.InvokeScript("window.companion.setDocument(" + payload + ");");
        }
        catch (Exception ex) { Fail(ex); }
    }

    private async void Move(int direction)
    {
        if (!ready || web is null) return;
        try { await web.InvokeScript($"window.companion.move({direction});"); }
        catch (Exception ex) { Fail(ex); }
    }

    private void Fail(Exception ex)
    {
        ready = false; plain = true; UpdateVisibility(); status.Text = "Editor unavailable · plain text";
        Program.Log.Write("editor", ex.GetType().Name + ": " + ex.Message);
    }

    private void UpdateVisibility()
    {
        fallback.IsVisible = plain || !ready;
        // Keep the host visible while initializing; native controls need attachment to create the browser.
        if (web is not null) web.IsVisible = !plain;
        previous.IsEnabled = next.IsEnabled = ready && !plain && IsPatch;
        status.Text = (plain ? "Plain text" : ready ? "Monaco" : "Loading Monaco…") + (Diff?.Available == true ? Bounds.Width < 700 ? " · inline: − before / + after" : " · Before ← → After" : Diff is not null ? " · preview unavailable" : IsPatch ? " · patch context · + added / − removed" : " · read-only file");
    }
}
