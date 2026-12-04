using System.Globalization;
using System.Resources;
using Avalonia.Media;
using Avalonia.Markup.Xaml;
using Avalonia.Data.Converters;
using Avalonia.Data;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("VSCodeCompanion.Tests")]

namespace VSCodeCompanion.App.Localization;

public static class Loc
{
    private static readonly CultureInfo systemCulture = CultureInfo.CurrentUICulture;
    internal static CultureInfo? ActiveCulture { get; private set; }
    private static CultureInfo Culture => ActiveCulture ?? CultureInfo.CurrentUICulture;
    public static LanguageSource Source { get; } = new();
    private static readonly List<WeakReference<LocalizedViewModel>> models = [];
    internal static void Register(LocalizedViewModel model) { lock (models) models.Add(new(model)); }
    internal static void RestoreCulture(CultureInfo? culture)
    {
        ActiveCulture = culture;
        Source.Refresh();
        WeakReference<LocalizedViewModel>[] snapshot;
        lock (models) { models.RemoveAll(r => !r.TryGetTarget(out _)); snapshot = models.ToArray(); }
        foreach (var reference in snapshot)
            if (reference.TryGetTarget(out var model)) model.RefreshLanguage();
    }
    private static readonly ResourceManager Resources = new("VSCodeCompanion.App.Localization.Strings", typeof(Loc).Assembly);
    public static string Language => Culture.TwoLetterISOLanguageName == "ar" ? "ar" : "en";
    public static FlowDirection Direction => Language == "ar" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    public static string ResolveLanguage(string? preference, CultureInfo systemCulture) =>
        preference is "en" or "ar" ? preference : systemCulture.TwoLetterISOLanguageName == "ar" ? "ar" : "en";
    public static void Configure(string? preference)
    {
        var culture = CultureInfo.GetCultureInfo(ResolveLanguage(preference, systemCulture));
#if DEBUG
        if (Environment.GetEnvironmentVariable("VSCODECOMPANION_PSEUDOLOCALIZE") == "1")
            culture = CultureInfo.GetCultureInfo("qps-ploc");
#endif
        RestoreCulture(culture);
        // Regional formatting is deliberately independent of the UI language.
    }
    public static string Get(string key)
    {
        var text = Resources.GetString(key, Culture) ?? $"[{key}]";
#if DEBUG
        if (Culture.Name.Equals("qps-ploc", StringComparison.OrdinalIgnoreCase)) return PseudoLocalization.Expand(text);
#endif
        return text;
    }
    public static string Format(string key, params object[] arguments) => string.Format(CultureInfo.CurrentCulture, Get(key), arguments);
}

public sealed class TextExtension : MarkupExtension
{
    public string Key { get; set; } = "";
    public bool IncludeVersion { get; set; }
    public override object ProvideValue(IServiceProvider serviceProvider) => new Binding($"[{Key}]")
    { Source = Loc.Source, Mode = BindingMode.OneWay, Converter = IncludeVersion ? new WindowTitleConverter() : null };
}

public sealed class LanguageSource : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public int Revision { get; private set; }
    public FlowDirection Direction => Loc.Direction;
    public string this[string key] => Loc.Get(key);
    internal void Refresh()
    {
        Revision++;
        foreach (var property in new[] { "Item", "Item[]", nameof(Direction), nameof(Revision) })
            PropertyChanged?.Invoke(this, new(property));
    }
}

public abstract class LocalizedViewModel : ObservableObject
{
    protected LocalizedViewModel() => Loc.Register(this);
    internal void RefreshLanguage() => OnPropertyChanged((string?)null);
}

public sealed class WindowTitleConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => AppVersion.WindowTitle(value?.ToString() ?? "");
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

// Display only: these keys never replace persisted theme/terminal/filter values.
public sealed class OptionConverter : IValueConverter, IMultiValueConverter
{
    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) => Convert(values.FirstOrDefault(), targetType, parameter, culture);
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is string text
        ? text switch
        {
            "Commits / branches" => Loc.Get("Compare.Commits"), "Staged changes" => Loc.Get("Compare.Staged"), "Unstaged changes" => Loc.Get("Compare.Unstaged"),
            "Dark" => Loc.Get("Option.Dark"), "Light" => Loc.Get("Option.Light"), "System" => Loc.Get("Option.System"),
            "Automatic" => Loc.Get("Option.Automatic"), "Name" => Loc.Get("Option.Name"), "Last opened" => Loc.Get("Option.LastOpened"),
            "All technologies" => Loc.Get("Option.AllTechnologies"), "All Git states" => Loc.Get("Option.AllGitStates"),
            "Clean" => Loc.Get("Option.Clean"), "Modified" => Loc.Get("Option.Modified"), "Untracked" => Loc.Get("Option.Untracked"),
            "Conflicts" => Loc.Get("Option.Conflicts"), "Detached HEAD" => Loc.Get("Option.DetachedHead"),
            "No commits" => Loc.Get("Option.NoCommits"), "Not a repository" => Loc.Get("Option.NotRepository"),
            "Unavailable" => Loc.Get("Option.Unavailable"), _ => text
        } : value;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class LanguageOption(string code, string label) : LocalizedViewModel
{
    public string Code { get; } = code;
    public string Label => Code == "system" ? Loc.Get("Language.System") : label;
    public override string ToString() => Label;
}
