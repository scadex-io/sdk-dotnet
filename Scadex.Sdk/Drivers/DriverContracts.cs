using System.Text.Json;
using System.Text.Json.Serialization;
using Scadex.Sdk.Modules;

namespace Scadex.Sdk.Drivers;

public static class DriverCapabilities
{
    public const string Connections = "connections";
    public const string TestConnection = "test-connection";
    public const string Browse = "browse";
    public const string Discover = "discover";
    public const string Read = "read";
    public const string Write = "write";
    public const string Subscribe = "subscribe";

    /// <summary>
    /// The driver answers <c>GET /connections/{connectionId}/setup</c> with <c>{ title, language, text }</c>: configuration for the
    /// device or agent that connects to the gateway (a driver whose connections are pushed to, not dialled), which the dashboard shows
    /// in a "Set up the agent" tab with a copy button. <c>{origin}</c> in the text stands for the address the gateway is reached at.
    /// </summary>
    public const string SetupSnippet = "setup-snippet";
}

[JsonConverter(typeof(JsonStringEnumConverter<DriverConfigurationFieldType>))]
public enum DriverConfigurationFieldType
{
    Text,
    Secret,
    Number,
    Boolean,
    Select,
}

public sealed record DriverConfigurationOption(string Value, string Label);

public sealed record DriverConfigurationField(
    string Key,
    string Label,
    DriverConfigurationFieldType Type,
    bool Required = false,
    string? Placeholder = null,
    string? DefaultValue = null,
    string? Help = null,
    IReadOnlyList<DriverConfigurationOption>? Options = null);

/// <summary>
/// Schema-driven baseline UX for every driver. A dashboard can render a
/// connection wizard and browse/import flow without understanding technology.
/// </summary>
public sealed record DriverExperienceDescriptor(
    string ConnectionLabel,
    string ConnectionLabelPlural,
    IReadOnlyList<DriverConfigurationField> ConnectionFields,
    string? RootBrowseId = null)
{
    /// <summary>
    /// The fields of a tag's binding, for a driver whose addresses a person types rather than browses (a Modbus register, say).
    /// The dashboard builds the tag form from them: each field's <see cref="DriverConfigurationField.Key"/> is a key of the binding
    /// document, and a select or number field is what its type says. Empty for a driver whose bindings come from browsing only.
    /// Added in contract 1.6: a module that uses it declares <c>sdkVersion</c> 1.6, so it never loads on an older gateway where
    /// the dashboard would not show these fields.
    /// </summary>
    public IReadOnlyList<DriverConfigurationField> BindingFields { get; init; } = [];

    /// <summary>
    /// What the dashboard asks once before it creates tags from the values a person ticked while browsing (a data type for every
    /// register, say). The answers reach <see cref="IScadexDriverModule.DiscoverAsync"/> as <see cref="DriverDiscoverRequest.Options"/>,
    /// keyed by each field's <see cref="DriverConfigurationField.Key"/>. Empty for a driver whose browsing already says what each value is.
    /// Added in contract 1.6, with <see cref="BindingFields"/>.
    /// </summary>
    public IReadOnlyList<DriverConfigurationField> DiscoverFields { get; init; } = [];
}

public sealed record DriverConnection(
    string Id,
    string Name,
    bool Enabled,
    JsonElement Configuration,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record CreateDriverConnection(
    string Name,
    bool? Enabled,
    JsonElement Configuration);

public sealed record UpdateDriverConnection(
    string? Name,
    bool? Enabled,
    JsonElement? Configuration);

public sealed record DriverConnectionTestResult(
    bool Success,
    string Status,
    string? Message = null,
    double? LatencyMs = null);

public sealed record DriverBrowseRequest(
    string? ParentId = null,
    JsonElement? Options = null);

public sealed record DriverBrowseItem(
    string Id,
    string Label,
    string Kind,
    bool HasChildren,
    int? DataType,
    JsonElement Binding,
    IReadOnlyDictionary<string, string>? Metadata = null);

public sealed record DriverBrowseResult(
    string Status,
    IReadOnlyList<DriverBrowseItem> Items,
    string? Message = null,
    string? ContinuationToken = null);

public sealed record DriverDiscoverRequest(
    IReadOnlyList<string> SourceIds,
    string? TargetPath = null,
    JsonElement? Options = null);

public sealed record DriverTagProposal(
    string SourceId,
    string SuggestedPath,
    string Kind,
    int? DataType,
    JsonElement Binding,
    IReadOnlyDictionary<string, string>? Metadata = null);

public sealed record DriverLinkedTag(
    string TagId,
    string Path,
    string Name,
    bool Enabled,
    JsonElement Binding);

/// <summary>
/// Standard driver experience implemented by built-in and third-party modules.
/// Core hosts this contract but never interprets connection configuration,
/// browse identifiers, or tag bindings.
/// </summary>
public interface IScadexDriverModule : IScadexModule
{
    DriverExperienceDescriptor Driver { get; }

    ValueTask<IReadOnlyList<DriverConnection>> ListConnectionsAsync(CancellationToken cancellationToken);
    ValueTask<DriverConnection?> GetConnectionAsync(string connectionId, CancellationToken cancellationToken);
    ValueTask<DriverConnection> CreateConnectionAsync(CreateDriverConnection request, CancellationToken cancellationToken);
    ValueTask<DriverConnection?> UpdateConnectionAsync(string connectionId, UpdateDriverConnection request, CancellationToken cancellationToken);
    ValueTask DeleteConnectionAsync(string connectionId, CancellationToken cancellationToken);
    ValueTask<DriverConnectionTestResult> TestConnectionAsync(string connectionId, CancellationToken cancellationToken);
    ValueTask<IReadOnlyList<DriverLinkedTag>> ListLinkedTagsAsync(string connectionId, CancellationToken cancellationToken);
    ValueTask<DriverBrowseResult> BrowseAsync(string connectionId, DriverBrowseRequest request, CancellationToken cancellationToken);
    ValueTask<IReadOnlyList<DriverTagProposal>> DiscoverAsync(
        string connectionId,
        DriverDiscoverRequest request,
        CancellationToken cancellationToken);
}

/// <summary>
/// One connection's live state, as the gateway publishes it under <c>[system]connection.&lt;driver&gt;.&lt;name&gt;</c>.
/// <paramref name="Address"/> is where it connects, never with a password in it. <paramref name="Details"/> holds what
/// only this driver knows (an MQTT broker's topic count, say), each published as a tag of its own under that name.
/// </summary>
public sealed record DriverConnectionState(
    string Id,
    string Name,
    string Address,
    bool Enabled,
    bool Connected,
    int TagCount,
    string? Error,
    IReadOnlyDictionary<string, Scadex.Sdk.Tags.ScadexValue>? Details = null);

/// <summary>
/// Optional for a driver module: reports each of its connections, switched off ones too, so the gateway can show them
/// as tags. Called every few seconds; answer from what is in memory, never by reaching the device.
/// </summary>
public interface IDriverConnectionStates
{
    ValueTask<IReadOnlyList<DriverConnectionState>> GetConnectionStatesAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Optional for a driver: another module can keep a connection of this driver up to date. The connection has an id the
/// caller picks, so tags bound to it survive a restart, and it is marked as managed by that module: the driver shows it as
/// such and leaves it to its manager. This is how the MQTT Broker module gives the MQTT driver a ready connection to the
/// broker it runs. Core passes <paramref name="managedBy"/> itself (the calling module's id), so a module can't claim to
/// be another.
/// </summary>
public interface IDriverManagedConnections
{
    /// <summary>Creates the connection, or brings an existing one with this id in line with <paramref name="request"/>.</summary>
    ValueTask<DriverConnection> UpsertManagedConnectionAsync(
        string connectionId,
        string managedBy,
        CreateDriverConnection request,
        CancellationToken cancellationToken);

    /// <summary>Removes the connection, but only if <paramref name="managedBy"/> manages it.</summary>
    ValueTask DeleteManagedConnectionAsync(string connectionId, string managedBy, CancellationToken cancellationToken);
}
