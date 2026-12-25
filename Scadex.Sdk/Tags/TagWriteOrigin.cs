namespace Scadex.Sdk.Tags;

/// <summary>
/// What made a tag write, for the write audit. The principal says on whose authority it was written; the origin
/// says which script did it, and stays with the write when a person started that script.
/// </summary>
public static class TagWriteOrigin
{
    /// <summary>The script console.</summary>
    public const string Console = "console";

    /// <summary>A script the gateway keeps under a name, such as a job on the Scripts page.</summary>
    public static string Script(string name) => $"script:{name}";

    /// <summary>A script action on a view: the view, the component it is on (none for the view's own events) and the event.</summary>
    public static string ViewScript(string view, string? component, string eventName) =>
        $"view:{string.Join(" › ", new[] { view, component, eventName }.Where(part => !string.IsNullOrWhiteSpace(part)))}";

    /// <summary>An HTTP endpoint kept on the gateway, by its name. Added in contract 1.13.</summary>
    public static string Endpoint(string name) => $"endpoint:{name}";
}
