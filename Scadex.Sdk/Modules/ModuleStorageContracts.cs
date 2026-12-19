using System.Text.Json;
using System.Text.RegularExpressions;

namespace Scadex.Sdk.Modules;

/// <summary>
/// Where a module's data lives when it has no database engine of its own to bring: documents in collections and files (assets), in a corner of
/// the gateway's database that only this module reaches, and that the gateway's own backup carries. The same two stores are open to the module's
/// pages through the gateway's API (<c>/api/v1/runtime/modules/{id}/data</c> and <c>/assets</c>), for the roles the module names in
/// <c>module.json</c> under <c>access</c>. Added in contract 1.11.
/// </summary>
public static class ModuleStorage
{
    public const int MaxCollectionNameLength = 64;
    public const int MaxDocumentIdLength = 128;
    public const int MaxAssetPathLength = 240;
    public const int MaxMetadataEntries = 32;
    public const int MaxPageSize = 500;

    private static readonly Regex Collection = new(@"^[a-z0-9][a-z0-9._-]{0,63}\z", RegexOptions.Compiled);
    private static readonly Regex DocumentId = new(@"^[A-Za-z0-9][A-Za-z0-9._:@~+-]{0,127}\z", RegexOptions.Compiled);
    private static readonly Regex FieldPath = new(@"^[A-Za-z_][A-Za-z0-9_]{0,39}(\.[A-Za-z_][A-Za-z0-9_]{0,39}){0,4}\z", RegexOptions.Compiled);
    private static readonly Regex AssetSegment = new(@"^[A-Za-z0-9][A-Za-z0-9._ ()~+@=,-]{0,119}\z", RegexOptions.Compiled);

    public static bool IsCollection(string? name) => name is not null && Collection.IsMatch(name);

    public static bool IsDocumentId(string? id) => id is not null && DocumentId.IsMatch(id);

    /// <summary>A field of a document, written with dots for the levels inside it (<c>customer.country</c>).</summary>
    public static bool IsFieldPath(string? field) => field is not null && FieldPath.IsMatch(field);

    /// <summary>
    /// An asset's path: segments split by slashes, each starting with a letter or digit, so it can't climb out of its folder or name a hidden file.
    /// </summary>
    public static bool IsAssetPath(string? path)
    {
        if (string.IsNullOrEmpty(path) || path.Length > MaxAssetPathLength) return false;
        var segments = path.Split('/');
        return segments.All(segment => AssetSegment.IsMatch(segment) && !segment.EndsWith('.') && !segment.EndsWith(' ') && segment is not ("." or ".."));
    }
}

// ---- documents ----

/// <summary>One document of a collection: a JSON object a module keeps, found by its id.</summary>
/// <param name="Version">Counts the writes to this document, from 1. A write that names the version it read fails when another write came between.</param>
/// <param name="UpdatedBy">The person (or key) behind the last write that came through the API; null for a write the module made itself.</param>
public sealed record ModuleDocument(
    string Collection,
    string Id,
    JsonElement Value,
    long Version,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? UpdatedBy = null);

/// <summary>The operators of a filter. Text compares as the database does, without regard to case for <c>prefix</c> and <c>contains</c>.</summary>
public static class ModuleDocumentOps
{
    public const string Eq = "eq";
    public const string Ne = "ne";
    public const string Lt = "lt";
    public const string Lte = "lte";
    public const string Gt = "gt";
    public const string Gte = "gte";
    public const string Prefix = "prefix";
    public const string Contains = "contains";
    public const string In = "in";
    public const string Exists = "exists";

    public static IReadOnlyList<string> All { get; } = [Eq, Ne, Lt, Lte, Gt, Gte, Prefix, Contains, In, Exists];
}

/// <summary>A condition on one field. <c>in</c> takes an array of values; <c>exists</c> takes true or false.</summary>
public sealed record ModuleDocumentFilter(string Field, string Op, JsonElement Value);

/// <summary>What to read from a collection: every filter must hold; ordered by a field (or by the id when there is none); a page at a time.</summary>
public sealed record ModuleDocumentQuery(
    IReadOnlyList<ModuleDocumentFilter>? Where = null,
    string? OrderBy = null,
    bool Descending = false,
    int Limit = 50,
    int Skip = 0);

public sealed record ModuleDocumentPage(IReadOnlyList<ModuleDocument> Items, long Total, int Skip, int Limit);

public sealed record ModuleCollectionInfo(string Name, long Documents, long Bytes, DateTimeOffset? UpdatedAt);

/// <summary>Thrown by a write that named a version when the document has moved on (or is not there).</summary>
public sealed class ModuleDocumentConflictException(string collection, string id, long? current)
    : Exception($"Document '{collection}/{id}' is at version {(current is null ? "none (it does not exist)" : current.ToString())}, not the one the write was based on.")
{
    public string Collection { get; } = collection;
    public string Id { get; } = id;
    public long? CurrentVersion { get; } = current;
}

/// <summary>A limit of the storage was reached: a document or an asset too large, or the module holds as much as it may.</summary>
public sealed class ModuleStorageLimitException(string message) : Exception(message);

/// <summary>
/// Collections of JSON documents, private to the module. Good for records a module lists, filters and edits (accounts, tickets, settings it
/// shows people). Documents are stored as they are, so a secret belongs in <see cref="IModuleStateStore"/>, which encrypts, and not here. A module
/// that wants relations or its own engine keeps a database file in <see cref="IModuleContext.DataDirectory"/> instead. Added in contract 1.11.
/// </summary>
public interface IModuleDocuments
{
    ValueTask<ModuleDocument?> GetAsync(string collection, string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes the whole document, creating it or replacing it. With <paramref name="ifVersion"/> the write only happens when the document is at
    /// that version (0 means it must not exist yet), otherwise <see cref="ModuleDocumentConflictException"/> is thrown. The value must be a JSON object.
    /// </summary>
    ValueTask<ModuleDocument> PutAsync(string collection, string id, JsonElement value, long? ifVersion = null, string? updatedBy = null, CancellationToken cancellationToken = default);

    /// <summary>Adds a document under a new id the gateway makes up.</summary>
    ValueTask<ModuleDocument> CreateAsync(string collection, JsonElement value, string? updatedBy = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Changes the fields the patch names and leaves the rest (a JSON merge patch: an object merges, <c>null</c> removes a field, anything else replaces).
    /// Null when the document is not there.
    /// </summary>
    ValueTask<ModuleDocument?> MergeAsync(string collection, string id, JsonElement patch, long? ifVersion = null, string? updatedBy = null, CancellationToken cancellationToken = default);

    ValueTask<bool> DeleteAsync(string collection, string id, long? ifVersion = null, CancellationToken cancellationToken = default);

    ValueTask<ModuleDocumentPage> QueryAsync(string collection, ModuleDocumentQuery? query = null, CancellationToken cancellationToken = default);

    ValueTask<IReadOnlyList<ModuleCollectionInfo>> CollectionsAsync(CancellationToken cancellationToken = default);

    /// <summary>Deletes every document of a collection. The number removed.</summary>
    ValueTask<int> DropCollectionAsync(string collection, CancellationToken cancellationToken = default);
}

// ---- assets ----

/// <summary>What the gateway knows of an asset without reading it.</summary>
/// <param name="Path">Where it sits in the module's assets: segments split by slashes, like a file's path.</param>
/// <param name="Sha256">The hash of the content in lowercase hex, which is also its ETag.</param>
/// <param name="Metadata">Small notes the module (or a person through the API) attached: who it is for, what it is of.</param>
public sealed record ModuleAssetInfo(
    string Path,
    string ContentType,
    long Size,
    string Sha256,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyDictionary<string, string> Metadata,
    string? UpdatedBy = null);

/// <summary>An asset opened for reading. Dispose it when done.</summary>
public sealed class ModuleAssetContent(ModuleAssetInfo info, Stream content) : IAsyncDisposable, IDisposable
{
    public ModuleAssetInfo Info { get; } = info;
    public Stream Content { get; } = content;

    public void Dispose() => Content.Dispose();

    public ValueTask DisposeAsync() => Content.DisposeAsync();
}

/// <summary>
/// Files a module keeps: pictures, documents it generates, what a person uploads in its pages. Private to the module, held in the gateway's
/// database so a backup carries them, and served through the API with the content type they were stored with. A module can keep them in
/// <see cref="IModuleContext.DataDirectory"/> too; this is the way that needs no path handling and reaches the module's pages. Added in contract 1.11.
/// </summary>
public interface IModuleAssets
{
    /// <summary>Stores a file under a path, replacing what was there. Throws <see cref="ModuleStorageLimitException"/> when it is too large or the module has used its share.</summary>
    ValueTask<ModuleAssetInfo> PutAsync(string path, Stream content, string contentType, IReadOnlyDictionary<string, string>? metadata = null, string? updatedBy = null, CancellationToken cancellationToken = default);

    ValueTask<ModuleAssetInfo?> GetInfoAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>Null when there is no asset at the path.</summary>
    ValueTask<ModuleAssetContent?> OpenAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>The assets whose path starts with <paramref name="prefix"/> (all of them when it is null), in path order.</summary>
    ValueTask<IReadOnlyList<ModuleAssetInfo>> ListAsync(string? prefix = null, CancellationToken cancellationToken = default);

    ValueTask<bool> DeleteAsync(string path, CancellationToken cancellationToken = default);
}

/// <summary>Who may use the storage Core keeps for a module through the gateway's API. Declared in <c>module.json</c> under <c>access</c>.</summary>
/// <param name="Read">The lowest role that may read documents and assets (default <c>viewer</c>).</param>
/// <param name="Write">The lowest role that may write them (default <c>engineer</c>). Never lower than <see cref="Read"/>.</param>
public sealed record ModuleAccess(string? Read = null, string? Write = null)
{
    public string ReadRole => string.IsNullOrWhiteSpace(Read) ? ModuleRoles.Viewer : Read;

    public string WriteRole => string.IsNullOrWhiteSpace(Write) ? ModuleRoles.Engineer : Write;

    public string? Problem() =>
        !ModuleRoles.IsRole(ReadRole) ? "access.read must be viewer, operator, engineer or admin."
        : !ModuleRoles.IsRole(WriteRole) ? "access.write must be viewer, operator, engineer or admin."
        : ModuleRoles.AtLeast(ReadRole, WriteRole) && !string.Equals(ReadRole, WriteRole, StringComparison.Ordinal)
            ? "access.write cannot be a lower role than access.read."
            : null;
}
