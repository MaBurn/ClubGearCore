using ClubGear.Plugin.Contracts;

namespace ClubGear.Services.Abstractions;

/// <summary>Where the main navigation sits; an administrator sets it for everyone.</summary>
public enum NavigationPosition
{
    Top,
    Left,
    Right
}

/// <summary>
/// A plain link inside a fixed dropdown (Administration, a plugin's own nav group). Consecutive links
/// with the same <paramref name="Section"/> sit under one heading; <c>null</c> means no heading.
/// </summary>
public sealed record NavigationLink(string Label, string Href, string? Icon = null, string? Section = null);

/// <summary>
/// A top-level item the layout offers the current user, already filtered by permission: either a
/// link (<see cref="Href"/>) or a fixed dropdown (<see cref="Links"/>).
/// </summary>
public sealed record NavigationItem(
    string Key,
    string Label,
    string? Icon = null,
    string? Href = null,
    IReadOnlyList<NavigationLink>? Links = null);

/// <summary>
/// One rendered navigation node. A link has an <see cref="Href"/>; a fixed dropdown has
/// <see cref="Links"/>; an administrator's grouping node has <see cref="Children"/> and no target.
/// </summary>
public sealed record NavigationNode(
    string Key,
    string Label,
    string? Icon,
    string? Href,
    IReadOnlyList<NavigationLink> Links,
    IReadOnlyList<NavigationNode> Children)
{
    public bool IsGroup => Links.Count > 0 || Children.Count > 0;
}

/// <summary>One row of the administrator's navigation tree, flattened in display order.</summary>
public sealed record NavigationAdminNode(
    string Key,
    string Label,
    string? Icon,
    bool IsCustomGroup,
    int Level,
    string? ParentKey,
    bool IsFirstSibling,
    bool IsLastSibling,
    IReadOnlyList<string> AllowedParentKeys);

/// <summary>Stable keys of the navigation items.</summary>
public static class NavigationKeys
{
    public const string Home = "core:home";
    public const string Members = "core:members";
    public const string Inbox = "core:inbox";
    public const string Admin = "core:admin";
    public const string CustomGroupPrefix = "custom:";

    /// <summary>A plugin entry with a group key shares one dropdown with its group.</summary>
    public static string For(PluginNavEntry entry)
        => string.IsNullOrWhiteSpace(entry.GroupKey) ? $"entry:{entry.Route}" : $"group:{entry.GroupKey}";

    public static bool IsCustomGroup(string? key)
        => key is not null && key.StartsWith(CustomGroupPrefix, StringComparison.Ordinal);
}

/// <summary>
/// The administrator-defined navigation: its position, grouping nodes without a target of their
/// own (up to <see cref="MaxDepth"/> levels including a dropdown's links) and the order within each
/// level. Items without a saved place, such as a newly installed plugin, follow at the top level.
/// </summary>
public interface INavigationLayoutService
{
    /// <summary>Deepest nesting the host renders, counted from the top level.</summary>
    public const int MaxDepth = 3;

    Task<NavigationPosition> GetPositionAsync(CancellationToken cancellationToken = default);

    Task SetPositionAsync(NavigationPosition position, CancellationToken cancellationToken = default);

    /// <summary>
    /// Arranges the items the current user may see into the saved tree. Grouping nodes left without
    /// a visible item are dropped.
    /// </summary>
    Task<IReadOnlyList<NavigationNode>> ArrangeAsync(IReadOnlyList<NavigationItem> items, CancellationToken cancellationToken = default);

    /// <summary>Every item and grouping node, whatever the current user may see, flattened in order.</summary>
    Task<IReadOnlyList<NavigationAdminNode>> GetAdminTreeAsync(CancellationToken cancellationToken = default);

    /// <summary>Adds a grouping node at the end of the top level. False when the label is empty.</summary>
    Task<bool> AddGroupAsync(string label, string? icon, CancellationToken cancellationToken = default);

    Task<bool> UpdateGroupAsync(string key, string label, string? icon, CancellationToken cancellationToken = default);

    /// <summary>Removes a grouping node; its children move up to its parent.</summary>
    Task DeleteGroupAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>Moves a node one place up (negative offset) or down among its siblings.</summary>
    Task MoveAsync(string key, int offset, CancellationToken cancellationToken = default);

    /// <summary>
    /// Puts a node at the end of a grouping node (<c>null</c> = top level). False when that would
    /// create a cycle or exceed <see cref="MaxDepth"/>.
    /// </summary>
    Task<bool> SetParentAsync(string key, string? parentKey, CancellationToken cancellationToken = default);

    /// <summary>Forgets grouping nodes and order; the position stays.</summary>
    Task ResetAsync(CancellationToken cancellationToken = default);
}
