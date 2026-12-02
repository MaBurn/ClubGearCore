using System.Text.Json;
using System.Text.RegularExpressions;
using ClubGear.Services.Abstractions;

namespace ClubGear.Services.Core;

/// <summary>
/// Stores the navigation layout as two system config values (no schema): <c>Navigation/Position</c>
/// and <c>Navigation/Layout</c>, a JSON document with the grouping nodes and every node's parent in
/// order. Siblings are ordered by their position in that list; unlisted items follow at the top level.
/// </summary>
public sealed partial class NavigationLayoutService : INavigationLayoutService
{
    internal const string ConfigSection = "Navigation";
    internal const string PositionName = "Position";
    internal const string LayoutName = "Layout";
    private const int MaxLabelLength = 60;
    private const string Root = "";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly ISystemConfigService _systemConfigService;
    private readonly IPluginRegistryReader _registryReader;

    public NavigationLayoutService(ISystemConfigService systemConfigService, IPluginRegistryReader registryReader)
    {
        _systemConfigService = systemConfigService;
        _registryReader = registryReader;
    }

    // ------------------------------------------------------------------ position

    public async Task<NavigationPosition> GetPositionAsync(CancellationToken cancellationToken = default)
        => Enum.TryParse<NavigationPosition>(
               await _systemConfigService.GetValueAsync(ConfigSection, PositionName, cancellationToken),
               ignoreCase: true,
               out var position)
           && Enum.IsDefined(position)
            ? position
            : NavigationPosition.Top;

    public Task SetPositionAsync(NavigationPosition position, CancellationToken cancellationToken = default)
        => _systemConfigService.UpsertAsync(ConfigSection, PositionName, position.ToString(), "Position der Hauptnavigation (Top, Left, Right)", cancellationToken);

    // ------------------------------------------------------------------ rendering

    public async Task<IReadOnlyList<NavigationNode>> ArrangeAsync(IReadOnlyList<NavigationItem> items, CancellationToken cancellationToken = default)
        => Arrange(items, await ReadStateAsync(cancellationToken));

    internal static IReadOnlyList<NavigationNode> Arrange(IReadOnlyList<NavigationItem> items, LayoutState state)
    {
        var byKey = items.GroupBy(item => item.Key).ToDictionary(group => group.Key, group => group.First());
        var tree = Structure(byKey.Keys.ToList(), state);

        NavigationNode? Build(string key)
        {
            if (state.Groups.TryGetValue(key, out var group))
            {
                var children = tree.Children(key).Select(Build).OfType<NavigationNode>().ToList();
                return children.Count == 0 ? null : new NavigationNode(key, group.Label, group.Icon, null, [], children);
            }

            var item = byKey[key];
            return new NavigationNode(item.Key, item.Label, item.Icon, item.Href, item.Links ?? [], []);
        }

        return tree.Children(Root).Select(Build).OfType<NavigationNode>().ToList();
    }

    // ------------------------------------------------------------------ administration

    public async Task<IReadOnlyList<NavigationAdminNode>> GetAdminTreeAsync(CancellationToken cancellationToken = default)
    {
        var state = await ReadStateAsync(cancellationToken);
        var descriptors = Descriptors();
        var tree = Structure(descriptors.Select(d => d.Key).ToList(), state);
        var labels = descriptors.ToDictionary(d => d.Key, d => (d.Label, d.Icon));

        var result = new List<NavigationAdminNode>();
        void Walk(string parent, int level)
        {
            var siblings = tree.Children(parent);
            for (var i = 0; i < siblings.Count; i++)
            {
                var key = siblings[i];
                var isGroup = state.Groups.TryGetValue(key, out var group);
                var (label, icon) = isGroup ? (group!.Label, group.Icon) : labels[key];
                var allowedParents = state.Groups.Keys
                    .Where(candidate => CanPlace(tree, state, descriptors, key, candidate))
                    .ToList();
                result.Add(new NavigationAdminNode(
                    key, label, icon, isGroup, level, parent == Root ? null : parent,
                    i == 0, i == siblings.Count - 1, allowedParents));
                Walk(key, level + 1);
            }
        }

        Walk(Root, 1);
        return result;
    }

    public async Task<bool> AddGroupAsync(string label, string? icon, CancellationToken cancellationToken = default)
    {
        var cleanLabel = CleanLabel(label);
        if (cleanLabel is null)
        {
            return false;
        }

        var (state, _) = await MaterializeAsync(cancellationToken);
        var key = NavigationKeys.CustomGroupPrefix + Guid.NewGuid().ToString("N")[..8];
        state.Groups[key] = new GroupState(cleanLabel, CleanIcon(icon));
        state.Nodes.Add(new NodeState(key, null));
        await SaveStateAsync(state, cancellationToken);
        return true;
    }

    public async Task<bool> UpdateGroupAsync(string key, string label, string? icon, CancellationToken cancellationToken = default)
    {
        var cleanLabel = CleanLabel(label);
        var state = await ReadStateAsync(cancellationToken);
        if (cleanLabel is null || !state.Groups.ContainsKey(key))
        {
            return false;
        }

        state.Groups[key] = new GroupState(cleanLabel, CleanIcon(icon));
        await SaveStateAsync(state, cancellationToken);
        return true;
    }

    public async Task DeleteGroupAsync(string key, CancellationToken cancellationToken = default)
    {
        var (state, _) = await MaterializeAsync(cancellationToken);
        var node = state.Nodes.FirstOrDefault(n => n.Key == key);
        if (!state.Groups.Remove(key) || node is null)
        {
            return;
        }

        for (var i = 0; i < state.Nodes.Count; i++)
        {
            if (state.Nodes[i].Parent == key)
            {
                state.Nodes[i] = state.Nodes[i] with { Parent = node.Parent };
            }
        }

        state.Nodes.Remove(node);
        await SaveStateAsync(state, cancellationToken);
    }

    public async Task MoveAsync(string key, int offset, CancellationToken cancellationToken = default)
    {
        var (state, tree) = await MaterializeAsync(cancellationToken);
        if (!tree.Parent.TryGetValue(key, out var parent))
        {
            return;
        }

        var siblings = tree.Children(parent ?? Root);
        var target = siblings.IndexOf(key) + offset;
        if (target < 0 || target >= siblings.Count)
        {
            return;
        }

        // Siblings are ordered by list position, so swapping two entries swaps the two siblings.
        var a = state.Nodes.FindIndex(n => n.Key == key);
        var b = state.Nodes.FindIndex(n => n.Key == siblings[target]);
        (state.Nodes[a], state.Nodes[b]) = (state.Nodes[b], state.Nodes[a]);
        await SaveStateAsync(state, cancellationToken);
    }

    public async Task<bool> SetParentAsync(string key, string? parentKey, CancellationToken cancellationToken = default)
    {
        var (state, tree) = await MaterializeAsync(cancellationToken);
        if (!tree.Parent.ContainsKey(key)
            || (parentKey is not null && !CanPlace(tree, state, Descriptors(), key, parentKey)))
        {
            return false;
        }

        state.Nodes.RemoveAll(n => n.Key == key);
        state.Nodes.Add(new NodeState(key, parentKey));
        await SaveStateAsync(state, cancellationToken);
        return true;
    }

    public Task ResetAsync(CancellationToken cancellationToken = default)
        => SaveStateAsync(new LayoutState(), cancellationToken);

    // ------------------------------------------------------------------ tree rules

    internal sealed record GroupState(string Label, string? Icon);

    internal sealed record NodeState(string Key, string? Parent);

    internal sealed class LayoutState
    {
        public Dictionary<string, GroupState> Groups { get; set; } = new(StringComparer.Ordinal);

        public List<NodeState> Nodes { get; set; } = [];
    }

    internal sealed record Descriptor(string Key, string Label, string? Icon, bool IsDropdown);

    internal sealed class Tree
    {
        public Dictionary<string, string?> Parent { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, List<string>> ChildrenOf { get; } = new(StringComparer.Ordinal);

        public List<string> Children(string parent)
            => ChildrenOf.TryGetValue(parent, out var children) ? children : [];
    }

    /// <summary>
    /// The effective tree over the given item keys plus every grouping node. A parent that is not an
    /// existing grouping node, or that would close a cycle, puts the node at the top level. Siblings
    /// follow the saved order; unsaved keys come after the saved ones in the given order.
    /// </summary>
    internal static Tree Structure(IReadOnlyList<string> itemKeys, LayoutState state)
    {
        var keys = itemKeys.Concat(state.Groups.Keys).Distinct(StringComparer.Ordinal).ToList();
        var rank = new Dictionary<string, int>(StringComparer.Ordinal);
        var savedParent = new Dictionary<string, string?>(StringComparer.Ordinal);
        for (var i = 0; i < state.Nodes.Count; i++)
        {
            if (rank.TryAdd(state.Nodes[i].Key, i))
            {
                savedParent[state.Nodes[i].Key] = state.Nodes[i].Parent;
            }
        }

        var tree = new Tree();
        foreach (var key in keys)
        {
            var parent = savedParent.GetValueOrDefault(key);
            tree.Parent[key] = parent is not null && parent != key && state.Groups.ContainsKey(parent) ? parent : null;
        }

        foreach (var key in keys)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal) { key };
            for (var parent = tree.Parent[key]; parent is not null; parent = tree.Parent[parent])
            {
                if (!seen.Add(parent))
                {
                    tree.Parent[key] = null;
                    break;
                }
            }
        }

        var defaultIndex = keys.Select((key, index) => (key, index)).ToDictionary(x => x.key, x => x.index, StringComparer.Ordinal);
        foreach (var key in keys
                     .OrderBy(k => rank.TryGetValue(k, out var r) ? r : int.MaxValue)
                     .ThenBy(k => defaultIndex[k]))
        {
            var parent = tree.Parent[key] ?? Root;
            if (!tree.ChildrenOf.TryGetValue(parent, out var children))
            {
                tree.ChildrenOf[parent] = children = [];
            }

            children.Add(key);
        }

        return tree;
    }

    /// <summary>
    /// Whether <paramref name="key"/> may move under the grouping node <paramref name="parentKey"/>:
    /// no cycle, and the deepest level below it (a dropdown's links count) stays within MaxDepth.
    /// </summary>
    internal static bool CanPlace(Tree tree, LayoutState state, IReadOnlyList<Descriptor> descriptors, string key, string parentKey)
    {
        if (!state.Groups.ContainsKey(parentKey) || parentKey == key)
        {
            return false;
        }

        var level = 1;
        for (var ancestor = parentKey; ancestor is not null; ancestor = tree.Parent.GetValueOrDefault(ancestor))
        {
            if (ancestor == key)
            {
                return false;
            }

            level++;
        }

        var dropdowns = descriptors.Where(d => d.IsDropdown).Select(d => d.Key).ToHashSet(StringComparer.Ordinal);
        int Height(string node)
            => state.Groups.ContainsKey(node)
                // A group must be able to hold at least one item, so an empty one counts as a level too.
                ? 1 + tree.Children(node).Select(Height).DefaultIfEmpty(1).Max()
                : dropdowns.Contains(node) ? 2 : 1;

        return level - 1 + Height(key) <= INavigationLayoutService.MaxDepth;
    }

    // ------------------------------------------------------------------ helpers

    // Same items and default order as the layout renders for an administrator who may see everything.
    private List<Descriptor> Descriptors()
    {
        var descriptors = new List<Descriptor>
        {
            new(NavigationKeys.Home, "Home", null, false),
            new(NavigationKeys.Members, "Mitglieder", null, false),
            new(NavigationKeys.Inbox, "Nachrichten", "bi-envelope", false)
        };

        var pluginGroups = _registryReader.GetRegisteredPlugins()
            .SelectMany(runtime => runtime.NavEntries)
            .Where(entry => PluginNavEntryService.IsLocalRoute(entry.Route))
            .OrderBy(entry => entry.SortOrder)
            .ThenBy(entry => entry.Label)
            .GroupBy(NavigationKeys.For);
        foreach (var group in pluginGroups)
        {
            var first = group.First();
            var isDropdown = !string.IsNullOrWhiteSpace(first.GroupKey);
            descriptors.Add(new Descriptor(
                group.Key,
                isDropdown ? first.GroupLabel ?? first.Label : first.Label,
                isDropdown ? first.GroupIcon ?? first.Icon : first.Icon,
                isDropdown));
        }

        descriptors.Add(new Descriptor(NavigationKeys.Admin, "Administration", null, true));
        return descriptors;
    }

    // Writes start from the full effective tree, so every node has a saved place afterwards.
    private async Task<(LayoutState State, Tree Tree)> MaterializeAsync(CancellationToken cancellationToken)
    {
        var state = await ReadStateAsync(cancellationToken);
        var tree = Structure(Descriptors().Select(d => d.Key).ToList(), state);
        var nodes = new List<NodeState>();
        void Walk(string parent)
        {
            foreach (var key in tree.Children(parent))
            {
                nodes.Add(new NodeState(key, tree.Parent[key]));
                Walk(key);
            }
        }

        Walk(Root);
        state.Nodes = nodes;
        return (state, tree);
    }

    private async Task<LayoutState> ReadStateAsync(CancellationToken cancellationToken)
    {
        var json = await _systemConfigService.GetValueAsync(ConfigSection, LayoutName, cancellationToken);
        if (string.IsNullOrWhiteSpace(json))
        {
            return new LayoutState();
        }

        try
        {
            var state = JsonSerializer.Deserialize<LayoutState>(json, JsonOptions) ?? new LayoutState();
            state.Groups = new Dictionary<string, GroupState>(
                state.Groups.Where(g => NavigationKeys.IsCustomGroup(g.Key) && g.Value is not null),
                StringComparer.Ordinal);
            state.Nodes = state.Nodes.Where(n => n is not null && !string.IsNullOrEmpty(n.Key)).ToList();
            return state;
        }
        catch (JsonException)
        {
            // A hand-edited, broken value must not take the navigation down: fall back to the default.
            return new LayoutState();
        }
    }

    private Task SaveStateAsync(LayoutState state, CancellationToken cancellationToken)
        => _systemConfigService.UpsertAsync(
            ConfigSection,
            LayoutName,
            JsonSerializer.Serialize(state, JsonOptions),
            "Gruppen und Reihenfolge der Hauptnavigation",
            cancellationToken);

    private static string? CleanLabel(string? label)
    {
        var trimmed = label?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed.Length > MaxLabelLength ? trimmed[..MaxLabelLength] : trimmed;
    }

    // Only a Bootstrap Icons class name, so the value is safe inside a class attribute.
    private static string? CleanIcon(string? icon)
    {
        var trimmed = icon?.Trim();
        return trimmed is not null && IconPattern().IsMatch(trimmed) ? trimmed : null;
    }

    [GeneratedRegex("^bi-[a-z0-9-]{1,40}$")]
    private static partial Regex IconPattern();
}
