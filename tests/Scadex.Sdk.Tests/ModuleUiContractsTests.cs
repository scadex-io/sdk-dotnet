using System.Text.Json;
using Scadex.Sdk.Modules;

namespace Scadex.Sdk.Tests;

/// <summary>What a module may declare about its pages and its storage (contract 1.11): the rules Core holds a module.json to before any of its code loads.</summary>
public sealed class ModuleUiContractsTests
{
    private static ModuleNavSection Section(string id = "stuff", params ModuleNavItem[] items) =>
        new(id, "Stuff", Items: items.Length == 0 ? [new ModuleNavItem("Home", "/")] : items);

    private static string? Problem(params ModuleNavSection[] sections) => new ModuleUiManifest(Sections: sections).Problem();

    [Fact]
    public void A_manifest_with_no_sections_is_fine_and_has_no_pages()
    {
        var manifest = new ModuleUiManifest();

        Assert.Null(manifest.Problem());
        Assert.False(manifest.HasPages);
        Assert.Equal("index.js", manifest.EntryFile);
    }

    [Fact]
    public void The_entry_defaults_to_index_js_and_may_be_named()
    {
        Assert.Equal("index.js", new ModuleUiManifest(Entry: "  ").EntryFile);
        Assert.Equal("app/main.js", new ModuleUiManifest(Entry: " app/main.js ").EntryFile);
    }

    [Theory]
    [InlineData("../x.js")]
    [InlineData("/x.js")]
    [InlineData("a b.js")]
    [InlineData("x.ts")]
    [InlineData("a/../x.js")]
    public void The_entry_is_a_js_file_inside_the_ui_folder(string entry) =>
        Assert.NotNull(new ModuleUiManifest(Entry: entry).Problem());

    [Theory]
    [InlineData("style.css", false)]
    [InlineData("css/a.css", false)]
    [InlineData("style.js", true)]
    [InlineData("../a.css", true)]
    public void A_style_sheet_is_a_css_file_inside_the_ui_folder(string style, bool refused) =>
        Assert.Equal(refused, new ModuleUiManifest(Styles: [style]).Problem() is not null);

    [Fact]
    public void A_section_without_a_placement_sits_in_the_modules_group_and_run_is_no_longer_a_placement()
    {
        Assert.Equal("modules", new ModuleNavSection("ok", "T").PlacementOrDefault);
        Assert.Equal(["build", "view", "modules", "foot"], ModuleNavPlacement.All);
        Assert.NotNull(Problem(new ModuleNavSection("ok", "T", Placement: "run", Items: [new ModuleNavItem("A", "/a")])));
    }

    [Fact]
    public void A_section_needs_a_plain_id_a_title_a_known_placement_and_role_and_at_least_one_page()
    {
        Assert.Null(Problem(Section()));
        Assert.NotNull(Problem(new ModuleNavSection("Bad Id", "T", Items: [new ModuleNavItem("A", "/a")])));
        Assert.NotNull(Problem(new ModuleNavSection("ok", "", Items: [new ModuleNavItem("A", "/a")])));
        Assert.NotNull(Problem(new ModuleNavSection("ok", new string('x', 41), Items: [new ModuleNavItem("A", "/a")])));
        Assert.NotNull(Problem(new ModuleNavSection("ok", "T", Detail: new string('x', 81), Items: [new ModuleNavItem("A", "/a")])));
        Assert.NotNull(Problem(new ModuleNavSection("ok", "T", Placement: "side", Items: [new ModuleNavItem("A", "/a")])));
        Assert.NotNull(Problem(new ModuleNavSection("ok", "T", Role: "root", Items: [new ModuleNavItem("A", "/a")])));
        Assert.NotNull(Problem(new ModuleNavSection("ok", "T", Into: "Bad Area", Items: [new ModuleNavItem("A", "/a")])));
        Assert.NotNull(Problem(new ModuleNavSection("ok", "T")));
    }

    [Theory]
    [InlineData("build")]
    [InlineData("view")]
    [InlineData("modules")]
    [InlineData("foot")]
    public void A_section_sits_with_what_builds_the_plant_what_is_viewed_the_modules_own_tiles_or_at_the_foot(string placement) =>
        Assert.Null(Problem(new ModuleNavSection("ok", "T", Placement: placement, Items: [new ModuleNavItem("A", "/a")])));

    [Theory]
    [InlineData("/", true)]
    [InlineData("/a", true)]
    [InlineData("/a/b-c/d_e.f~g%20h", true)]
    [InlineData("a", false)]
    [InlineData("", false)]
    [InlineData("/a/", false)]
    [InlineData("//a", false)]
    [InlineData("/a b", false)]
    [InlineData("/a?x=1", false)]
    [InlineData("/a#x", false)]
    [InlineData("/../a", false)]
    [InlineData("/a/./b", false)]
    public void A_page_path_is_a_plain_path_with_a_leading_slash(string path, bool allowed) =>
        Assert.Equal(allowed, Problem(Section("s", new ModuleNavItem("P", path))) is null);

    [Fact]
    public void A_page_path_may_appear_once_in_the_whole_manifest()
    {
        Assert.NotNull(Problem(Section("one", new ModuleNavItem("A", "/a")), Section("two", new ModuleNavItem("B", "/a"))));
        Assert.NotNull(Problem(Section("one", new ModuleNavItem("A", "/a"), new ModuleNavItem("B", "/a"))));
        Assert.Null(Problem(Section("one", new ModuleNavItem("A", "/a")), Section("two", new ModuleNavItem("B", "/b"))));
    }

    [Fact]
    public void Two_sections_cannot_share_an_id()
    {
        Assert.NotNull(Problem(Section("same", new ModuleNavItem("A", "/a")), Section("same", new ModuleNavItem("B", "/b"))));
    }

    [Fact]
    public void A_fold_holds_pages_one_level_deep_and_has_no_path_of_its_own()
    {
        var fold = new ModuleNavItem("Tickets", Children: [new ModuleNavItem("Open", "/open"), new ModuleNavItem("Closed", "/closed")]);

        Assert.Null(Problem(Section("s", fold)));
        Assert.True(fold.IsFold);
        Assert.NotNull(Problem(Section("s", new ModuleNavItem("Both", "/x", Children: [new ModuleNavItem("C", "/c")]))));
        Assert.NotNull(Problem(Section("s", new ModuleNavItem("Outer", Children: [new ModuleNavItem("Inner", Children: [new ModuleNavItem("Deep", "/d")])]))));
        Assert.NotNull(Problem(Section("s", new ModuleNavItem("NoPath"))));
    }

    [Fact]
    public void The_landing_page_is_one_of_the_sections_pages_including_those_in_folds()
    {
        var items = new[] { new ModuleNavItem("A", "/a"), new ModuleNavItem("Fold", Children: [new ModuleNavItem("B", "/b")]) };

        Assert.Null(Problem(new ModuleNavSection("s", "S", Landing: "/b", Items: items)));
        Assert.NotNull(Problem(new ModuleNavSection("s", "S", Landing: "/c", Items: items)));
    }

    [Fact]
    public void An_item_may_ask_for_a_role_and_must_name_one_that_exists()
    {
        Assert.Null(Problem(Section("s", new ModuleNavItem("A", "/a", Role: "admin"))));
        Assert.NotNull(Problem(Section("s", new ModuleNavItem("A", "/a", Role: "owner"))));
    }

    [Theory]
    [InlineData("users", true)]
    [InlineData("life-buoy", true)]
    [InlineData("icons/a.svg", true)]
    [InlineData("a.png", true)]
    [InlineData("Users", false)]
    [InlineData("a.gif", false)]
    [InlineData("../a.svg", false)]
    [InlineData("a b", false)]
    public void An_icon_is_a_name_or_an_svg_or_png_file_of_the_module(string icon, bool allowed) =>
        Assert.Equal(allowed, Problem(new ModuleNavSection("s", "S", Icon: icon, Items: [new ModuleNavItem("A", "/a")])) is null);

    [Fact]
    public void There_is_a_limit_to_sections_items_and_folds()
    {
        var sections = Enumerable.Range(0, ModuleUiManifest.MaxSections + 1).Select(i => Section($"s{i}", new ModuleNavItem("A", $"/p{i}"))).ToArray();
        var items = Enumerable.Range(0, ModuleUiManifest.MaxItemsPerSection + 1).Select(i => new ModuleNavItem("A", $"/p{i}")).ToArray();
        var children = Enumerable.Range(0, ModuleUiManifest.MaxChildren + 1).Select(i => new ModuleNavItem("A", $"/c{i}")).ToArray();

        Assert.NotNull(Problem(sections));
        Assert.NotNull(Problem(new ModuleNavSection("big", "Big", Items: items)));
        Assert.NotNull(Problem(Section("fold", new ModuleNavItem("Fold", Children: children))));
        Assert.Null(Problem(Section("ok", new ModuleNavItem("Fold", Children: children[..ModuleUiManifest.MaxChildren]))));
    }

    [Fact]
    public void A_manifest_reads_from_the_json_of_a_module_json()
    {
        const string json = """
            { "entry": "app.js", "styles": ["app.css"], "sections": [ { "id": "crm", "title": "CRM", "role": "admin", "placement": "foot", "landing": "/a",
              "items": [ { "label": "A", "path": "/a", "icon": "users" }, { "label": "F", "startClosed": true, "children": [ { "label": "B", "path": "/b" } ] } ] } ] }
            """;

        var manifest = JsonSerializer.Deserialize<ModuleUiManifest>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        Assert.Null(manifest.Problem());
        Assert.True(manifest.HasPages);
        Assert.Equal(("app.js", "crm", "admin", "foot"), (manifest.EntryFile, manifest.Sections![0].Id, manifest.Sections[0].RoleOrDefault, manifest.Sections[0].PlacementOrDefault));
        Assert.True(manifest.Sections[0].Items![1].StartClosed);
    }

    // ---- roles ----

    [Theory]
    [InlineData("viewer", "viewer", true)]
    [InlineData("admin", "viewer", true)]
    [InlineData("operator", "engineer", false)]
    [InlineData("engineer", "engineer", true)]
    [InlineData("viewer", "admin", false)]
    [InlineData("nonsense", "viewer", true)]
    [InlineData("nonsense", "operator", false)]
    [InlineData(null, "viewer", true)]
    public void A_role_may_do_what_the_roles_below_it_may(string? role, string minimum, bool allowed) =>
        Assert.Equal(allowed, ModuleRoles.AtLeast(role, minimum));

    [Fact]
    public void The_roles_are_the_gateways_four_lowest_first()
    {
        Assert.Equal(["viewer", "operator", "engineer", "admin"], ModuleRoles.All);
        Assert.True(ModuleRoles.IsRole("admin"));
        Assert.False(ModuleRoles.IsRole("Admin"));
        Assert.False(ModuleRoles.IsRole(null));
    }

    // ---- storage ----

    [Theory]
    [InlineData("accounts", true)]
    [InlineData("a.b_c-d", true)]
    [InlineData("0a", true)]
    [InlineData("Accounts", false)]
    [InlineData("", false)]
    [InlineData("-a", false)]
    [InlineData("a b", false)]
    public void A_collection_name_is_lowercase_words(string name, bool allowed) => Assert.Equal(allowed, ModuleStorage.IsCollection(name));

    [Fact]
    public void A_collection_name_is_at_most_64_characters() =>
        Assert.True(ModuleStorage.IsCollection(new string('a', 64)) && !ModuleStorage.IsCollection(new string('a', 65)));

    [Theory]
    [InlineData("a1", true)]
    [InlineData("A.b:c@d~e+f-g_h", true)]
    [InlineData("", false)]
    [InlineData("a/b", false)]
    [InlineData(" a", false)]
    [InlineData(".a", false)]
    public void A_document_id_is_a_short_token(string id, bool allowed) => Assert.Equal(allowed, ModuleStorage.IsDocumentId(id));

    [Theory]
    [InlineData("name", true)]
    [InlineData("address.country", true)]
    [InlineData("_private", true)]
    [InlineData("a.b.c.d.e", true)]
    [InlineData("a.b.c.d.e.f", false)]
    [InlineData("1a", false)]
    [InlineData("a b", false)]
    [InlineData("a;b", false)]
    [InlineData("a..b", false)]
    [InlineData("$id", false)]
    public void A_field_is_written_with_dots_for_the_levels_inside_it(string field, bool allowed) => Assert.Equal(allowed, ModuleStorage.IsFieldPath(field));

    [Theory]
    [InlineData("a.txt", true)]
    [InlineData("logos/acme (1).png", true)]
    [InlineData("a/b/c.d", true)]
    [InlineData("", false)]
    [InlineData("/a", false)]
    [InlineData("a/", false)]
    [InlineData("a//b", false)]
    [InlineData("../a", false)]
    [InlineData("a/../b", false)]
    [InlineData(".hidden", false)]
    [InlineData("a/.hidden", false)]
    [InlineData("a.", false)]
    [InlineData("a b ", false)]
    [InlineData("a\\b", false)]
    [InlineData("a?b", false)]
    [InlineData("a#b", false)]
    public void An_asset_path_cannot_climb_out_or_name_a_hidden_file(string path, bool allowed) => Assert.Equal(allowed, ModuleStorage.IsAssetPath(path));

    [Fact]
    public void An_asset_path_is_at_most_240_characters() =>
        Assert.True(ModuleStorage.IsAssetPath(new string('a', 120) + "/" + new string('b', 119)) && !ModuleStorage.IsAssetPath(new string('a', 120) + "/" + new string('b', 120)));

    [Fact]
    public void Access_defaults_to_viewers_reading_and_engineers_writing_and_writing_is_never_lower_than_reading()
    {
        Assert.Equal(("viewer", "engineer"), (new ModuleAccess().ReadRole, new ModuleAccess().WriteRole));
        Assert.Null(new ModuleAccess().Problem());
        Assert.Null(new ModuleAccess("admin", "admin").Problem());
        Assert.Null(new ModuleAccess("operator", "engineer").Problem());
        Assert.NotNull(new ModuleAccess("admin", "engineer").Problem());
        Assert.NotNull(new ModuleAccess("everyone").Problem());
        Assert.NotNull(new ModuleAccess(Write: "nobody").Problem());
    }

    [Fact]
    public void A_write_that_lost_a_race_says_which_version_the_document_is_at()
    {
        var conflict = new ModuleDocumentConflictException("accounts", "a1", 3);

        Assert.Equal(3, conflict.CurrentVersion);
        Assert.Contains("version 3", conflict.Message);
        Assert.Contains("does not exist", new ModuleDocumentConflictException("accounts", "a1", null).Message);
    }

    [Fact]
    public void The_context_offers_none_of_the_new_things_unless_a_gateway_gives_them()
    {
        // a module built for 1.11 and run by a context that was written before it still gets answers, which are nulls it can check for
        IModuleContext context = new BareContext();

        Assert.Null(context.Ui);
        Assert.Null(context.Documents);
        Assert.Null(context.Assets);
    }

    private sealed class BareContext : IModuleContext
    {
        public ITagRuntime Tags => throw new NotSupportedException();
        public IModuleStateStore State => throw new NotSupportedException();
        public Microsoft.Extensions.Logging.ILogger Logger => throw new NotSupportedException();
        public string DataDirectory => "";
    }
}
