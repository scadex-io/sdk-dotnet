using System.Text.Json;
using Scadex.Sdk.Tags;

namespace Scadex.Sdk.Modules;

/// <summary>A watched tag took a new value, quality or timestamp.</summary>
/// <param name="Path">The tag's canonical path: <c>[provider]A.B</c>.</param>
/// <param name="Current">What the runtime accepted.</param>
/// <param name="Previous">What the tag held before, or null when the subscription had not seen it hold anything.</param>
/// <param name="Initial">True for the one pass made when the subscription starts, which reports each tag as it is now and
/// is not a change.</param>
public sealed record ModuleTagChange(string Path, TagValueUpdate Current, TagValueUpdate? Previous, bool Initial = false);

/// <summary>An alarm moved to a state a module may act on.</summary>
/// <param name="Event"><c>active</c>, <c>acknowledged</c> or <c>cleared</c>.</param>
/// <param name="At">When the gateway saw the move.</param>
public sealed record ModuleAlarmEvent(
    string Event,
    string AlarmId,
    string Name,
    string TagPath,
    int Severity,
    double? Value,
    string? Quality,
    string? AcknowledgedBy,
    DateTimeOffset At);

/// <summary>A message sent by name: from a script's <c>system.util.sendMessage</c>, or by a module or a person over the API.</summary>
/// <param name="Name">What the sender called it.</param>
/// <param name="Payload">Any JSON the sender attached, or null.</param>
/// <param name="Sender">Who sent it, as the gateway knows them, or null.</param>
public sealed record ModuleMessage(string Name, JsonElement? Payload, string? Sender)
{
    public const int MaxNameChars = 64;

    /// <summary>
    /// How many of the gateway's own calls to itself lie before this message; a module that runs a script for it passes the number on
    /// (<see cref="ModuleScriptRequest.Hops"/>). Not a constructor parameter, so modules built against an older SDK keep loading. Added in contract 1.13.
    /// </summary>
    public int Hops { get; init; }

    /// <summary>A name is letters, digits, dots, dashes and underscores, so it reads the same in a URL, a log and a script.</summary>
    public static bool IsValidName(string? name) =>
        !string.IsNullOrEmpty(name) && name.Length <= MaxNameChars
        && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_');
}

/// <summary>
/// What happens on the gateway, as a module may hear of it. Taking an event only queues it on the subscription's own task,
/// so a handler that is slow, or that fails, can hold up nothing but itself: the tag runtime and the alarm engine never wait
/// for one. Handlers are called one at a time, in the order things happened. A subscription made by a module ends with it.
/// Added in contract 1.7: a module that uses it declares <c>sdkVersion</c> 1.7, so it never loads on an older gateway where this
/// would be missing.
/// </summary>
public interface IModuleEvents
{
    /// <summary>The path as the gateway names the tag: a path without a provider is the default provider's.</summary>
    string CanonicalPath(string path);

    /// <summary>
    /// Hears of every accepted value of these tags. Each change names the tag's canonical path and what it held before; the
    /// subscription learns what the tags hold now as it starts, so the first change already has a previous value. With
    /// <paramref name="reportInitial"/> the handler is first called once per tag that has a value, with
    /// <see cref="ModuleTagChange.Initial"/> set. Disposing it stops the events; a module that makes a new one disposes the old.
    /// </summary>
    ValueTask<IDisposable> SubscribeTagsAsync(
        IReadOnlyCollection<string> paths,
        Func<ModuleTagChange, ValueTask> handler,
        bool reportInitial = false,
        CancellationToken cancellationToken = default);

    /// <summary>Hears each time an alarm goes active, is acknowledged or clears. A shelved alarm's moves are reported too.</summary>
    IDisposable SubscribeAlarms(Func<ModuleAlarmEvent, ValueTask> handler);

    /// <summary>Hears every message sent by name.</summary>
    IDisposable SubscribeMessages(Func<ModuleMessage, ValueTask> handler);

    /// <summary>Sends a message. The answer is how many subscriptions it was handed to, which says nothing about what they did with it.</summary>
    ValueTask<int> SendMessageAsync(ModuleMessage message, CancellationToken cancellationToken = default);
}
