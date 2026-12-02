using System.Text.RegularExpressions;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// Field keys ignore case (docs/plugin-contract.md). The admin command dialog looks controls up by the
/// lower-cased key, so it must render them under the lower-cased key too: a field "Name" rendered as
/// "Name" but searched as "name" is never found, the form submits no arguments and the plugin answers
/// "Name ist erforderlich." although the field is filled (found with a deposit-deduction reason dialog).
/// </summary>
public sealed class AdminPluginCommandFieldKeyTests
{
    [Fact]
    public void EveryRenderedFieldAndFeedbackAttribute_UsesTheLowerCasedKey()
    {
        var script = File.ReadAllText(Path.Combine(ProjectRoot(), "wwwroot", "js", "admin-functions.js"));

        // Only the rendering side (escapeHtml(...)); the selectors that search for a control are not rendered markup.
        var rendered = Regex.Matches(script, @"data-plugin-command-(?:field|feedback)=""' \+ (?<value>escapeHtml\([^+]+?\)) \+");
        Assert.NotEmpty(rendered);
        foreach (Match match in rendered)
        {
            Assert.Contains("toLowerCase()", match.Groups["value"].Value, StringComparison.Ordinal);
        }
    }

    private static string ProjectRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null && !File.Exists(Path.Combine(current.FullName, "ClubGear.csproj")))
        {
            current = current.Parent;
        }

        return current?.FullName ?? throw new InvalidOperationException("ClubGear.csproj not found.");
    }
}
