using Scadex.Sdk.Tags;

namespace Scadex.Sdk.Modules;

/// <summary>A script a module asks the gateway's sandbox to run on its behalf.</summary>
/// <param name="Source">A function body, written as a screen script is: it reads with <c>tag(path)</c>, writes with
/// <c>writeTag(path, value)</c>, and may <c>return</c> a value.</param>
/// <param name="PrincipalId">Who the script's tag writes are attributed to in the write audit.</param>
/// <param name="EventName">What the script sees as <c>event.name</c>.</param>
/// <param name="Parameters">What the script sees as <c>event.params</c>. They also fill <c>{name}</c> in tag paths.</param>
/// <param name="DryRun">Runs the script but only reports the writes it asked for, applying none of them.</param>
/// <param name="CorrelationId">Recorded with each write, so the audit can be traced back to this run.</param>
public sealed record ModuleScriptRequest(
    string Source,
    string PrincipalId,
    string? EventName = null,
    IReadOnlyDictionary<string, string>? Parameters = null,
    bool DryRun = false,
    string? CorrelationId = null)
{
    /// <summary>
    /// What the script sees as <c>event.value</c> (and <c>val</c>): the tag change, alarm move or message that started it.
    /// Not a constructor parameter, so modules built against an older SDK keep loading.
    /// </summary>
    public ScadexValue? EventValue { get; init; }

    /// <summary>
    /// Which script this is, built with <see cref="TagWriteOrigin"/> and recorded with each of its writes.
    /// Not a constructor parameter, so modules built against an older SDK keep loading.
    /// </summary>
    public string? Origin { get; init; }

    /// <summary>
    /// How many of the gateway's own calls to itself led to this run: what stood in the <c>X-Scadex-Hops</c> header of the request that started it, or in the
    /// message (<see cref="ModuleMessage.Hops"/>). A script that calls out with <c>system.net</c> passes on one more, and the gateway ends the chain when it gets long, so
    /// scripts that call each other run out. Added in contract 1.13.
    /// </summary>
    public int Hops { get; init; }

    /// <summary>
    /// Leaves a turn for the others: somebody outside the gateway decides how often this script runs, so together such scripts never take the last of the
    /// turns modules share (<see cref="IModuleScripts.Concurrency"/>), and a scheduled job always finds one. Where there is only one turn, they take it one at a time.
    /// Added in contract 1.13.
    /// </summary>
    public bool LeavesATurn { get; init; }

    /// <summary>
    /// What the script gets for its calls to other systems in a dry run, where none is sent: the answer whose <see cref="ModuleTrialAnswer.Call"/> is the call's.
    /// A call without one gets an empty answer with status 200. Not used in a real run. Added in contract 1.13.
    /// </summary>
    public IReadOnlyList<ModuleTrialAnswer>? TrialAnswers { get; init; }
}

/// <summary>
/// The answer a script got, or is to get, for a call to another system that a dry run doesn't send. Added in contract 1.13.
/// </summary>
/// <param name="Call">Which call: the method, the address without its query, and the HTTP connection's name in brackets where there is one, as
/// <see cref="ModuleScriptResult.NotSent"/> has it.</param>
/// <param name="Status">200 to 599.</param>
/// <param name="Body">The answer's body, or null for an empty one.</param>
public sealed record ModuleTrialAnswer(string Call, int Status = 200, string? Body = null);

/// <summary>One write the script asked for, and what became of it. <see cref="Applied"/> is false for a dry run.</summary>
public sealed record ModuleScriptWrite(string Path, ScadexValue Value, bool Applied, string? Error = null);

/// <summary>One line the script logged with <c>console.log</c>, <c>info</c>, <c>warn</c>, <c>error</c> or <c>debug</c>.</summary>
public sealed record ModuleScriptLog(string Level, string Message);

/// <param name="Ok">The script finished and every write it asked for was applied.</param>
/// <param name="Error">Why the script stopped, or the first write that failed.</param>
/// <param name="Value">What the script returned, or null when it returned nothing.</param>
/// <param name="Writes">The writes the script asked for, in order. Writes after a failed one are not attempted.</param>
/// <param name="Logs">What the script logged, cut short past the sandbox's limit.</param>
/// <param name="Duration">From asking for a worker to the last write.</param>
public sealed record ModuleScriptResult(
    bool Ok,
    string? Error,
    ScadexValue? Value,
    IReadOnlyList<ModuleScriptWrite> Writes,
    IReadOnlyList<ModuleScriptLog> Logs,
    TimeSpan Duration)
{
    /// <summary>
    /// The calls to other systems a dry run did not send, each once, in the order they were first made, with the answer the script got instead. Empty for a real run,
    /// and there too when the script failed. Added in contract 1.13.
    /// </summary>
    public IReadOnlyList<ModuleTrialAnswer> NotSent { get; init; } = [];
}

/// <summary>
/// The gateway's script sandbox, as a module may use it. A script runs in a separate worker process under hard
/// memory, statement and time limits, sees live tag values, and its writes are applied only once it has finished,
/// so one stopped by a limit or an error changes nothing. Module scripts take turns, a few at a time (<see cref="Concurrency"/>), so they never take the
/// workers screens and expression tags depend on.
/// </summary>
public interface IModuleScripts
{
    /// <summary>The longest a module script may run, in CPU time.</summary>
    TimeSpan TimeLimit { get; }

    /// <summary>How many module scripts the gateway runs at once, across every module.</summary>
    int Concurrency => 1;

    ValueTask<ModuleScriptResult> RunAsync(ModuleScriptRequest request, CancellationToken cancellationToken);
}
