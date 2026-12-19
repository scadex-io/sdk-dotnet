using System.Text;
using System.Text.Json;

namespace Scadex.Sdk.Modules;

/// <summary>One document the gateway could not apply, and why.</summary>
public sealed record ProjectApplyError(string Path, string Message);

/// <summary>What applying documents to the live project did. Documents that could not be applied are in <see cref="Errors"/>.</summary>
public sealed record ProjectApplyResult(int Created, int Updated, int Deleted, IReadOnlyList<ProjectApplyError> Errors);

/// <summary>
/// The gateway's project data, as a module may read and write it: the parts that live in the gateway's database (tags, tag types,
/// start screens, reports, event streams, alarm pipelines, modes) as text documents, one per thing, laid out as <see cref="ProjectLayout"/>
/// says. The views are files in the project folder already. Added in contract 1.4: a module that uses it declares <c>sdkVersion</c> 1.4.
/// </summary>
public interface IProjectData
{
    /// <summary>The project folder: <c>screens/</c> holds the views, and a module may keep the rest of the documents beside them. Null when the gateway has none.</summary>
    string? ProjectDirectory { get; }

    /// <summary>The documents the database yields right now, by path relative to the project folder, with forward slashes.</summary>
    ValueTask<IReadOnlyDictionary<string, string>> CaptureAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Makes the live project match these documents (every document of <see cref="ProjectLayout.DatabaseFolders"/> the caller has).
    /// Only what differs from <see cref="CaptureAsync"/> is touched, through the same code the editors use, so drivers, alarms and
    /// instances are told. A document that cannot be applied is reported and the rest still are.
    /// </summary>
    ValueTask<ProjectApplyResult> ApplyAsync(IReadOnlyDictionary<string, string> documents, CancellationToken cancellationToken);

    /// <summary>Reads the views from the project folder again, after something other than the gateway changed the files.</summary>
    void ReloadViews();
}

/// <summary>
/// Where each kind of project data goes in the repository, and how a name becomes a file name and back.
/// The project folder, which already holds the views as <c>screens/**.json</c>.
/// </summary>
public static class ProjectLayout
{
    public const string Screens = "screens";
    public const string Tags = "tags";
    public const string Types = "types";
    public const string StartScreens = "start-screens";
    public const string Reports = "reports";
    public const string Dashboards = "dashboards";
    public const string EventStreams = "event-streams";
    public const string AlarmPipelines = "alarm-pipelines";
    public const string Modes = "modes";
    public const string FormatFile = "scadex.json";

    /// <summary>The folders whose files are written from the gateway's database. Views are files already.</summary>
    public static readonly string[] DatabaseFolders = [Tags, Types, StartScreens, Reports, Dashboards, EventStreams, AlarmPipelines, Modes];

    // ---- names ----

    /// <summary>A name as one path segment: characters a file system or git would mind become %XX, so every name round-trips.</summary>
    public static string EncodeSegment(string name)
    {
        var text = new StringBuilder(name.Length);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            var leadingDot = c == '.' && i == 0;
            var trailing = (c is ' ' or '.') && i == name.Length - 1;
            var unsafeChar = c < 0x20 || c == 0x7f || c is '/' or '\\' or ':' or '*' or '?' or '"' or '<' or '>' or '|' or '%';
            if (unsafeChar || leadingDot || trailing) text.Append('%').Append(((int)c).ToString("X2"));
            else text.Append(c);
        }
        return text.ToString();
    }

    public static string DecodeSegment(string segment)
    {
        if (!segment.Contains('%')) return segment;
        var text = new StringBuilder(segment.Length);
        for (var i = 0; i < segment.Length; i++)
        {
            if (segment[i] == '%' && i + 2 < segment.Length && int.TryParse(segment.AsSpan(i + 1, 2), System.Globalization.NumberStyles.HexNumber, null, out var code))
            {
                text.Append((char)code);
                i += 2;
            }
            else text.Append(segment[i]);
        }
        return text.ToString();
    }

    // ---- tags ----

    /// <summary>
    /// The layout this version of Scadex writes, in <see cref="FormatFile"/>: 3 since every provider holds its tags and its types as two
    /// trees (a type is named <c>[default]Csw.Motor</c>, as a tag can be; its file is <c>types/default/Csw/Motor.json</c>). Format 2
    /// (types named by a segment of their provider's tags inside the documents) and format 1 (<c>tags/Plant/Line1.json</c>, no provider) are
    /// not applied.
    /// </summary>
    public const int Format = 3;

    /// <summary>[default]Plant.Line1.Motor1 is tags/default/Plant/Line1/Motor1.json: the provider's folder, then the path inside it.</summary>
    public static string TagFile(string tagPath)
    {
        var (provider, local) = Scadex.Sdk.Tags.TagPaths.Split(tagPath);
        var segments = new[] { provider ?? Scadex.Sdk.Tags.TagPaths.DefaultProvider }.Concat(local.Split('.'));
        return $"{Tags}/{string.Join('/', segments.Select(EncodeSegment))}.json";
    }

    public static string? TagPathOf(string file) => DottedPathOf(file, Tags);

    // ---- types ----

    /// <summary>[default]Motors.Pump (a type: the types tree of default) is types/default/Motors/Pump.json.</summary>
    public static string TypeFile(string typePath)
    {
        var (provider, local) = Scadex.Sdk.Tags.TagPaths.Split(typePath);
        var segments = new[] { provider ?? Scadex.Sdk.Tags.TagPaths.DefaultProvider }.Concat(local.Split('.'));
        return $"{Types}/{string.Join('/', segments.Select(EncodeSegment))}.json";
    }

    public static string? TypePathOf(string file) => DottedPathOf(file, Types);

    /// <summary>tags/P/A/B.json is [P]A.B, and so is types/P/A/B.json (in P's types tree). Null for a file that is not one, or names no valid provider.</summary>
    private static string? DottedPathOf(string file, string folder)
    {
        if (!file.StartsWith(folder + "/", StringComparison.Ordinal) || !file.EndsWith(".json", StringComparison.Ordinal)) return null;
        var middle = file[(folder.Length + 1)..^".json".Length];
        var parts = middle.Split('/').Select(DecodeSegment).ToArray();
        if (parts.Length < 2 || !Scadex.Sdk.Tags.TagPaths.IsValidProviderName(parts[0])) return null;
        return Scadex.Sdk.Tags.TagPaths.Qualify(parts[0], string.Join('.', parts[1..]));
    }

    /// <summary>The layout number a <see cref="FormatFile"/> states; 1 for a missing or unreadable one (the first layout).</summary>
    public static int FormatOf(string? formatFileText)
    {
        if (string.IsNullOrWhiteSpace(formatFileText)) return 1;
        try
        {
            using var doc = JsonDocument.Parse(formatFileText);
            return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("format", out var f) && f.TryGetInt32(out var n) ? n : 1;
        }
        catch (JsonException) { return 1; }
    }

    // ---- id-keyed documents ----

    /// <summary>"pump-alarms-3f2a9c1b.json": readable, and still one file per id.</summary>
    public static string IdFile(string folder, string name, string id)
    {
        var slug = new StringBuilder();
        foreach (var c in name.ToLowerInvariant())
            slug.Append(char.IsAsciiLetterOrDigit(c) ? c : '-');
        var clean = System.Text.RegularExpressions.Regex.Replace(slug.ToString(), "-+", "-").Trim('-');
        if (clean.Length == 0) clean = "item";
        if (clean.Length > 48) clean = clean[..48].TrimEnd('-');
        var shortId = new string(id.Where(char.IsAsciiLetterOrDigit).Take(8).ToArray());
        return $"{folder}/{clean}-{shortId}.json";
    }

    // ---- classification ----

    public static string AreaOf(string path)
    {
        var top = path.Split('/')[0];
        return top switch
        {
            Screens => "views",
            Tags => "tags",
            Types => "types",
            StartScreens => "start-screens",
            Reports => "reports",
            Dashboards => "dashboards",
            EventStreams => "event-streams",
            AlarmPipelines => "alarm-pipelines",
            Modes => "modes",
            _ => "other",
        };
    }

    public static bool IsDocument(string path) =>
        path.EndsWith(".json", StringComparison.Ordinal) && DatabaseFolders.Contains(path.Split('/')[0]);

    /// <summary>What a person calls the thing a file holds. <paramref name="content"/> may be null for a deleted file.</summary>
    public static string LabelOf(string path, string? content)
    {
        switch (AreaOf(path))
        {
            case "tags": return TagPathOf(path) ?? path;
            case "types": return TypePathOf(path) ?? path;
        }
        if (content is not null)
        {
            try
            {
                using var doc = JsonDocument.Parse(content);
                if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(name.GetString()))
                    return name.GetString()!;
            }
            catch (JsonException) { /* mid-conflict text is not JSON */ }
        }
        return Path.GetFileNameWithoutExtension(path);
    }

    /// <summary>A repo-relative path git printed, safe to use under the project folder: no climbing out, no absolute paths.</summary>
    public static bool IsSafeRelative(string path) =>
        !string.IsNullOrWhiteSpace(path) && !path.StartsWith('/') && !path.Contains('\\') && !path.Contains('\0')
        && !path.Split('/').Any(part => part is ".." or "." or "" or ".git") && !path.StartsWith(".git/");
}


/// <summary>Claims Core puts on a signed-in person's principal, beyond the identifier, email and role, for a module's endpoints to read.</summary>
public static class ModuleClaims
{
    /// <summary>The person's name as they gave it. Absent for an API key, whose principal carries the key's name as <c>ClaimTypes.Name</c>.</summary>
    public const string DisplayName = "display_name";
}
