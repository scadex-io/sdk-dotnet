using Scadex.Sdk.Tags;

namespace Scadex.Sdk.Modules;

/// <summary>An accepted value and the path its tag has now. The path is null once the tag is deleted.</summary>
public sealed record ModuleValue(string? Path, TagValueUpdate Update);

/// <summary>Accepted values in the order the event backbone stored them.</summary>
/// <param name="Values">The values. Can be empty when the stored messages held nothing readable.</param>
/// <param name="Position">Store this: returning it from <see cref="IModuleValueConsumer.GetValuePositionAsync"/> resumes after this batch.</param>
/// <param name="StreamHead">The newest position known to exist, so <c>StreamHead - Position</c> is how far behind this consumer is.</param>
/// <param name="MissedMessages">Stored messages retention removed before this consumer read them. Non-zero means a real gap in its data.</param>
public sealed record ModuleValueBatch(
    IReadOnlyList<ModuleValue> Values,
    ulong Position,
    ulong StreamHead,
    ulong MissedMessages = 0);

/// <summary>
/// Optional durable feed of every accepted value, for historians, exporters, and
/// processors. Core reads the event backbone once per consumer on its own task, so
/// a slow or failing consumer only falls behind: it can't stall the runtime or
/// another consumer, and downtime becomes catch-up for as long as the backbone
/// retains the values. Delivery is at-least-once and in stream order.
/// </summary>
public interface IModuleValueConsumer
{
    /// <summary>The last position this consumer durably handled, or 0 to start at the oldest retained value.</summary>
    ValueTask<ulong> GetValuePositionAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Handles one batch. Throwing makes Core wait and then read again from
    /// <see cref="GetValuePositionAsync"/>, which hands this consumer the same batch again. Store
    /// <see cref="ModuleValueBatch.Position"/> atomically with the data if possible.
    /// </summary>
    ValueTask ConsumeValuesAsync(ModuleValueBatch batch, CancellationToken cancellationToken);
}

public sealed record ModuleHistoryQuery(
    ulong TagId,
    string Path,
    DateTimeOffset Start,
    DateTimeOffset End,
    int MaxPoints);

public sealed record ModuleHistoryPoint(
    DateTimeOffset Timestamp,
    ScadexValue Value,
    ScadexQuality Quality);

public sealed record ModuleHistoryGap(DateTimeOffset From, DateTimeOffset To);

/// <param name="Points">At most <see cref="ModuleHistoryQuery.MaxPoints"/> points, oldest first.</param>
/// <param name="PreBoundary">The last value before the range, if there is one.</param>
/// <param name="Samples">How many stored samples the range covers before any downsampling.</param>
/// <param name="RetainedFrom">The oldest time this provider still has data for, or null if it has none.</param>
/// <param name="CoveredUntil">The newest time this provider has data for, or null if it has none.</param>
/// <param name="CatchingUp">True while the provider is behind the live stream, so recent values may be missing.</param>
/// <param name="Gaps">Parts of the range the provider never received.</param>
public sealed record ModuleHistoryResult(
    IReadOnlyList<ModuleHistoryPoint> Points,
    ModuleHistoryPoint? PreBoundary,
    long Samples,
    DateTimeOffset? RetainedFrom,
    DateTimeOffset? CoveredUntil = null,
    bool CatchingUp = false,
    IReadOnlyList<ModuleHistoryGap>? Gaps = null);

/// <summary>
/// Optional source for history reads such as <c>tag.replay</c>. Without one, or if
/// it fails, Core answers from what the event backbone still retains.
/// </summary>
public interface IModuleHistoryProvider
{
    ValueTask<ModuleHistoryResult> QueryHistoryAsync(ModuleHistoryQuery query, CancellationToken cancellationToken);
}
