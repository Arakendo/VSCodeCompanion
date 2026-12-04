using System.Text;
using System.Text.RegularExpressions;

namespace VSCodeCompanion.App.Localization;

/// <summary>Development layout stress text; never used for documents or stored data.</summary>
public static class PseudoLocalization
{
    public static string Expand(string template)
    {
        var result = new StringBuilder("[!");
        var letters = 0;
        foreach (Match part in Regex.Matches(template, @"\{\{|\}\}|\{[^{}]*\}|[^{}]+|[{}]"))
        {
            if (part.Value.StartsWith('{') || part.Value.StartsWith('}')) { result.Append(part.Value); continue; }
            foreach (var c in part.Value)
            {
                result.Append(c switch { 'a' => 'á', 'e' => 'ë', 'i' => 'ï', 'o' => 'ô', 'u' => 'ü', 'A' => 'Á', 'E' => 'Ë', 'I' => 'Ï', 'O' => 'Ô', 'U' => 'Ü', _ => c });
                if (char.IsLetter(c)) letters++;
            }
        }
        result.Append('~', (int)Math.Ceiling(letters * .35));
        return result.Append("!]").ToString();
    }
}
