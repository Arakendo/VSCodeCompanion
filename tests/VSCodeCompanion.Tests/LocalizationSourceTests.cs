using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace VSCodeCompanion.Tests;

public class LocalizationSourceTests
{
    [Fact]
    public void SourceResourcesHaveUniqueMatchingKeysAndLiteralReferencesResolve()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "VSCodeCompanion.slnx"))) root = root.Parent;
        Assert.NotNull(root);
        var app = Path.Combine(root.FullName, "src", "VSCodeCompanion.App");
        Dictionary<string, string> Read(string file)
        {
            var entries = XDocument.Load(Path.Combine(app, "Localization", file)).Root!.Elements("data").ToArray();
            var duplicates = entries.GroupBy(e => (string)e.Attribute("name")!).Where(g => g.Count() > 1).Select(g => g.Key);
            Assert.Empty(duplicates);
            return entries.ToDictionary(e => (string)e.Attribute("name")!, e => (string)e.Element("value")!);
        }
        var english = Read("Strings.resx");
        var arabic = Read("Strings.ar.resx");
        Assert.Equal(english.Keys.Order(), arabic.Keys.Order());
        foreach (var file in Directory.EnumerateFiles(app, "*", SearchOption.AllDirectories)
            .Where(p => Path.GetExtension(p) is ".cs" or ".axaml")
            .Where(p => !p.Split(Path.DirectorySeparatorChar).Any(s => s is "bin" or "obj")))
        {
            var source = File.ReadAllText(file);
            var keys = Regex.Matches(source, "Loc\\.(?:Get|Format)\\(\"([^\"]+)\"").Select(m => m.Groups[1].Value)
                .Concat(Regex.Matches(source, @"\{l:Text\s+Key=([^},\s]+)(?:,[^}]*)?\}").Select(m => m.Groups[1].Value));
            foreach (var key in keys) Assert.True(english.ContainsKey(key), $"Missing resource {key} in {Path.GetFileName(file)}");
        }
        // This deliberately covers literal lookup sites only; dynamically chosen keys
        // remain covered by view-model tests and the paired resource-set check.
    }
}
