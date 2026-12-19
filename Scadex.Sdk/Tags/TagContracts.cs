namespace Scadex.Sdk.Tags;

public enum ScadexQualityCode
{
    Good,
    Uncertain,
    Bad,
}

public sealed record ScadexQuality(ScadexQualityCode Code, string? Detail = null)
{
    public static ScadexQuality Good { get; } = new(ScadexQualityCode.Good);
}

public sealed record TagMetadata(
    ulong Id,
    string PublicId,
    string Path,
    string Kind,
    bool Enabled,
    int? DataType,
    string? Unit,
    string? DisplayName,
    string? Description,
    string? ProducerModuleId = null,
    string? ProducerInstanceId = null);

public sealed record TagValueUpdate(
    ulong TagId,
    ulong Sequence,
    ulong TimelineSequence,
    ScadexValue Value,
    ScadexQuality Quality,
    DateTimeOffset Timestamp,
    string? CorrelationId = null,
    string? ProducerModuleId = null)
{
    /// <summary>The value as its source reported it, when scaling changed it. Not a constructor
    /// parameter, so modules built against an older SDK keep loading.</summary>
    public ScadexValue? RawValue { get; init; }
}

public sealed record TagCurrentState(TagMetadata Tag, TagValueUpdate Update);

public sealed record TagWriteCommand(
    string TagPublicId,
    ScadexValue Value,
    string PrincipalId,
    string? CorrelationId = null,
    DateTimeOffset? RequestedAt = null)
{
    /// <summary>
    /// What made the write when a script did, built with <see cref="TagWriteOrigin"/> and kept in the write audit.
    /// Not a constructor parameter, so modules built against an older SDK keep loading.
    /// </summary>
    public string? Origin { get; init; }
}

public sealed record TagWriteResult(
    bool Accepted,
    TagValueUpdate? Update = null,
    string? Error = null);
