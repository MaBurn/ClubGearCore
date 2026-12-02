using System.Text.RegularExpressions;
using Xunit;

namespace ClubGear.ArchitectureTests.Layout;

/// <summary>
/// Razor treats "x@Expr" (a letter or digit directly before @) as an e-mail address and emits it
/// verbatim, so the admin plugin list showed "v@plugin.PluginVersion" instead of the version.
/// Such expressions must be written as "x@(Expr)".
/// </summary>
public class RazorEmailLiteralTests
{
    // An identifier followed by "(" or ".Member" is code; a real address ends in a lowercase domain.
    private static readonly Regex SwallowedExpression = new(@"[A-Za-z0-9]@[A-Za-z_]\w*(\(|\.[A-Z])");

    [Fact]
    public void Views_Do_Not_Glue_A_Razor_Expression_To_Preceding_Text()
    {
        var offenders = Directory
            .EnumerateFiles(GetProjectFilePath("Views"), "*.cshtml", SearchOption.AllDirectories)
            .SelectMany(path => File.ReadLines(path).Select((line, index) => (path, line, number: index + 1)))
            .Where(entry => SwallowedExpression.IsMatch(entry.line))
            .Select(entry => $"{Path.GetFileName(entry.path)}:{entry.number}: {entry.line.Trim()}")
            .ToList();

        Assert.True(offenders.Count == 0, "Razor renders these literally; use @(...):\n" + string.Join("\n", offenders));
    }

    [Theory]
    [InlineData("<span>v@plugin.PluginVersion</span>", true)]
    [InlineData("E-Mail@Html.Raw(x)", true)]
    [InlineData("<span>v@(plugin.PluginVersion)</span>", false)]
    [InlineData("<a href=\"mailto:info@clubgear.de\">", false)]
    public void Pattern_Distinguishes_Code_From_Addresses(string line, bool expected)
        => Assert.Equal(expected, SwallowedExpression.IsMatch(line));

    private static string GetProjectFilePath(params string[] segments)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "ClubGear.csproj")))
            {
                return Path.Combine(new[] { current.FullName }.Concat(segments).ToArray());
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Projektwurzel mit ClubGear.csproj wurde nicht gefunden.");
    }
}
