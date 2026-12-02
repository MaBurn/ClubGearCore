using System.Security.Claims;
using ClubGear.Plugin.Contracts;

namespace ClubGear.Services.Abstractions;

public interface IPluginPageService
{
    /// <summary>
    /// CORE-04. Whether the active module serves <paramref name="pageKey"/>, by the same
    /// exact-then-keyless rule that resolves the page provider. Rents no provider.
    /// </summary>
    bool HasPage(string moduleId, string pageKey);

    Task<PluginPageResult<PluginPageDefinition>> GetPageDefinitionAsync(
        string moduleId,
        string pageKey,
        ClaimsPrincipal user,
        CancellationToken ct = default);

    Task<PluginPageResult<IReadOnlyList<IReadOnlyDictionary<string, string?>>>> GetRowsAsync(
        string moduleId,
        string pageKey,
        ClaimsPrincipal user,
        string? filterValue,
        string? entityKey,
        CancellationToken ct = default);

    /// <summary>
    /// Contract 1.11.0 path: one page of rows plus the total match count. The host clamps the
    /// requested page size before it reaches the plugin.
    /// </summary>
    Task<PluginPageResult<PluginPageRows>> GetRowsPageAsync(
        string moduleId,
        string pageKey,
        ClaimsPrincipal user,
        PluginPageQuery query,
        CancellationToken ct = default);

    /// <summary>
    /// Dispatches a declared command. Files in <paramref name="uploads"/> are validated against the
    /// command's File fields and stored before dispatch; the plugin receives their references as the
    /// field's argument, and they are deleted again when the command fails or throws. Client values
    /// for File field keys are always discarded.
    /// </summary>
    Task<PluginPageResult<PluginCommandResult>> ExecuteCommandAsync(
        string moduleId,
        string pageKey,
        string commandKey,
        string? entityKey,
        IReadOnlyDictionary<string, string> arguments,
        IReadOnlyList<PluginPageUpload> uploads,
        ClaimsPrincipal user,
        CancellationToken ct = default);

    /// <summary>
    /// CORE-56. Member picker search for <paramref name="fieldKey"/>, which must be a
    /// <see cref="PluginSchemaFieldType.Member"/> field of a declared command of the page (else
    /// not found). The user needs the page's ListPermission and the command's RequiredPermission
    /// (else forbidden). Answers id and display name only; the query is neither logged nor audited.
    /// </summary>
    Task<PluginPageResult<IReadOnlyList<PluginMemberOption>>> SearchMembersAsync(
        string moduleId,
        string pageKey,
        string commandKey,
        string fieldKey,
        string? query,
        ClaimsPrincipal user,
        CancellationToken ct = default);

    /// <summary>
    /// CORE-02. Opens a stored file for download when the owning plugin's page provider allows
    /// <paramref name="user"/> to read it. Unknown, denied, failed and timed-out checks, an inactive
    /// plugin and missing bytes are all <see cref="PluginPageResult{T}.NotFound"/>; an unavailable
    /// recorded backend is an error. The caller disposes the returned stream.
    /// </summary>
    Task<PluginPageResult<PluginFileDownload>> OpenFileAsync(
        string reference,
        ClaimsPrincipal user,
        CancellationToken ct = default);
}

/// <summary>CORE-02. One uploaded file, posted under the key of a File field.</summary>
public sealed record PluginPageUpload(string FieldKey, string FileName, Stream Content);

/// <summary>CORE-02. A file cleared for download: host-recorded display name and type, and its bytes.</summary>
public sealed record PluginFileDownload(string FileName, string ContentType, Stream Content);

public sealed record PluginPageResult<T>
{
    public bool IsSuccess { get; init; }
    public T? Value { get; init; }
    public bool IsNotFound { get; init; }
    public bool IsForbidden { get; init; }
    public string? ErrorMessage { get; init; }

    public static PluginPageResult<T> Success(T value) => new()
    {
        IsSuccess = true,
        Value = value
    };

    public static PluginPageResult<T> NotFound() => new()
    {
        IsNotFound = true
    };

    public static PluginPageResult<T> Forbidden() => new()
    {
        IsForbidden = true
    };

    public static PluginPageResult<T> Error(string message) => new()
    {
        ErrorMessage = message
    };
}
