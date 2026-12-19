using System.Reflection;
using System.Text.Json;
using Scadex.Sdk.Drivers;
using Scadex.Sdk.Modules;
using Scadex.Sdk.Tags;

namespace Scadex.Sdk.Tests;

/// <summary>The version a module is built against, the words the contract fixes, and what a module that offers nothing extra sees.</summary>
public sealed class ContractTests
{
    [Fact]
    public void The_contract_version_is_the_version_the_package_is_built_as()
    {
        var built = Version.Parse(typeof(ContractTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "ScadexSdkVersion").Value!);

        var contract = ScadexSdk.ContractVersion;

        Assert.Equal((built.Major, built.Minor, built.Build), (contract.Major, contract.Minor, contract.Build));
        Assert.True(contract.Major >= 1);
    }

    [Fact]
    public void The_contract_version_is_the_assembly_version_of_the_sdk()
    {
        Assert.Equal(typeof(ScadexSdk).Assembly.GetName().Version, ScadexSdk.ContractVersion);
    }

    [Fact]
    public void A_quality_has_its_three_codes_in_the_order_they_are_stored()
    {
        Assert.Equal(0, (int)ScadexQualityCode.Good);
        Assert.Equal(1, (int)ScadexQualityCode.Uncertain);
        Assert.Equal(2, (int)ScadexQualityCode.Bad);
        Assert.Equal(3, Enum.GetValues<ScadexQualityCode>().Length);
    }

    [Fact]
    public void The_value_kinds_keep_their_order_because_a_kind_may_be_stored_as_a_number()
    {
        Assert.Equal(["Null", "Boolean", "Int64", "UInt64", "Double", "String", "Bytes", "Json"], Enum.GetNames<ScadexValueKind>().Take(8));
        Assert.Equal(Enumerable.Range(0, 8), Enum.GetValues<ScadexValueKind>().Take(8).Select(k => (int)k));
    }

    [Fact]
    public void The_module_kinds_keep_their_order()
    {
        Assert.Equal(["Driver", "Historian", "Processor", "Exporter", "Integration"], Enum.GetNames<ScadexModuleKind>().Take(5));
    }

    [Fact]
    public void The_good_quality_is_one_value_with_no_detail()
    {
        Assert.Same(ScadexQuality.Good, ScadexQuality.Good);
        Assert.Equal(ScadexQualityCode.Good, ScadexQuality.Good.Code);
        Assert.Null(ScadexQuality.Good.Detail);
        Assert.Equal(new ScadexQuality(ScadexQualityCode.Good), ScadexQuality.Good);
        Assert.NotEqual(new ScadexQuality(ScadexQualityCode.Good, "with a word"), ScadexQuality.Good);
        Assert.NotEqual(new ScadexQuality(ScadexQualityCode.Bad), ScadexQuality.Good);
    }

    [Fact]
    public void A_module_manifest_asks_for_nothing_extra_until_it_says_so()
    {
        var manifest = new ModuleManifest("io.example.m", "M", ScadexModuleKind.Integration, "d");

        Assert.Null(manifest.Capabilities);
        Assert.Null(manifest.Technology);
        Assert.Null(manifest.Driver);
        Assert.False(manifest.RequiresLicense);
        Assert.Equal(manifest, new ModuleManifest("io.example.m", "M", ScadexModuleKind.Integration, "d"));
        Assert.NotEqual(manifest, manifest with { RequiresLicense = true });
    }

    // ---- a context that offers nothing extra ---------------------------------------------------------------------------------------------

    private sealed class BareContext : IModuleContext
    {
        public ITagRuntime Tags => throw new NotSupportedException();
        public IModuleStateStore State => throw new NotSupportedException();
        public Microsoft.Extensions.Logging.ILogger Logger => Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
        public string DataDirectory => "data";
    }

    [Fact]
    public void A_context_that_offers_nothing_extra_says_so_with_null_for_each_optional_service_so_a_module_checks_for_it()
    {
        IModuleContext context = new BareContext();

        Assert.Null(context.License);
        Assert.Null(context.Scripts);
        Assert.Null(context.Project);
        Assert.Null(context.Drivers);
        Assert.Null(context.Events);
        Assert.Equal("data", context.DataDirectory);
    }

    private sealed class OneScriptAtATime : IModuleScripts
    {
        public TimeSpan TimeLimit => TimeSpan.FromSeconds(5);
        public ValueTask<ModuleScriptResult> RunAsync(ModuleScriptRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    [Fact]
    public void A_script_sandbox_that_does_not_say_how_many_run_at_once_runs_one()
    {
        IModuleScripts scripts = new OneScriptAtATime();

        Assert.Equal(1, scripts.Concurrency);
    }

    // ---- messages ---------------------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("a", true)]
    [InlineData("A", true)]
    [InlineData("9", true)]
    [InlineData("night.shift-start_1", true)]
    [InlineData("a.b.c", true)]
    [InlineData("-", true)]
    [InlineData("_", true)]
    [InlineData(".", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData(" ", false)]
    [InlineData("a b", false)]
    [InlineData("a/b", false)]
    [InlineData("a:b", false)]
    [InlineData("a?b", false)]
    [InlineData("a#b", false)]
    [InlineData("a%20b", false)]
    [InlineData("é", false)]
    [InlineData("日本", false)]
    [InlineData("a\n", false)]
    public void A_message_name_is_letters_digits_dots_dashes_and_underscores_and_never_empty(string? name, bool valid)
    {
        Assert.Equal(valid, ModuleMessage.IsValidName(name));
    }

    [Fact]
    public void A_message_name_may_be_64_characters_and_not_65()
    {
        Assert.Equal(64, ModuleMessage.MaxNameChars);
        Assert.True(ModuleMessage.IsValidName(new string('a', 64)));
        Assert.False(ModuleMessage.IsValidName(new string('a', 65)));
    }

    [Fact]
    public void A_message_carries_a_payload_of_any_JSON_or_none()
    {
        var withPayload = new ModuleMessage("go", JsonDocument.Parse("{\"n\":1}").RootElement.Clone(), "script");
        var bare = new ModuleMessage("go", null, null);

        Assert.Equal(1, withPayload.Payload!.Value.GetProperty("n").GetInt32());
        Assert.Null(bare.Payload);
        Assert.Null(bare.Sender);
    }

    // ---- the words of the driver contract ---------------------------------------------------------------------------------------------------

    [Fact]
    public void The_capabilities_a_driver_declares_are_these_words_and_no_two_are_alike()
    {
        string[] words =
        [
            DriverCapabilities.Connections, DriverCapabilities.TestConnection, DriverCapabilities.Browse, DriverCapabilities.Discover,
            DriverCapabilities.Read, DriverCapabilities.Write, DriverCapabilities.Subscribe, DriverCapabilities.SetupSnippet,
        ];

        Assert.Equal(["connections", "test-connection", "browse", "discover", "read", "write", "subscribe", "setup-snippet"], words);
        Assert.Equal(words.Length, words.Distinct().Count());
        Assert.All(words, w => Assert.Matches("^[a-z]+(-[a-z]+)*$", w));
    }
}
