namespace Scadex.Sdk.Tags;

/// <summary>
/// Tag paths and the providers that hold them. A path is the provider's name in brackets and the dot-separated path inside it:
/// <c>[default]Plant.Tank1.Level</c>, <c>[Line_B]Line1.Motor1</c>. That qualified string is the path everywhere: stored,
/// subscribed, written, kept in history. The gateway's own tags are the provider <c>system</c>'s (<c>[system]time</c>), a name
/// accepted in any case and always written lowercase.
/// <para>
/// Every provider holds two trees: its tags and its types. Both are addressed the same way (a type is <c>[default]Motor</c>, as a
/// tag can be), so what a path names is told by where it is used: a type context (a type's own path, a nested member's type, the
/// type one extends) reads the type tree, everything else the tag tree. The rows say so themselves (<c>Tag.Tree</c>).
/// </para>
/// <para>
/// <c>[~]</c> is the gateway's default provider, whichever that is when the path is used: a reference written <c>[~]X</c> (or
/// bare, <c>X</c>, which is read as <c>[~]X</c>) follows the setting. Rows always live in a provider by name: <c>[~]</c> is input
/// and references only.
/// </para>
/// </summary>
public static class TagPaths
{
    /// <summary>The name the gateway's first provider (id <c>default</c>) starts with. It can be renamed like any other.</summary>
    public const string DefaultProvider = "default";

    /// <summary>The gateway's own tags and the types that come with Scadex: <c>[system]…</c>. Any case on input; written lowercase.</summary>
    public const string SystemProvider = "system";

    /// <summary>The top of the gateway's own tags.</summary>
    public const string GatewayRoot = "[system]";

    /// <summary>The gateway's default provider, whichever it is when the path is used: <c>[~]X</c>.</summary>
    public const string GatewayDefault = "~";

    /// <summary>The top of the gateway's default provider as a reference: <c>[~]</c>.</summary>
    public const string GatewayDefaultRoot = "[~]";

    public const int MaxProviderNameLength = 64;

    /// <summary>Letters, digits, <c>_</c> and <c>-</c>; never empty. Case matters (except for <c>system</c>).</summary>
    public static bool IsValidProviderName(string? name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > MaxProviderNameLength) return false;
        foreach (var c in name)
        {
            if (!(char.IsAsciiLetterOrDigit(c) || c is '_' or '-')) return false;
        }
        return true;
    }

    /// <summary>Whether a provider name is <c>~</c>, the gateway's default provider whichever it is.</summary>
    public static bool IsGatewayDefault(string? provider) => provider == GatewayDefault;

    /// <summary>Whether a path is written in the gateway's default provider by <c>[~]</c>.</summary>
    public static bool IsGatewayDefaultPath(string? path) => path is not null && path.StartsWith(GatewayDefaultRoot, StringComparison.Ordinal);

    /// <summary>Whether a provider name is System's, in any case.</summary>
    public static bool IsSystem(string? provider) => string.Equals(provider, SystemProvider, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The provider a path names and the path inside it: <c>[P]A.B</c> is ("P", "A.B"), <c>[P]</c> is ("P", ""), <c>A.B</c> is
    /// (null, "A.B"), <c>[~]A.B</c> is ("~", "A.B"). System's name comes back lowercase whatever case it was written in. Something
    /// that only looks like a prefix (<c>[a b]x</c>) is no provider: it is returned whole, as an unqualified path.
    /// </summary>
    public static (string? Provider, string Local) Split(string path)
    {
        if (path.Length > 2 && path[0] == '[')
        {
            var close = path.IndexOf(']', 1);
            if (close > 1)
            {
                var name = path[1..close];
                if (name == GatewayDefault) return (GatewayDefault, path[(close + 1)..]);
                if (IsValidProviderName(name)) return (IsSystem(name) ? SystemProvider : name, path[(close + 1)..]);
            }
        }
        return (null, path);
    }

    /// <summary>Whether a path names its provider (<c>[~]</c> included).</summary>
    public static bool IsQualified(string? path) => path is not null && Split(path).Provider is not null;

    /// <summary>The provider a path names, or null for an unqualified one (input only: nothing is stored that way).</summary>
    public static string? ProviderOf(string path) => Split(path).Provider;

    /// <summary>The path inside its provider, without the prefix.</summary>
    public static string Local(string path) => Split(path).Local;

    /// <summary>A path inside a provider: <c>[provider]local</c>.</summary>
    public static string Qualify(string provider, string local) => $"[{(IsSystem(provider) ? SystemProvider : provider)}]{local}";

    /// <summary>
    /// The path as stored: one naming its provider is returned with System's name lowercased; an unqualified one is put in
    /// <paramref name="defaultProvider"/> (the gateway's default provider's name, which only the gateway knows).
    /// </summary>
    public static string Qualified(string path, string defaultProvider)
    {
        var (provider, local) = Split(path);
        return Qualify(provider ?? defaultProvider, local);
    }

    /// <summary>The key of a provider's top (what its top-level tags name as their parent): <c>[P]</c>.</summary>
    public static string RootOf(string provider) => Qualify(provider, "");

    /// <summary>Whether the path is a provider's top, <c>[P]</c>, with nothing after it.</summary>
    public static bool IsProviderRoot(string path)
    {
        var (provider, local) = Split(path);
        return provider is not null && local.Length == 0;
    }

    /// <summary>Whether a path is one of the gateway's own (System's tags or types), its top included.</summary>
    public static bool IsSystemPath(string? path) => path is not null && IsSystem(Split(path).Provider);

    /// <summary>
    /// The path a tag's parent has: <c>[P]A.B</c> → <c>[P]A</c>, <c>[P]A</c> → <c>[P]</c> (the provider's top, not none),
    /// <c>[P]</c> → null. An unqualified <c>A.B</c> (input) → <c>A</c>, <c>A</c> → null.
    /// </summary>
    public static string? Parent(string path)
    {
        var (provider, local) = Split(path);
        if (local.Length == 0) return null;
        var dot = local.LastIndexOf('.');
        if (provider is null) return dot >= 0 ? local[..dot] : null;
        return dot >= 0 ? Qualify(provider, local[..dot]) : RootOf(provider);
    }

    /// <summary>A tag's own name, the last part of its path. A provider's top is named after the provider.</summary>
    public static string Leaf(string path)
    {
        var (provider, local) = Split(path);
        if (local.Length == 0) return provider ?? "";
        var dot = local.LastIndexOf('.');
        return dot >= 0 ? local[(dot + 1)..] : local;
    }

    /// <summary>The names a path is made of, inside its provider: <c>[P]A.B</c> → ["A", "B"].</summary>
    public static string[] Segments(string path)
    {
        var local = Local(path);
        return local.Length == 0 ? [] : local.Split('.');
    }

    /// <summary>The path of a tag named <paramref name="name"/> in <paramref name="parent"/> (a provider's top <c>[P]</c>, or a tag).</summary>
    public static string Child(string? parent, string name)
    {
        if (string.IsNullOrEmpty(parent)) return name;
        return IsProviderRoot(parent) ? parent + name : $"{parent}.{name}";
    }

    /// <summary>
    /// The ancestors of a path, nearest last, the path itself included when <paramref name="includeSelf"/>: <c>[P]A.B.C</c> →
    /// <c>[P]A</c>, <c>[P]A.B</c>(, <c>[P]A.B.C</c>). A provider's top is not a tag, so it is never one of them.
    /// </summary>
    public static IEnumerable<string> Ancestors(string path, bool includeSelf)
    {
        var (provider, local) = Split(path);
        if (local.Length == 0) yield break;
        var segments = local.Split('.');
        var end = includeSelf ? segments.Length : segments.Length - 1;
        for (var i = 1; i <= end; i++)
        {
            var part = string.Join('.', segments[..i]);
            yield return provider is null ? part : Qualify(provider, part);
        }
    }

    /// <summary>Whether <paramref name="path"/> is <paramref name="ancestor"/> or lies under it (a provider's top holds all its tags).</summary>
    public static bool IsAtOrUnder(string path, string ancestor)
    {
        if (path == ancestor) return true;
        if (IsProviderRoot(ancestor)) return path.StartsWith(ancestor, StringComparison.Ordinal) && path.Length > ancestor.Length;
        return path.StartsWith(ancestor + ".", StringComparison.Ordinal);
    }
}
