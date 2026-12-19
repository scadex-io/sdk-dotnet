using System.Text.RegularExpressions;

namespace Scadex.Sdk.Modules;

/// <summary>
/// The roles a module names when it says who may see a section or an item, or use the storage the gateway keeps for it. They are the
/// gateway's roles, lowest first: a role may do what the ones before it may.
/// </summary>
public static class ModuleRoles
{
    public const string Viewer = "viewer";
    public const string Operator = "operator";
    public const string Engineer = "engineer";
    public const string Admin = "admin";

    public static IReadOnlyList<string> All { get; } = [Viewer, Operator, Engineer, Admin];

    public static bool IsRole(string? role) => role is not null && All.Contains(role, StringComparer.Ordinal);

    /// <summary>Whether <paramref name="role"/> is at least <paramref name="minimum"/>. An unknown word is the lowest role.</summary>
    public static bool AtLeast(string? role, string? minimum) => Rank(role) >= Rank(minimum);

    private static int Rank(string? role)
    {
        for (var i = 0; i < All.Count; i++)
            if (string.Equals(All[i], role, StringComparison.Ordinal)) return i;
        return 0;
    }
}

/// <summary>
/// Which group of the rail a section's tile sits in: with what builds the plant, with what is looked at and used (the dashboard's own View group),
/// with the modules' own tiles (the default), or at the foot with the gateway.
/// </summary>
public static class ModuleNavPlacement
{
    public const string Build = "build";
    public const string View = "view";
    public const string Modules = "modules";
    public const string Foot = "foot";

    public static IReadOnlyList<string> All { get; } = [Build, View, Modules, Foot];
}

/// <summary>The words <see cref="ModuleNavBadge.Tone"/> takes: the same tones the rest of the dashboard's counts use.</summary>
public static class ModuleNavTones
{
    public const string Info = "info";
    public const string Warning = "warning";
    public const string Intervention = "intervention";
    public const string Alarm = "alarm";
    public const string Running = "running";
    public const string Inactive = "inactive";

    public static IReadOnlyList<string> All { get; } = [Info, Warning, Intervention, Alarm, Running, Inactive];
}

/// <summary>
/// What a module puts in the dashboard: pages it ships as a script the dashboard mounts, and the navigation that leads to them. Declared in
/// the module's <c>module.json</c> under <c>ui</c>, so Core knows it without running any module code, and added to at run time through
/// <see cref="IModuleUi"/>. Added in contract 1.11.
/// </summary>
/// <param name="Entry">
/// The script that draws the module's pages, a file in the module's <c>ui</c> folder (default <c>index.js</c>). It is a classic script that
/// registers itself with <c>globalThis.scadexModule.register(...)</c>; see the module-ui documentation. Null when the module only adds navigation
/// to pages the gateway already has, or ships no pages.
/// </param>
/// <param name="Styles">Style sheets in the <c>ui</c> folder that the dashboard loads together with the script.</param>
/// <param name="Sections">The navigation: one section is one area of the rail (or a group of entries inside an area the gateway has).</param>
public sealed record ModuleUiManifest(
    string? Entry = null,
    IReadOnlyList<string>? Styles = null,
    IReadOnlyList<ModuleNavSection>? Sections = null)
{
    /// <summary>The folder of a module that holds what the dashboard loads from it.</summary>
    public const string Folder = "ui";

    public const string DefaultEntry = "index.js";

    public const int MaxSections = 8;
    public const int MaxItemsPerSection = 40;
    public const int MaxChildren = 20;

    private static readonly Regex Identifier = new(@"^[a-z0-9][a-z0-9-]{0,39}\z", RegexOptions.Compiled);
    private static readonly Regex PagePath = new(@"^/([A-Za-z0-9._~%-]+(/[A-Za-z0-9._~%-]+)*)?\z", RegexOptions.Compiled);
    private static readonly Regex FileName = new(@"^[A-Za-z0-9._-]+(/[A-Za-z0-9._-]+)*\z", RegexOptions.Compiled);

    /// <summary>The script the dashboard loads, with the default filled in.</summary>
    public string EntryFile => string.IsNullOrWhiteSpace(Entry) ? DefaultEntry : Entry.Trim();

    /// <summary>Whether the module has pages for the dashboard to draw: there is nothing to mount without a script.</summary>
    public bool HasPages => Sections is { Count: > 0 };

    /// <summary>Why this is not allowed, or null when it is. Core checks this before any module code loads.</summary>
    public string? Problem()
    {
        if (!IsFile(EntryFile) || !(EntryFile.EndsWith(".js", StringComparison.Ordinal) || EntryFile.EndsWith(".mjs", StringComparison.Ordinal)))
            return $"ui.entry '{EntryFile}' must be a .js file inside the module's ui folder.";
        foreach (var style in Styles ?? [])
            if (!IsFile(style) || !style.EndsWith(".css", StringComparison.Ordinal))
                return $"ui.styles entry '{style}' must be a .css file inside the module's ui folder.";

        var sections = Sections ?? [];
        if (sections.Count > MaxSections) return $"A module may have at most {MaxSections} navigation sections.";
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var section in sections)
        {
            if (section is null) return "A navigation section is empty.";
            if (section.Problem(paths) is { } problem) return problem;
            if (!ids.Add(section.Id)) return $"Navigation section id '{section.Id}' is used twice.";
        }
        return null;
    }

    internal static bool IsIdentifier(string? value) => value is not null && Identifier.IsMatch(value);

    internal static bool IsPath(string? value) => value is not null && value.Length <= 200 && PagePath.IsMatch(value) && !value.Split('/').Any(part => part is "." or "..");

    /// <summary>A file name inside the ui folder: relative, with no way out of it.</summary>
    public static bool IsFile(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= 200 && FileName.IsMatch(value) && !value.Split('/').Any(part => part is "." or "..");
}

/// <summary>
/// One section of the dashboard's navigation. On its own it is a tile on the rail with a panel of its own beside it; with <see cref="Into"/>
/// its items are added to an area the gateway has instead.
/// </summary>
/// <param name="Id">Names the section inside its module: lowercase letters, digits and dashes.</param>
/// <param name="Title">The tile's label.</param>
/// <param name="Detail">The quieter line under the label on the widened rail.</param>
/// <param name="Icon">An icon's name from the dashboard's set (such as <c>users</c>), or the path of an SVG or PNG in the module's ui folder.</param>
/// <param name="Placement">One of <see cref="ModuleNavPlacement"/>; the default is <c>modules</c>, the group of the modules' own tiles. Ignored with <see cref="Into"/>.</param>
/// <param name="Into">
/// The id of an area the gateway has (<c>gateway</c>, <c>automation</c>, <c>data</c> and so on): the items join that area's panel and no tile
/// is added. An area that is not there on this gateway means the section gets a tile of its own.
/// </param>
/// <param name="Role">The lowest role that sees the section at all (default <c>viewer</c>). Items may ask for more, never for less.</param>
/// <param name="Landing">The path the tile opens when nothing in the section was visited yet (default: the first page).</param>
/// <param name="Items">The pages, in the order the panel lists them.</param>
public sealed record ModuleNavSection(
    string Id,
    string Title,
    string? Detail = null,
    string? Icon = null,
    string? Placement = null,
    string? Into = null,
    string? Role = null,
    string? Landing = null,
    IReadOnlyList<ModuleNavItem>? Items = null)
{
    public string PlacementOrDefault => string.IsNullOrWhiteSpace(Placement) ? ModuleNavPlacement.Modules : Placement;

    public string RoleOrDefault => string.IsNullOrWhiteSpace(Role) ? ModuleRoles.Viewer : Role;

    /// <summary>Why this section is not allowed, or null when it is. <paramref name="paths"/> collects every page path so none is used twice.</summary>
    public string? Problem(ISet<string> paths)
    {
        if (!ModuleUiManifest.IsIdentifier(Id)) return $"Navigation section id '{Id}' must be lowercase letters, digits and dashes (40 at most).";
        if (string.IsNullOrWhiteSpace(Title) || Title.Length > 40) return $"Section '{Id}' needs a title of 1 to 40 characters.";
        if (Detail is { Length: > 80 }) return $"Section '{Id}': the detail is 80 characters at most.";
        if (Icon is not null && !ModuleNavItem.IsIcon(Icon)) return $"Section '{Id}': icon '{Icon}' is neither an icon name nor a .svg or .png file.";
        if (!ModuleNavPlacement.All.Contains(PlacementOrDefault, StringComparer.Ordinal)) return $"Section '{Id}': placement must be build, view, modules or foot.";
        if (Into is not null && !ModuleUiManifest.IsIdentifier(Into)) return $"Section '{Id}': into '{Into}' is not an area id.";
        if (!ModuleRoles.IsRole(RoleOrDefault)) return $"Section '{Id}': role must be viewer, operator, engineer or admin.";
        var items = Items ?? [];
        if (items.Count == 0) return $"Section '{Id}' needs at least one item.";
        if (items.Count > ModuleUiManifest.MaxItemsPerSection) return $"Section '{Id}' has more than {ModuleUiManifest.MaxItemsPerSection} items.";
        var own = new List<string>();
        foreach (var item in items)
        {
            if (item is null) return $"Section '{Id}' has an empty item.";
            if (item.Problem(Id, own, topLevel: true) is { } problem) return problem;
        }
        foreach (var path in own)
            if (!paths.Add(path)) return $"The page '{path}' is listed twice in the module's navigation.";
        if (Landing is not null && !own.Contains(Landing, StringComparer.Ordinal)) return $"Section '{Id}': landing '{Landing}' is not one of its pages.";
        return null;
    }
}

/// <summary>
/// One entry of a section's panel: a page, or a fold of pages (one level deep). The page opens in the dashboard at
/// <c>/m/{module id}{path}</c>, and the module's script is told the path.
/// </summary>
/// <param name="Label">What the row says.</param>
/// <param name="Path">The page's path inside the module, starting with a slash (<c>/</c> is the module's first page). Null for a fold.</param>
/// <param name="Icon">An icon name or the path of an SVG or PNG in the module's ui folder.</param>
/// <param name="Role">The lowest role that sees this entry (default: the section's).</param>
/// <param name="Heading">A small heading above this entry, starting a group of the panel.</param>
/// <param name="StartClosed">A fold stays folded until someone opens it or goes into one of its pages.</param>
/// <param name="Children">The pages of a fold. A fold has no path of its own.</param>
public sealed record ModuleNavItem(
    string Label,
    string? Path = null,
    string? Icon = null,
    string? Role = null,
    string? Heading = null,
    bool StartClosed = false,
    IReadOnlyList<ModuleNavItem>? Children = null)
{
    public bool IsFold => Children is { Count: > 0 };

    internal static bool IsIcon(string value) =>
        ModuleUiManifest.IsIdentifier(value)
        || (ModuleUiManifest.IsFile(value) && (value.EndsWith(".svg", StringComparison.Ordinal) || value.EndsWith(".png", StringComparison.Ordinal)));

    internal string? Problem(string sectionId, List<string> paths, bool topLevel)
    {
        if (string.IsNullOrWhiteSpace(Label) || Label.Length > 40) return $"Section '{sectionId}': every item needs a label of 1 to 40 characters.";
        if (Icon is not null && !IsIcon(Icon)) return $"Section '{sectionId}', '{Label}': icon '{Icon}' is neither an icon name nor a .svg or .png file.";
        if (Role is not null && !ModuleRoles.IsRole(Role)) return $"Section '{sectionId}', '{Label}': role must be viewer, operator, engineer or admin.";
        if (Heading is { Length: > 40 }) return $"Section '{sectionId}', '{Label}': the heading is 40 characters at most.";
        if (IsFold)
        {
            if (!topLevel) return $"Section '{sectionId}', '{Label}': a fold cannot hold another fold.";
            if (Path is not null) return $"Section '{sectionId}', '{Label}': a fold has no path of its own.";
            if (Children!.Count > ModuleUiManifest.MaxChildren) return $"Section '{sectionId}', '{Label}': a fold holds {ModuleUiManifest.MaxChildren} pages at most.";
            foreach (var child in Children)
            {
                if (child is null) return $"Section '{sectionId}', '{Label}': a fold has an empty item.";
                if (child.Problem(sectionId, paths, topLevel: false) is { } problem) return problem;
            }
            return null;
        }
        if (Path is null) return $"Section '{sectionId}', '{Label}': an item needs a path, or children.";
        if (!ModuleUiManifest.IsPath(Path)) return $"Section '{sectionId}', '{Label}': path '{Path}' must start with a slash and hold letters, digits and . _ ~ % - only.";
        paths.Add(Path);
        return null;
    }
}

/// <summary>A count on a section's tile or an item's row, such as the tickets waiting. It states a number; what it means is the plant's to judge.</summary>
/// <param name="Count">The number shown. Zero or less shows nothing.</param>
/// <param name="Tone">One of <see cref="ModuleNavTones"/>.</param>
/// <param name="Label">What the count is of, said in words for a screen reader and the tooltip (<c>3 tickets waiting</c>).</param>
public sealed record ModuleNavBadge(int Count, string Tone = ModuleNavTones.Info, string? Label = null);

/// <summary>
/// The module's say over the dashboard while it runs. Added in contract 1.11: a module that uses it declares <c>sdkVersion</c> 1.11, so it
/// never loads on an older gateway where this would be missing. What it sets is forgotten when the module stops.
/// </summary>
public interface IModuleUi
{
    /// <summary>
    /// Replaces the sections <c>module.json</c> declared, for navigation that depends on what the module holds (a page per vendor, say).
    /// Null goes back to what the manifest says. The same rules apply as for the manifest: an invalid list throws and changes nothing.
    /// </summary>
    void SetSections(IReadOnlyList<ModuleNavSection>? sections);

    /// <summary>Puts a count on a section's tile (<paramref name="target"/> is its id) or on an item's row (its path); null takes it away.</summary>
    void SetBadge(string target, ModuleNavBadge? badge);
}
