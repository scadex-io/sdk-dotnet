using Scadex.Sdk.Tags;

namespace Scadex.Sdk.Tests;

/// <summary>
/// Paths with providers: every stored path is [Prov]A.B; an unqualified one is input only, read into the gateway's default provider;
/// the gateway's own are [system]x (any case on input, lower case written); [~] is the gateway's default provider, whichever it is when used.
/// </summary>
public sealed class TagPathsTests
{
    [Theory]
    [InlineData("[Line_B]Plant.Tank.Level", "Line_B", "Plant.Tank.Level")]
    [InlineData("[P]", "P", "")]
    [InlineData("[P]A", "P", "A")]
    [InlineData("Plant.Tank", null, "Plant.Tank")]
    [InlineData("A", null, "A")]
    [InlineData("", null, "")]
    [InlineData("[not a name]x", null, "[not a name]x")]
    [InlineData("[]x", null, "[]x")]
    [InlineData("[]", null, "[]")]
    [InlineData("[", null, "[")]
    [InlineData("[P", null, "[P")]
    [InlineData("[a.b]x", null, "[a.b]x")]
    [InlineData("[é]x", null, "[é]x")]
    [InlineData("@gateway.version", null, "@gateway.version")]
    [InlineData("[system]time", "system", "time")]
    [InlineData("[SYSTEM]time", "system", "time")]
    [InlineData("[System]version", "system", "version")]
    [InlineData("[sYsTeM]", "system", "")]
    [InlineData("[~]Plant.Tank", "~", "Plant.Tank")]
    [InlineData("[~]", "~", "")]
    [InlineData("[P]a]b", "P", "a]b")]
    [InlineData("[P][Q]x", "P", "[Q]x")]
    [InlineData("[a-b_C9]x", "a-b_C9", "x")]
    public void A_path_splits_into_its_provider_and_the_rest(string path, string? provider, string local)
    {
        Assert.Equal((provider, local), TagPaths.Split(path));
    }

    [Fact]
    public void A_provider_name_may_be_64_characters_and_not_65()
    {
        var sixtyFour = new string('a', 64);
        var sixtyFive = new string('a', 65);

        Assert.Equal((sixtyFour, "x"), TagPaths.Split($"[{sixtyFour}]x"));
        Assert.Equal((null, $"[{sixtyFive}]x"), TagPaths.Split($"[{sixtyFive}]x"));
        Assert.True(TagPaths.IsValidProviderName(sixtyFour));
        Assert.False(TagPaths.IsValidProviderName(sixtyFive));
        Assert.Equal(64, TagPaths.MaxProviderNameLength);
    }

    [Theory]
    [InlineData("Line_B", true)]
    [InlineData("a-b-1", true)]
    [InlineData("A", true)]
    [InlineData("9", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("@x", false)]
    [InlineData("a b", false)]
    [InlineData("a.b", false)]
    [InlineData("a]b", false)]
    [InlineData("a[b", false)]
    [InlineData("~", false)]
    [InlineData("é", false)]
    [InlineData("日本", false)]
    [InlineData("a\n", false)]
    public void A_provider_is_named_with_ASCII_letters_digits_underscores_and_dashes(string? name, bool valid)
    {
        Assert.Equal(valid, TagPaths.IsValidProviderName(name));
    }

    [Fact]
    public void The_names_the_contract_gives_are_these()
    {
        Assert.Equal("default", TagPaths.DefaultProvider);
        Assert.Equal("system", TagPaths.SystemProvider);
        Assert.Equal("[system]", TagPaths.GatewayRoot);
        Assert.Equal("~", TagPaths.GatewayDefault);
        Assert.Equal("[~]", TagPaths.GatewayDefaultRoot);
    }

    [Theory]
    [InlineData("[P]A.B.C", "[P]A.B", "C")]
    [InlineData("[P]A.B", "[P]A", "B")]
    [InlineData("[P]A", "[P]", "A")]
    [InlineData("[P]", null, "P")]
    [InlineData("A.B", "A", "B")]
    [InlineData("A", null, "A")]
    [InlineData("", null, "")]
    [InlineData("[~]A.B", "[~]A", "B")]
    [InlineData("[~]A", "[~]", "A")]
    [InlineData("[SYSTEM]a.b", "[system]a", "b")]
    public void The_parent_of_a_providers_top_level_tag_is_the_providers_top_and_not_nothing(string path, string? parent, string leaf)
    {
        Assert.Equal(parent, TagPaths.Parent(path));
        Assert.Equal(leaf, TagPaths.Leaf(path));
    }

    [Theory]
    [InlineData("[P]A.B", new[] { "A", "B" })]
    [InlineData("[P]A", new[] { "A" })]
    [InlineData("[P]", new string[0])]
    [InlineData("A.B.C", new[] { "A", "B", "C" })]
    [InlineData("", new string[0])]
    public void The_segments_are_the_names_inside_the_provider(string path, string[] segments)
    {
        Assert.Equal(segments, TagPaths.Segments(path));
        Assert.Equal(segments.Length == 0 ? "" : string.Join('.', segments), TagPaths.Local(path));
    }

    [Fact]
    public void A_child_is_named_under_its_parent_whatever_the_parent_is()
    {
        Assert.Equal("X", TagPaths.Child(null, "X"));
        Assert.Equal("X", TagPaths.Child("", "X"));
        Assert.Equal("[P]X", TagPaths.Child("[P]", "X"));
        Assert.Equal("[P]A.X", TagPaths.Child("[P]A", "X"));
        Assert.Equal("A.X", TagPaths.Child("A", "X"));
        Assert.Equal("[~]X", TagPaths.Child("[~]", "X"));
    }

    [Fact]
    public void A_parent_and_a_leaf_make_the_path_again_for_every_qualified_path_with_a_name()
    {
        foreach (var path in new[] { "[P]A", "[P]A.B", "[P]A.B.C", "[Line_B]Line1.Motor1", "[system]time", "[~]A.B", "[default]Plant.Tank.Level" })
            Assert.Equal(path, TagPaths.Child(TagPaths.Parent(path), TagPaths.Leaf(path)));
    }

    [Fact]
    public void Ancestors_run_from_the_top_down_and_never_include_the_providers_top()
    {
        Assert.Equal(["[P]A", "[P]A.B"], TagPaths.Ancestors("[P]A.B.C", includeSelf: false));
        Assert.Equal(["[P]A", "[P]A.B", "[P]A.B.C"], TagPaths.Ancestors("[P]A.B.C", includeSelf: true));
        Assert.Equal(["A", "A.B"], TagPaths.Ancestors("A.B.C", includeSelf: false));
        Assert.Empty(TagPaths.Ancestors("[P]A", includeSelf: false));
        Assert.Equal(["[P]A"], TagPaths.Ancestors("[P]A", includeSelf: true));
        Assert.Empty(TagPaths.Ancestors("[P]", includeSelf: true));
        Assert.Empty(TagPaths.Ancestors("", includeSelf: true));
    }

    [Fact]
    public void The_last_ancestor_of_a_path_is_its_parent_whenever_the_parent_is_a_tag()
    {
        foreach (var path in new[] { "[P]A.B", "[P]A.B.C", "A.B.C.D" })
            Assert.Equal(TagPaths.Parent(path), TagPaths.Ancestors(path, includeSelf: false).Last());
    }

    [Fact]
    public void A_path_is_at_or_under_itself_and_under_its_ancestors_and_never_under_a_name_that_only_starts_alike()
    {
        Assert.True(TagPaths.IsAtOrUnder("[P]A.B", "[P]A.B"));
        Assert.True(TagPaths.IsAtOrUnder("[P]A.B", "[P]A"));
        Assert.True(TagPaths.IsAtOrUnder("[P]A.B", "[P]"));
        Assert.True(TagPaths.IsAtOrUnder("[P]", "[P]"));
        Assert.False(TagPaths.IsAtOrUnder("[P]AB", "[P]A"));
        Assert.False(TagPaths.IsAtOrUnder("[P]A", "[P]A.B"));
        Assert.False(TagPaths.IsAtOrUnder("A.B", "[P]"));
        Assert.False(TagPaths.IsAtOrUnder("[Q]A.B", "[P]"));
        Assert.False(TagPaths.IsAtOrUnder("[PP]A", "[P]"));
        Assert.True(TagPaths.IsAtOrUnder("A.B", "A"));
        Assert.False(TagPaths.IsAtOrUnder("AB", "A"));
    }

    [Fact]
    public void Every_path_names_its_provider_and_systems_name_is_written_lower_case()
    {
        Assert.Equal("[default]Plant.X", TagPaths.Qualify("default", "Plant.X"));
        Assert.Equal("[default]", TagPaths.RootOf("default"));
        Assert.Equal("[system]version", TagPaths.Qualify("SYSTEM", "version"));
        Assert.Equal("[system]", TagPaths.RootOf("System"));
        Assert.Equal("[Acme]Plant.X", TagPaths.Qualified("Plant.X", "Acme"));
        Assert.Equal("[system]time", TagPaths.Qualified("[System]time", "Acme"));
        Assert.Equal("[Other]X", TagPaths.Qualified("[Other]X", "Acme"));
        Assert.Equal("[~]X", TagPaths.Qualified("[~]X", "Acme"));
        Assert.Null(TagPaths.ProviderOf("Plant.X"));
        Assert.Equal("P", TagPaths.ProviderOf("[P]Plant.X"));
        Assert.True(TagPaths.IsSystemPath("[system]performance.cpu"));
        Assert.True(TagPaths.IsSystemPath("[SYSTEM]performance.cpu"));
        Assert.True(TagPaths.IsSystemPath("[system]"));
        Assert.False(TagPaths.IsSystemPath("[default]system.x"));
        Assert.False(TagPaths.IsSystemPath("system.x"));
        Assert.False(TagPaths.IsSystemPath(null));
    }

    [Fact]
    public void Provider_names_are_case_sensitive_except_system()
    {
        Assert.Equal("[Acme]X", TagPaths.Qualify("Acme", "X"));
        Assert.NotEqual(TagPaths.Qualify("acme", "X"), TagPaths.Qualify("Acme", "X"));
        Assert.True(TagPaths.IsSystem("SyStEm"));
        Assert.False(TagPaths.IsSystem("systems"));
        Assert.False(TagPaths.IsSystem(null));
    }

    [Fact]
    public void A_path_that_is_qualified_splits_and_joins_back_to_itself()
    {
        foreach (var path in new[] { "[P]A.B", "[P]", "[Line_B]Line1.Motor1", "[system]time", "[a-b]x.y.z" })
        {
            var (provider, local) = TagPaths.Split(path);
            Assert.Equal(path, TagPaths.Qualify(provider!, local));
        }
    }

    [Fact]
    public void Tilde_is_the_gateway_default_provider_as_a_reference_and_no_provider_name()
    {
        Assert.True(TagPaths.IsQualified("[~]A"));
        Assert.True(TagPaths.IsGatewayDefault(TagPaths.ProviderOf("[~]A")));
        Assert.True(TagPaths.IsGatewayDefaultPath("[~]A.B"));
        Assert.True(TagPaths.IsGatewayDefaultPath("[~]"));
        Assert.False(TagPaths.IsGatewayDefaultPath("[default]A.B"));
        Assert.False(TagPaths.IsGatewayDefaultPath("A.B"));
        Assert.False(TagPaths.IsGatewayDefaultPath(null));
        Assert.False(TagPaths.IsGatewayDefault("default"));
        Assert.False(TagPaths.IsGatewayDefault(null));
        Assert.False(TagPaths.IsValidProviderName("~"));
        Assert.Equal("[~]A", TagPaths.Parent("[~]A.B"));
        Assert.Equal("[~]", TagPaths.Parent("[~]A"));
    }

    [Fact]
    public void A_path_is_qualified_when_it_names_a_provider_and_a_provider_top_is_only_the_brackets()
    {
        Assert.True(TagPaths.IsQualified("[P]A"));
        Assert.True(TagPaths.IsQualified("[P]"));
        Assert.False(TagPaths.IsQualified("A.B"));
        Assert.False(TagPaths.IsQualified("[not a name]x"));
        Assert.False(TagPaths.IsQualified(null));
        Assert.False(TagPaths.IsQualified(""));

        Assert.True(TagPaths.IsProviderRoot("[P]"));
        Assert.True(TagPaths.IsProviderRoot("[~]"));
        Assert.False(TagPaths.IsProviderRoot("[P]A"));
        Assert.False(TagPaths.IsProviderRoot("A"));
        Assert.False(TagPaths.IsProviderRoot("[not a name]"));
    }
}
