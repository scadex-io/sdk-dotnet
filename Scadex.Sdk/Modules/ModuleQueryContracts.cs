using System.Text.Json;

namespace Scadex.Sdk.Modules;

/// <summary>
/// The gateway's named queries (Data &gt; Named queries), as a module may run them: by name, with values for their parameters. The SQL and the
/// database stay on the gateway. A module runs them as an engineer would, as its scripts do, so a query kept for administrators is refused.
/// Added in contract 1.13: a module that uses it declares <c>sdkVersion</c> 1.13, so it never loads on an older gateway where this would be missing.
/// </summary>
public interface IModuleQueries
{
    ValueTask<ModuleQueryResult> RunAsync(ModuleQueryRequest request, CancellationToken cancellationToken = default);
}

/// <param name="Name">The query's name.</param>
/// <param name="Parameters">Values by parameter name, as JSON. A parameter left out takes its default.</param>
/// <param name="PrincipalId">On whose account it runs, as the gateway's logs show it.</param>
/// <param name="DryRun">Runs an update and rolls it back, so nothing is changed.</param>
public sealed record ModuleQueryRequest(string Name, IReadOnlyDictionary<string, JsonElement>? Parameters, string PrincipalId, bool DryRun = false);

/// <summary>How a named query ended.</summary>
public enum ModuleQueryOutcome
{
    Ok,
    /// <summary>A value that was given doesn't fit its parameter, or one that is needed is missing: whoever gave it can put it right.</summary>
    BadParameters,
    /// <summary>There is no such query, it is turned off, its database can't be reached, or the statement failed.</summary>
    Failed,
}

/// <param name="Outcome">How it ended.</param>
/// <param name="Rows">The rows of a query, each an object by column name. Null for an update and for a failure.</param>
/// <param name="RowsAffected">How many rows an update changed, or would have changed in a dry run. Null for a query.</param>
/// <param name="Error">Why it didn't run. For <see cref="ModuleQueryOutcome.Failed"/> it may hold the database's own words: for a log, not for a stranger.</param>
public sealed record ModuleQueryResult(ModuleQueryOutcome Outcome, JsonElement? Rows, int? RowsAffected, string? Error);
