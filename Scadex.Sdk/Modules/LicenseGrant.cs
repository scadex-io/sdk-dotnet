namespace Scadex.Sdk.Modules;

/// <summary>What a signed licence file grants: one module, to one customer.</summary>
public sealed record LicenseGrant(
    string CustomerId,
    string ModuleId,
    DateTimeOffset IssuedAt,
    DateTimeOffset? ExpiresAt = null,
    IReadOnlyList<string>? FeatureFlags = null);
