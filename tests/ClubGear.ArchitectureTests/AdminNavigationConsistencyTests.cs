using System.Text.RegularExpressions;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// The red thread of the administration area: the Administration menu is its table of contents.
/// Every function has exactly one entry there, named like the page or tab it opens (menu label =
/// window title = heading, or tab name), every page starts with the same head, and nothing
/// half-finished or misspelled sits in between.
/// </summary>
public sealed partial class AdminNavigationConsistencyTests
{
    private static readonly Regex AdminLink = AdminLinkPattern();

    [GeneratedRegex("""new NavigationLink\("(?<label>[^"]+)", Url\.Action\("(?<action>\w+)", "(?<controller>\w+)"(?:, new \{ tab = "(?<tab>\w+)" \})?\)!, Section: "(?<section>[^"]+)"\)""")]
    private static partial Regex AdminLinkPattern();

    public static IEnumerable<object[]> AdminMenuLinks()
    {
        var layout = File.ReadAllText(GetProjectFilePath("Views", "Shared", "_Layout.cshtml"));
        var links = AdminLink.Matches(layout).Select(m => new object[]
        {
            m.Groups["label"].Value, m.Groups["action"].Value, m.Groups["controller"].Value, m.Groups["section"].Value, m.Groups["tab"].Value
        }).ToList();

        Assert.NotEmpty(links);
        return links;
    }

    [Theory]
    [MemberData(nameof(AdminMenuLinks))]
    public void MenuLabel_IsThePageTitle_OrTheTabName(string label, string action, string controller, string section, string tab)
    {
        var viewPath = ResolveView(controller, action);
        var view = File.ReadAllText(viewPath);

        if (tab.Length > 0)
        {
            // A tab of the Functions page: the label is the tab's name, and the tab exists.
            Assert.Contains($"(\"{tab}\", \"{label}\")", view, StringComparison.Ordinal);
            return;
        }

        Assert.Contains($"ViewData[\"Title\"] = \"{label}\";", view, StringComparison.Ordinal);

        // The heading is the title: either the shared admin head or a heading that prints it.
        Assert.True(
            view.Contains("<partial name=\"_AdminPageHeader\"", StringComparison.Ordinal)
            || Regex.IsMatch(view, """<h1[^>]*>@ViewData\["Title"\]</h1>"""),
            $"{Path.GetFileName(viewPath)} must show its title as the page heading.");

        Assert.False(string.IsNullOrWhiteSpace(section));
    }

    [Fact]
    public void EveryFunctionsTab_HasItsOwnMenuEntry()
    {
        var layout = File.ReadAllText(GetProjectFilePath("Views", "Shared", "_Layout.cshtml"));
        var view = File.ReadAllText(GetProjectFilePath("Views", "Admin", "Functions.cshtml"));
        var tabsLine = Regex.Match(view, @"var tabs = new\[\] \{(?<tabs>[^}]+)\};").Groups["tabs"].Value;
        var tabs = Regex.Matches(tabsLine, @"\(""(?<key>\w+)"", ""(?<label>[^""]+)""\)")
            .Select(m => (Key: m.Groups["key"].Value, Label: m.Groups["label"].Value))
            .ToList();

        Assert.NotEmpty(tabs);
        var menuTabs = AdminLink.Matches(layout)
            .Where(m => m.Groups["tab"].Success)
            .Select(m => (Key: m.Groups["tab"].Value, Label: m.Groups["label"].Value))
            .ToList();

        // One function, one place: a tab without a menu entry (or the reverse) would be findable only
        // from one side.
        Assert.Equal(tabs.OrderBy(t => t.Key), menuTabs.OrderBy(t => t.Key));
    }

    [Fact]
    public void MenuLabels_AreUnique_AndGroupedIntoSections()
    {
        var layout = File.ReadAllText(GetProjectFilePath("Views", "Shared", "_Layout.cshtml"));
        var links = AdminLink.Matches(layout).Select(m => (Label: m.Groups["label"].Value, Section: m.Groups["section"].Value)).ToList();

        Assert.Equal(links.Count, links.Select(l => l.Label).Distinct().Count());

        // Links of one section are consecutive, otherwise the menu would repeat a heading.
        var sectionOrder = links.Select(l => l.Section).Aggregate(new List<string>(), (acc, s) => { if (acc.Count == 0 || acc[^1] != s) acc.Add(s); return acc; });
        Assert.Equal(sectionOrder.Count, sectionOrder.Distinct().Count());
    }

    [Fact]
    public void AdminFunctions_HasNoPlaceholderTabs_AndNoSecondHomeForOtherPages()
    {
        var view = File.ReadAllText(GetProjectFilePath("Views", "Admin", "Functions.cshtml"));

        // "Bereich vorbereitet" tabs were dead ends; Mitgliedsarten and Plugins have their own pages.
        Assert.DoesNotContain("Bereich vorbereitet", view, StringComparison.Ordinal);
        Assert.DoesNotContain("in Arbeit", view, StringComparison.Ordinal);
        Assert.DoesNotContain("MembershipTypes", view, StringComparison.Ordinal);

        // One neutral card style: no per-card colour.
        Assert.DoesNotContain("ThemeCssClass", view, StringComparison.Ordinal);
        Assert.DoesNotContain("bg-@card", view, StringComparison.Ordinal);
    }

    [Fact]
    public void AdminViews_AreWrittenWithRealGermanUmlauts()
    {
        var views = new[]
            {
                Directory.GetFiles(GetProjectFilePath("Views", "Admin"), "*.cshtml", SearchOption.AllDirectories),
                Directory.GetFiles(GetProjectFilePath("Views", "PluginAdmin"), "*.cshtml"),
                Directory.GetFiles(GetProjectFilePath("Views", "NavigationAdmin"), "*.cshtml"),
                Directory.GetFiles(GetProjectFilePath("Views", "Shared"), "_Nav*.cshtml"),
                Directory.GetFiles(GetProjectFilePath("Views", "Shared"), "_AdminPageHeader.cshtml"),
            }
            .SelectMany(files => files);

        var transliterated = new Regex(
            @"\b(fuer|Fuer|Zurueck|[Ll]oeschen|Eintraege|Empfaenger|[A-Za-z-]*[Ss]chluessel|[Aa]usfuehr\w*|[Oo]effn\w*|hinzufuegen|Waehrung|Pruef\w*|unveraendert|koennen|spaeter|ueber|Ueber|Identitaet|Benoetigte|Oberflaech\w*)\b");

        foreach (var view in views)
        {
            Assert.DoesNotMatch(transliterated, File.ReadAllText(view));
        }
    }

    private static string ResolveView(string controller, string action)
    {
        var adminless = controller.Length > "Admin".Length && controller.EndsWith("Admin", StringComparison.Ordinal)
            ? controller[..^"Admin".Length]
            : controller;
        var candidates = new[]
        {
            GetProjectFilePath("Views", controller, action + ".cshtml"),
            GetProjectFilePath("Views", "Admin", adminless, action + ".cshtml"),
        };

        var found = candidates.Where(File.Exists).ToList();
        Assert.True(found.Count == 1, $"Expected exactly one view for {controller}.{action}, found {found.Count}.");
        return found[0];
    }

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
