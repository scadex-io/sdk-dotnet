namespace Scadex.Sdk.Modules;

/// <summary>The words <see cref="LicenseStatusInfo.State"/> takes: the state of the gateway's licence.</summary>
public static class LicenseStates
{
    /// <summary>No licence, and the trial has time left. Everything works.</summary>
    public const string Trial = "trial";

    /// <summary>No licence and the trial is used up. A module that needs a licence is stopped by the gateway before it can see this.</summary>
    public const string TrialExpired = "trial-expired";

    /// <summary>A paid or internal licence for this installation.</summary>
    public const string Licensed = "licensed";

    /// <summary>A licence that was valid stopped validating, and everything runs for a while under a banner.</summary>
    public const string Grace = "grace";

    /// <summary>A time-limited licence from the vendor of the product. Everything works until it ends.</summary>
    public const string Evaluation = "evaluation";
}

/// <summary>
/// Where the gateway's licence stands as far as one module is concerned. A module that needs a licence is only started while the
/// gateway lets it run, so what it reads here is what to do <em>within</em> that: show that it is on a trial, or limit itself, or use
/// a feature the licence names. Nothing here lets a module be run that the gateway refused.
/// </summary>
/// <param name="State">One of <see cref="LicenseStates"/>.</param>
/// <param name="Entitled">Whether a licence names this module (or its bundle), as opposed to it running because of a trial.</param>
/// <param name="Customer">Who the licence is for, when there is one.</param>
/// <param name="EndsAt">When the entitlement ends, if the one who gave it set an end. Null is for good.</param>
/// <param name="Features">The features the licence names for this module, as the one who gave it chose them.</param>
public sealed record LicenseStatusInfo(
    string State,
    bool Entitled,
    string? Customer,
    DateTimeOffset? EndsAt,
    IReadOnlyList<string> Features)
{
    /// <summary>Whether the module runs because of a trial or an evaluation, not because a licence names it.</summary>
    public bool IsOnTrial => State is LicenseStates.Trial or LicenseStates.Evaluation;

    /// <summary>Whether the gateway is letting everything run for a while because a licence that was valid stopped validating.</summary>
    public bool IsInGrace => State == LicenseStates.Grace;

    /// <summary>
    /// Whether the licence, or the state the gateway is in, lets this module run: a licence names it, or this is a trial, an evaluation or a grace period.
    /// A module that checks for itself (the gateway has already refused it if it should not run) checks this, and not <see cref="Entitled"/> alone.
    /// </summary>
    public bool MayRun => Entitled || IsOnTrial || IsInGrace;

    public bool HasFeature(string feature) => Features.Contains(feature, StringComparer.Ordinal);
}

/// <summary>
/// The licence as a module sees it, live: a trial ends, a licence is imported, and the module is told without a restart.
/// Added in contract 1.10.
/// </summary>
public interface IModuleLicenseStatus
{
    LicenseStatusInfo Current { get; }

    /// <summary>Raised when what <see cref="Current"/> says changes. Not raised for the trial counting down.</summary>
    event Action<LicenseStatusInfo>? Changed;
}
