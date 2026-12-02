namespace ClubGear.Plugin.Contracts;

public static class ContractVersion
{
    public static readonly Version Current = new(1, 23, 0);

    // 1.23.0 only adds members for generic plugin pages: the reserved row key
    // PluginPageRowKeys.GroupDepth (indented group cards) and an init-only
    // PluginFieldSchema.Searchable (filter-as-you-type Select/Combo). Nothing changes shape, so the
    // compatibility floor stays put.

    // 1.22.0 only adds an init-only PluginManifest.Price, read from the optional plugin.json
    // property "price". Nothing changes shape, so the compatibility floor stays put.
    // 1.21.0 only adds members. CORE-55: an init-only PluginPageColumn.IsSignedAmountColumn, a
    // host-set init-only PluginPageQuery.SortAsNumber and the static PluginPageRows.TryParseAmount
    // parser. CORE-54: IPluginHostContext.Roles (with a default implementation), the new
    // IPluginRoleFacade and the new PluginRoleOption record. CORE-56: IPluginHostContext.MemberSearch
    // (with a default implementation), the new IPluginMemberSearch and PluginMemberOption, and the
    // enum value PluginSchemaFieldType.Member = 9. Nothing changes shape, so the compatibility floor
    // stays put.
    // 1.20.0 only adds members for generic plugin pages: the PluginPageRowKeys constants name the
    // reserved row keys plugins already send. An empty AvailableCommands value means "no row
    // commands" only for a plugin that declares 1.20.0; the host keeps "all" for older plugins.
    // PluginPageCommand.Confirmation, PluginFieldSchema.DefaultValue and PluginFieldSchema.ColumnKey
    // are init-only additions.
    // Nothing changes shape, so the compatibility floor stays put.
    // 1.19.0 only adds members for plugin notifications (CORE-04): an init-only
    // PluginManifest.NotificationKinds and the new PluginNotificationKind record and
    // PluginNotificationChannels constants. Nothing changes shape, so the compatibility floor
    // stays put.
    // 1.18.0 only adds an init-only RequiredPermission to PluginMemberProviderContribution, so the
    // host can enforce a member slot's permission before it constructs the provider. The positional
    // constructor is unchanged and null keeps the old behaviour, so the compatibility floor stays put.
    // 1.17.0 only adds members for files on generic plugin pages (CORE-02): IPluginHostContext.Files
    // (with a default implementation), the new IPluginFileFacade and IPluginBlobStorageProvider
    // interfaces, and the new PluginFileReference record. Nothing changes shape, so the
    // compatibility floor stays put.
    // 1.16.0 only adds IPluginHostContext.Actor (with a default implementation) and the new
    // IPluginActorFacade, so a plugin can learn which member is acting. Nothing changes shape,
    // so the compatibility floor stays put.
    // 1.15.0 only adds an init-only IsIconColumn to PluginPageColumn, so a plugin page's list and
    // detail views can render one column as a Bootstrap Icon instead of text. The existing
    // positional constructor is unchanged, so the compatibility floor stays put.
    // 1.14.0 only adds init-only grouping metadata to PluginNavEntry (GroupKey/GroupLabel/
    // GroupIcon) and an init-only PageKey to PluginPageProviderContribution, so a module can
    // register more than one page.generic provider. Both types keep their existing positional
    // constructors, so the compatibility floor stays put.
    // 1.13.0 REMOVES a shape: the parameterless construction contract. Contributions are no
    // longer created with Activator.CreateInstance(type); the host constructs them through a
    // scope using the single canonical public constructor T(IPluginHostContext). Because a shape
    // was removed and not merely added, MinimumSupported moves with Current — an installed plugin
    // built against 1.12.0 or lower is refused at load time with a version message rather than
    // failing later with a construction error. The module entry point (IPluginModule) is the one
    // documented exception and keeps its parameterless constructor; see docs/plugin-contract.md.
    // 1.12.0 only added members: PluginCapabilityKeys and PluginCapabilityArity are new types,
    // and no existing type changed shape. A plugin built against 1.11.0 keeps working without
    // recompiling — unless it already declared a service contribution, which until now was
    // collected and never read. Those keys are now validated at load time, so a plugin that
    // claimed an unrecognised capability is rejected instead of silently doing nothing.
    // 1.11.0 only added members: a default-implemented interface method and two init-only
    // properties whose records kept their existing constructors. Nothing was removed, so the
    // floor stays where it is.
    public static readonly Version MinimumSupported = new(1, 13, 0);
}
