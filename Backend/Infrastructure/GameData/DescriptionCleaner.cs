using System.Globalization;
using System.Text.RegularExpressions;

namespace Infrastructure.GameData;

/// <summary>
/// Turns CommunityDragon's templated ability/trait text into plain readable strings:
/// resolves <c>@Var@</c> / <c>@Var*factor@</c> tokens against a variable map, drops icon markers
/// (<c>%i:scaleAP%</c>), tag markup (<c>&lt;TFTBonus&gt;</c>), keyword refs (<c>{{...}}</c>) and
/// advanced conditional blocks. Unresolved tokens are dropped rather than shown as noise.
/// </summary>
public static partial class DescriptionCleaner
{
    private static readonly string[] Prefixes = ["Modified", "Total", "Base", "Bonus", "Enhanced"];

    /// <summary>Resolve a token name against the variable map, tolerating computed prefixes and suffixes.</summary>
    private static double? Resolve(string name, IReadOnlyDictionary<string, double> vars)
    {
        if (vars.TryGetValue(name, out double exact)) return exact;
        foreach (string p in Prefixes)
            if (name.StartsWith(p, StringComparison.Ordinal) && vars.TryGetValue(name[p.Length..], out double v))
                return v;
        foreach ((string k, double val) in vars)
            if (name.EndsWith(k, StringComparison.Ordinal) || k.EndsWith(name, StringComparison.Ordinal))
                return val;
        return null;
    }

    public static string? Clean(string? desc, IReadOnlyDictionary<string, double> vars)
    {
        if (string.IsNullOrWhiteSpace(desc)) return null;

        string s = desc.Replace("&nbsp;", " ", StringComparison.Ordinal);
        s = BrTag().Replace(s, "\n");
        s = MainTextBlock().Replace(s, "");
        s = KeywordRef().Replace(s, "");                 // {{TFT17_...}}

        s = TokenRx().Replace(s, m =>
        {
            Match parts = TokenParts().Match(m.Groups[1].Value);
            if (!parts.Success) return "";
            string name = parts.Groups[1].Value.Split('.')[0];
            double? x = Resolve(name, vars);
            if (x is null) return "";
            if (parts.Groups[3].Success) x *= double.Parse(parts.Groups[3].Value, CultureInfo.InvariantCulture);
            double v = x.Value;
            return Math.Abs(v - Math.Round(v)) < 1e-6
                ? ((long)Math.Round(v)).ToString(CultureInfo.InvariantCulture)
                : v.ToString("0.##", CultureInfo.InvariantCulture);
        });

        s = IconToken().Replace(s, "");                  // %i:scaleAP%
        s = AnyTag().Replace(s, "");                     // leftover <...>
        s = EmptyParens().Replace(s, "");                // "()" left by removed icons
        s = Spaces().Replace(s, " ");
        s = LineTrim().Replace(s, "\n");
        s = BlankLines().Replace(s, "\n");
        return s.Trim();
    }

    /// <summary>Drop the per-breakpoint <c>&lt;row&gt;</c> lines, leaving the general trait effect text.</summary>
    public static string? StripRows(string? desc) => desc is null ? null : RowBlock().Replace(desc, "");

    [GeneratedRegex(@"<row>.*?</row>", RegexOptions.IgnoreCase | RegexOptions.Singleline)] private static partial Regex RowBlock();
    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase)] private static partial Regex BrTag();
    [GeneratedRegex(@"<mainText.*?</mainText>", RegexOptions.IgnoreCase | RegexOptions.Singleline)] private static partial Regex MainTextBlock();
    [GeneratedRegex(@"\{\{[^}]+\}\}")] private static partial Regex KeywordRef();
    [GeneratedRegex(@"@([^@]+)@")] private static partial Regex TokenRx();
    [GeneratedRegex(@"([A-Za-z0-9_.]+)(\*([0-9.]+))?")] private static partial Regex TokenParts();
    [GeneratedRegex(@"%i:[^%]+%")] private static partial Regex IconToken();
    [GeneratedRegex(@"<[^>]+>")] private static partial Regex AnyTag();
    // "()" and label-only leftovers like "(Total Takedowns: )" after a token was dropped.
    [GeneratedRegex(@"\(\s*([^()]*?:\s*)?\)")] private static partial Regex EmptyParens();
    [GeneratedRegex(@"[ \t]+")] private static partial Regex Spaces();
    [GeneratedRegex(@" *\n *")] private static partial Regex LineTrim();
    [GeneratedRegex(@"\n{2,}")] private static partial Regex BlankLines();
}
