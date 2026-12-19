using System.Text.Json;
using Scadex.Sdk.Drivers;

namespace Scadex.Sdk.Tests;

/// <summary>What a driver tells the dashboard about itself, and what a connection looks like: shapes, defaults and how they read from JSON.</summary>
public sealed class DriverContractsTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static DriverExperienceDescriptor Descriptor() => new(
        "Server", "Servers",
        [
            new DriverConfigurationField("host", "Host", DriverConfigurationFieldType.Text, Required: true, Placeholder: null, DefaultValue: "localhost", Help: "Where it is"),
            new DriverConfigurationField("password", "Password", DriverConfigurationFieldType.Secret),
            new DriverConfigurationField("mode", "Mode", DriverConfigurationFieldType.Select, Options: [new DriverConfigurationOption("a", "Alpha"), new DriverConfigurationOption("b", "Beta")]),
        ],
        RootBrowseId: "root")
    {
        BindingFields = [new DriverConfigurationField("address", "Address", DriverConfigurationFieldType.Number, Required: true)],
        DiscoverFields = [new DriverConfigurationField("type", "Data type", DriverConfigurationFieldType.Select, Options: [new DriverConfigurationOption("int16", "16-bit")])],
    };

    // ---- defaults ----------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void A_descriptor_has_no_binding_fields_and_no_discover_fields_until_the_driver_says_so()
    {
        var descriptor = new DriverExperienceDescriptor("Server", "Servers", []);

        Assert.NotNull(descriptor.BindingFields);
        Assert.Empty(descriptor.BindingFields);
        Assert.NotNull(descriptor.DiscoverFields);
        Assert.Empty(descriptor.DiscoverFields);
        Assert.Null(descriptor.RootBrowseId);
    }

    [Fact]
    public void A_field_is_optional_with_nothing_else_set_until_it_says_so()
    {
        var field = new DriverConfigurationField("k", "Label", DriverConfigurationFieldType.Text);

        Assert.False(field.Required);
        Assert.Null(field.Placeholder);
        Assert.Null(field.DefaultValue);
        Assert.Null(field.Help);
        Assert.Null(field.Options);
    }

    [Fact]
    public void The_field_types_are_these_five_in_this_order()
    {
        Assert.Equal(["Text", "Secret", "Number", "Boolean", "Select"], Enum.GetNames<DriverConfigurationFieldType>());
    }

    // ---- as JSON ---------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void A_field_type_is_written_as_its_name_and_not_a_number()
    {
        var json = JsonSerializer.Serialize(new DriverConfigurationField("k", "L", DriverConfigurationFieldType.Secret), Web);

        using var document = JsonDocument.Parse(json);
        Assert.Equal("Secret", document.RootElement.GetProperty("type").GetString());
        Assert.Equal("k", document.RootElement.GetProperty("key").GetString());
        Assert.False(document.RootElement.GetProperty("required").GetBoolean());
    }

    [Theory]
    [InlineData("\"Text\"", DriverConfigurationFieldType.Text)]
    [InlineData("\"Select\"", DriverConfigurationFieldType.Select)]
    [InlineData("\"select\"", DriverConfigurationFieldType.Select)]
    [InlineData("\"BOOLEAN\"", DriverConfigurationFieldType.Boolean)]
    public void A_field_type_is_read_from_its_name_in_any_case(string json, DriverConfigurationFieldType expected)
    {
        var field = JsonSerializer.Deserialize<DriverConfigurationField>($"{{\"key\":\"k\",\"label\":\"L\",\"type\":{json}}}", Web)!;

        Assert.Equal(expected, field.Type);
    }

    [Fact]
    public void A_field_type_that_is_not_one_of_the_five_is_refused()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<DriverConfigurationField>("{\"key\":\"k\",\"label\":\"L\",\"type\":\"Dropdown\"}", Web));
    }

    [Fact]
    public void A_descriptor_goes_into_JSON_and_comes_back_with_everything_in_it()
    {
        var descriptor = Descriptor();

        var back = JsonSerializer.Deserialize<DriverExperienceDescriptor>(JsonSerializer.Serialize(descriptor, Web), Web)!;

        Assert.Equal("Server", back.ConnectionLabel);
        Assert.Equal("Servers", back.ConnectionLabelPlural);
        Assert.Equal("root", back.RootBrowseId);
        Assert.Equal(["host", "password", "mode"], back.ConnectionFields.Select(f => f.Key));
        Assert.Equal(DriverConfigurationFieldType.Secret, back.ConnectionFields[1].Type);
        Assert.Equal("localhost", back.ConnectionFields[0].DefaultValue);
        Assert.True(back.ConnectionFields[0].Required);
        Assert.Equal(["a", "b"], back.ConnectionFields[2].Options!.Select(o => o.Value));
        Assert.Equal(["address"], back.BindingFields.Select(f => f.Key));
        Assert.Equal(["type"], back.DiscoverFields.Select(f => f.Key));
        Assert.Equal("16-bit", back.DiscoverFields[0].Options![0].Label);
    }

    [Fact]
    public void A_descriptor_from_before_binding_fields_existed_reads_with_empty_lists_and_not_nulls()
    {
        const string Old = "{\"connectionLabel\":\"Server\",\"connectionLabelPlural\":\"Servers\",\"connectionFields\":[],\"rootBrowseId\":null}";

        var descriptor = JsonSerializer.Deserialize<DriverExperienceDescriptor>(Old, Web)!;

        Assert.NotNull(descriptor.BindingFields);
        Assert.Empty(descriptor.BindingFields);
        Assert.NotNull(descriptor.DiscoverFields);
        Assert.Empty(descriptor.DiscoverFields);
    }

    [Fact]
    public void A_connection_keeps_its_configuration_as_the_document_it_was_given()
    {
        using var configuration = JsonDocument.Parse("{\"host\":\"10.0.0.5\",\"port\":502,\"tags\":[1,2]}");
        var connection = new DriverConnection("c1", "Plant PLC", true, configuration.RootElement.Clone(), DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(1));

        var back = JsonSerializer.Deserialize<DriverConnection>(JsonSerializer.Serialize(connection, Web), Web)!;

        Assert.Equal("c1", back.Id);
        Assert.True(back.Enabled);
        Assert.Equal("10.0.0.5", back.Configuration.GetProperty("host").GetString());
        Assert.Equal(502, back.Configuration.GetProperty("port").GetInt32());
        Assert.Equal(2, back.Configuration.GetProperty("tags").GetArrayLength());
        Assert.Equal(DateTimeOffset.UnixEpoch.AddDays(1), back.UpdatedAt);
    }

    [Fact]
    public void A_request_to_create_a_connection_needs_only_a_name_and_a_configuration_and_enabled_is_the_servers_to_decide()
    {
        var request = JsonSerializer.Deserialize<CreateDriverConnection>("{\"name\":\"New\",\"configuration\":{\"a\":1}}", Web)!;

        Assert.Equal("New", request.Name);
        Assert.Null(request.Enabled);
        Assert.Equal(1, request.Configuration.GetProperty("a").GetInt32());
    }

    [Fact]
    public void An_update_names_only_what_it_changes()
    {
        var onlyName = JsonSerializer.Deserialize<UpdateDriverConnection>("{\"name\":\"Renamed\"}", Web)!;
        var onlyEnabled = JsonSerializer.Deserialize<UpdateDriverConnection>("{\"enabled\":false}", Web)!;
        var onlyConfiguration = JsonSerializer.Deserialize<UpdateDriverConnection>("{\"configuration\":{\"x\":true}}", Web)!;

        Assert.Equal(("Renamed", (bool?)null, (JsonElement?)null), (onlyName.Name, onlyName.Enabled, onlyName.Configuration));
        Assert.Equal(((string?)null, (bool?)false), (onlyEnabled.Name, onlyEnabled.Enabled));
        Assert.Null(onlyEnabled.Configuration);
        Assert.True(onlyConfiguration.Configuration!.Value.GetProperty("x").GetBoolean());
        Assert.Null(onlyConfiguration.Name);
    }

    [Fact]
    public void A_browse_request_asks_for_the_top_when_it_names_no_parent()
    {
        var request = JsonSerializer.Deserialize<DriverBrowseRequest>("{}", Web)!;

        Assert.Null(request.ParentId);
        Assert.Null(request.Options);
    }

    [Fact]
    public void A_discover_request_lists_the_sources_and_the_answers_to_the_discover_fields()
    {
        var request = JsonSerializer.Deserialize<DriverDiscoverRequest>("{\"sourceIds\":[\"a\",\"b\"],\"targetPath\":\"[P]X\",\"options\":{\"type\":\"int16\"}}", Web)!;

        Assert.Equal(["a", "b"], request.SourceIds);
        Assert.Equal("[P]X", request.TargetPath);
        Assert.Equal("int16", request.Options!.Value.GetProperty("type").GetString());
    }

    [Fact]
    public void A_browse_result_and_a_proposal_carry_the_binding_the_driver_made_up_without_the_gateway_reading_it()
    {
        using var binding = JsonDocument.Parse("{\"opaque\":[1,{\"deep\":true}]}");
        var item = new DriverBrowseItem("id", "Label", "variable", false, 6, binding.RootElement.Clone(), new Dictionary<string, string> { ["k"] = "v" });
        var result = new DriverBrowseResult("ok", [item], "message", "next");
        var proposal = new DriverTagProposal("id", "[P]Label", "native", 6, binding.RootElement.Clone());

        var back = JsonSerializer.Deserialize<DriverBrowseResult>(JsonSerializer.Serialize(result, Web), Web)!;
        var proposalBack = JsonSerializer.Deserialize<DriverTagProposal>(JsonSerializer.Serialize(proposal, Web), Web)!;

        Assert.Equal("next", back.ContinuationToken);
        Assert.Equal("v", back.Items[0].Metadata!["k"]);
        Assert.True(back.Items[0].Binding.GetProperty("opaque")[1].GetProperty("deep").GetBoolean());
        Assert.Equal("[P]Label", proposalBack.SuggestedPath);
        Assert.Equal(6, proposalBack.DataType);
        Assert.Null(proposalBack.Metadata);
    }

    [Fact]
    public void A_connection_state_may_carry_details_as_values_and_an_error_or_none()
    {
        var state = new DriverConnectionState("c", "Plant", "10.0.0.5:502", true, false, 12, "timed out",
            new Dictionary<string, Scadex.Sdk.Tags.ScadexValue> { ["good"] = Scadex.Sdk.Tags.ScadexValue.From(3L) });

        Assert.Equal("timed out", state.Error);
        Assert.Equal(Scadex.Sdk.Tags.ScadexValue.From(3L), state.Details!["good"]);
        Assert.Null(new DriverConnectionState("c", "Plant", "a", true, true, 0, null).Details);
    }

    [Fact]
    public void A_test_result_may_leave_out_the_message_and_the_latency()
    {
        var result = new DriverConnectionTestResult(true, "ok");

        Assert.Null(result.Message);
        Assert.Null(result.LatencyMs);
    }
}
