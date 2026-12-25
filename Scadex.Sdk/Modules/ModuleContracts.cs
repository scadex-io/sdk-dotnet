using Microsoft.Extensions.Logging;
using Scadex.Sdk.Tags;
using Scadex.Sdk.Drivers;

namespace Scadex.Sdk.Modules;

public enum ScadexModuleKind
{
    Driver,
    Historian,
    Processor,
    Exporter,
    Integration,
}

public sealed record ModuleManifest(
    string Id,
    string Name,
    ScadexModuleKind Kind,
    string Description,
    IReadOnlyCollection<string>? Capabilities = null,
    string? Technology = null,
    DriverExperienceDescriptor? Driver = null,
    bool RequiresLicense = false);

public interface IScadexModule
{
    ModuleManifest Manifest { get; }
    ValueTask StartAsync(IModuleContext context, CancellationToken cancellationToken);
    ValueTask StopAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Optional: a module that has work to do as the gateway stops, and needs the gateway for it (its tags, its scripts, the other
/// modules). Called once, when the gateway begins to stop, before any module or service is stopped; the module is then stopped as
/// usual. Not called when a module is stopped by itself, from the Modules page: that is <see cref="IScadexModule.StopAsync"/>.
/// The gateway waits for it at most 10 seconds. Added in contract 1.7.
/// </summary>
public interface IModuleGatewayStopHandler
{
    ValueTask GatewayStoppingAsync(CancellationToken cancellationToken);
}

public interface IModuleContext
{
    ITagRuntime Tags { get; }
    IModuleStateStore State { get; }
    ILogger Logger { get; }

    /// <summary>A private, persistent directory for this module's own files.</summary>
    string DataDirectory { get; }

    /// <summary>
    /// The valid signed grant installed for this module's id, or null when there is none.
    /// A paid module should refuse to start unless this names it: Core only enforces what
    /// a package declares, and a wrapper module can declare that it needs no licence.
    /// </summary>
    LicenseGrant? License => null;

    /// <summary>
    /// The gateway's script sandbox, or null on a gateway that offers none to modules. Added in
    /// contract 1.3: a module that uses it declares <c>sdkVersion</c> 1.3, so it never loads
    /// on an older gateway where this would be missing.
    /// </summary>
    IModuleScripts? Scripts => null;

    /// <summary>
    /// The project's data as documents, to read and to apply, or null on a gateway that offers none to modules. Added in
    /// contract 1.4: a module that uses it declares <c>sdkVersion</c> 1.4, so it never loads on an older gateway where this would be missing.
    /// </summary>
    IProjectData? Project => null;

    /// <summary>
    /// A way to keep connections in the drivers that allow it, or null on a gateway that offers none to modules. Added in
    /// contract 1.5: a module that uses it declares <c>sdkVersion</c> 1.5, so it never loads on an older gateway where this would
    /// be missing.
    /// </summary>
    IModuleDrivers? Drivers => null;

    /// <summary>
    /// What happens on the gateway, as events: tag changes, alarm moves and messages, or null on a gateway that offers none to
    /// modules. Added in contract 1.7: a module that uses it declares <c>sdkVersion</c> 1.7, so it never loads on an older
    /// gateway where this would be missing.
    /// </summary>
    IModuleEvents? Events => null;

    /// <summary>
    /// The gateway's licence as this module sees it, live, or null on a gateway that offers none to modules. Added in contract 1.10:
    /// a module that uses it declares <c>sdkVersion</c> 1.10, so it never loads on an older gateway where this would be missing.
    /// <see cref="License"/> stays what it was.
    /// </summary>
    IModuleLicenseStatus? LicenseStatus => null;

    /// <summary>
    /// The module's say over the dashboard (badges on its navigation, navigation that depends on what it holds), or null on a gateway that
    /// offers none to modules. Added in contract 1.11: a module that uses it declares <c>sdkVersion</c> 1.11, so it never loads on an older
    /// gateway where this would be missing. What the module ships as pages and navigation is declared in <c>module.json</c> under <c>ui</c>.
    /// </summary>
    IModuleUi? Ui => null;

    /// <summary>
    /// Collections of JSON documents in a corner of the gateway's database that only this module reaches, or null on a gateway that offers none.
    /// Added in contract 1.11; see <see cref="IModuleDocuments"/>.
    /// </summary>
    IModuleDocuments? Documents => null;

    /// <summary>
    /// Files kept for this module by the gateway, served through its API, or null on a gateway that offers none. Added in contract 1.11;
    /// see <see cref="IModuleAssets"/>.
    /// </summary>
    IModuleAssets? Assets => null;

    /// <summary>
    /// The short address the gateway gave this module, such as <c>/endpoints</c>, or null when it asked for none (<c>address</c> in module.json)
    /// or another module already has it. Endpoints marked with <c>AtAddress</c> answer below it. Added in contract 1.13: a module that uses it
    /// declares <c>sdkVersion</c> 1.13, so it never loads on an older gateway where this would be missing.
    /// </summary>
    string? Address => null;

    /// <summary>
    /// The named queries kept on the gateway, to run by name, or null on a gateway that offers none to modules. Added in contract 1.13; see
    /// <see cref="IModuleQueries"/>.
    /// </summary>
    IModuleQueries? Queries => null;
}

/// <summary>
/// Lets a module keep a connection in a driver module it doesn't own (see <see cref="IDriverManagedConnections"/>). The driver is
/// found by the technology its manifest names, such as <c>mqtt</c>, and must be running.
/// </summary>
public interface IModuleDrivers
{
    /// <summary>The connection as the driver now holds it, or null when no running driver of that technology takes managed connections.</summary>
    ValueTask<DriverConnection?> UpsertConnectionAsync(
        string technology,
        string connectionId,
        CreateDriverConnection request,
        CancellationToken cancellationToken = default);

    /// <summary>False when no running driver of that technology takes managed connections.</summary>
    ValueTask<bool> DeleteConnectionAsync(string technology, string connectionId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Durable, module-scoped state. Core stores the payload opaquely and never
/// interprets driver URLs, credentials, addresses, or other technology data.
/// </summary>
public interface IModuleStateStore
{
    ValueTask<IReadOnlyList<ModuleStateEntry>> ListAsync(
        string? prefix = null,
        CancellationToken cancellationToken = default);

    ValueTask<ModuleStateEntry?> GetAsync(
        string key,
        CancellationToken cancellationToken = default);

    ValueTask PutAsync(
        string key,
        string json,
        CancellationToken cancellationToken = default);

    ValueTask DeleteAsync(
        string key,
        CancellationToken cancellationToken = default);
}

public sealed record ModuleStateEntry(
    string Key,
    string Json,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>
/// Optional notification for a module that owns tag bindings. Core reports
/// only opaque instance identifiers; binding interpretation stays in module.
/// </summary>
public interface IModuleBindingListener
{
    ValueTask BindingsChangedAsync(
        IReadOnlyCollection<string> instanceIds,
        CancellationToken cancellationToken);
}

/// <summary>
/// Optional: a "restart" of some of a module's tags. The module drops whatever it keeps live for them
/// (subscriptions, monitored items, cached reads) and makes it again, so the source sends its current
/// values, even when nothing in the bindings changed. Core calls it from the Restart action and after a
/// type or tag edit. Tag IDs are the public IDs of <see cref="Scadex.Sdk.Tags.TagMetadata"/>.
/// </summary>
public interface IModuleTagRestartHandler
{
    ValueTask RestartTagsAsync(
        string instanceId,
        IReadOnlyCollection<string> tagPublicIds,
        CancellationToken cancellationToken);
}

/// <summary>Optional write-command handler for tags owned by a module.</summary>
public interface IModuleWriteHandler
{
    ValueTask<TagWriteResult> WriteAsync(
        ModuleOwnedTag tag,
        TagWriteCommand command,
        CancellationToken cancellationToken);
}

public interface ITagRuntime
{
    ValueTask<IReadOnlyList<ModuleOwnedTag>> ListOwnedAsync(
        string? instanceId = null,
        CancellationToken cancellationToken = default);

    ValueTask<TagValueUpdate> PublishAsync(
        string tagPublicId,
        ScadexValue value,
        ScadexQuality quality,
        DateTimeOffset? sourceTimestamp = null,
        string? correlationId = null,
        CancellationToken cancellationToken = default);

    ValueTask<TagCurrentState?> GetCurrentAsync(
        string tagPublicId,
        CancellationToken cancellationToken = default);

    ValueTask<TagWriteResult> WriteAsync(
        TagWriteCommand command,
        CancellationToken cancellationToken = default);
}

public sealed record ModuleOwnedTag(
    TagMetadata Tag,
    string? InstanceId,
    System.Text.Json.JsonElement Binding);

public sealed record DeviceNode(
    string Id,
    string Name,
    bool HasChildren,
    int? DataType = null,
    IReadOnlyDictionary<string, string>? Metadata = null);

public sealed record DriverValueChange(
    string SourceId,
    ScadexValue Value,
    ScadexQuality Quality,
    DateTimeOffset SourceTimestamp);

public interface IDeviceDriver : IAsyncDisposable
{
    ValueTask ConnectAsync(CancellationToken cancellationToken);
    ValueTask DisconnectAsync(CancellationToken cancellationToken);
    IAsyncEnumerable<DeviceNode> BrowseAsync(string? parentId, CancellationToken cancellationToken);
    ValueTask<DriverValueChange> ReadAsync(string sourceId, CancellationToken cancellationToken);
    ValueTask WriteAsync(string sourceId, ScadexValue value, CancellationToken cancellationToken);
    IAsyncEnumerable<DriverValueChange> SubscribeAsync(
        IReadOnlyCollection<string> sourceIds,
        CancellationToken cancellationToken);
}
