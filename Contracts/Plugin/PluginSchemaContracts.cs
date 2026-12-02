namespace ClubGear.Plugin.Contracts;

public enum PluginSchemaFieldType
{
    Text,
    MultilineText,
    Number,
    Date,
    Boolean,
    Select,
    Combo,
    Secret,

    /// <summary>
    /// Contract 1.17.0 (CORE-02). A file upload. The host validates and stores the files and sets the
    /// argument to <see cref="PluginFileReference.ToArgument"/>; see <see cref="PluginFieldSchema.File"/>.
    /// </summary>
    File = 8,

    /// <summary>
    /// Contract 1.21.0 (CORE-56). One member, chosen with a host search picker on plugin page commands
    /// and inline create rows. The argument is the member id as a string. The field is never
    /// prefilled. Validate the id in the plugin, for example with
    /// <see cref="IPluginMemberSearch.GetDisplayNamesAsync"/>.
    /// </summary>
    Member = 9
}

public sealed record PluginFieldSchemaOption(
    string Value,
    string Label);

public sealed record PluginFieldSchemaConstraint(
    decimal? Min = null,
    decimal? Max = null,
    int? MinLength = null,
    int? MaxLength = null,
    string? RegexPattern = null,
    string? DateMin = null,
    string? DateMax = null,
    string? CustomMessage = null);

public sealed record PluginFieldSchema(
    string Key,
    string Label,
    PluginSchemaFieldType InputType = PluginSchemaFieldType.Text,
    bool Required = false,
    int Order = 0,
    string? HelpText = null,
    string? Placeholder = null,
    PluginFieldSchemaConstraint? Constraints = null,
    IReadOnlyList<PluginFieldSchemaOption>? Options = null)
{
    /// <summary>
    /// Contract 1.17.0 (CORE-02). Limits of a <see cref="PluginSchemaFieldType.File"/> field. They can
    /// only narrow the host limits. <c>null</c> means one file within the host limits.
    /// </summary>
    public PluginFileFieldOptions? File { get; init; }

    /// <summary>
    /// Contract 1.20.0. The value a generic plugin page modal prefills when the row's
    /// <c>CommandArguments</c> carry no argument for this field. A <see cref="PluginSchemaFieldType.Date"/>
    /// field takes ISO <c>yyyy-MM-dd</c>, a <see cref="PluginSchemaFieldType.Boolean"/> field <c>true</c>.
    /// Secret and File fields are never prefilled. A UI convenience only: the plugin still validates.
    /// </summary>
    public string? DefaultValue { get; init; }

    /// <summary>
    /// Contract 1.20.0. The page column (<see cref="PluginPageColumn.Key"/>) this field sits under in
    /// a generic plugin page's inline create row (<see cref="PluginPageGroupLayout.InlineCreateCommandKey"/>).
    /// <c>null</c> means the field has no column: the host then offers the command through its modal
    /// instead of an inline row. Layout only: the plugin still validates every argument.
    /// </summary>
    public string? ColumnKey { get; init; }

    /// <summary>
    /// Contract 1.23.0. For a <see cref="PluginSchemaFieldType.Select"/> or
    /// <see cref="PluginSchemaFieldType.Combo"/> field on a generic plugin page: the host renders a
    /// dropdown that filters <see cref="Options"/> while the user types. A Select still accepts only an
    /// option value, a Combo also free text. Ignored for other field types and surfaces. A UI
    /// convenience only: the plugin still validates.
    /// </summary>
    public bool Searchable { get; init; }
}

public sealed record PluginFieldError(
    string FieldKey,
    string Message,
    string? Code = null);