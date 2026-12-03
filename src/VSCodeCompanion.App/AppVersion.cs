using System.Reflection;
namespace VSCodeCompanion.App;

public static class AppVersion
{
    public static string Display { get; } = typeof(AppVersion).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? typeof(AppVersion).Assembly.GetName().Version?.ToString(3) ?? "unknown";
    public static string WindowTitle(string? title) => $"{title ?? "VSCodeCompanion"} · v{Display}";
}
