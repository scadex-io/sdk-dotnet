using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Scadex.Sdk.AspNetCore.Modules;
using Scadex.Sdk.Drivers;

namespace Scadex.Sdk.AspNetCore.Tests;

/// <summary>
/// The baseline API every driver module gets (<c>MapStandardDriverEndpoints</c>): the routes, how a handler binds what the gateway hands it,
/// and what each one answers. Called with a fake driver and without a gateway.
/// </summary>
public sealed class DriverEndpointsTests
{
    private readonly FakeDriver _driver = new();
    private readonly RecordingRoutes _routes = new();

    public DriverEndpointsTests() => _routes.MapStandardDriverEndpoints(_driver);

    private RecordingRoutes.Route Route(string method, string pattern) =>
        _routes.Find(method, pattern) ?? throw new Xunit.Sdk.XunitException($"{method} {pattern} is not mapped.");

    private static readonly (string Method, string Pattern, string Name)[] Baseline =
    [
        ("GET", "/driver", "driver-experience"),
        ("GET", "/connections", "list-connections"),
        ("GET", "/connections/{connectionId}", "get-connection"),
        ("POST", "/connections", "create-connection"),
        ("PUT", "/connections/{connectionId}", "update-connection"),
        ("DELETE", "/connections/{connectionId}", "delete-connection"),
        ("POST", "/connections/{connectionId}/test", "test-connection"),
        ("GET", "/connections/{connectionId}/tags", "list-connection-tags"),
        ("POST", "/connections/{connectionId}/browse", "browse-connection"),
        ("POST", "/connections/{connectionId}/discover", "discover-tags"),
    ];

    // ---- what is mapped ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Every_driver_gets_the_ten_baseline_routes_by_the_names_the_dashboard_knows_them()
    {
        foreach (var (method, pattern, name) in Baseline)
            Assert.Equal(name, Route(method, pattern).Name);
    }

    [Fact]
    public void The_baseline_stays_under_the_driver_and_the_connections_and_maps_nothing_twice()
    {
        Assert.All(_routes.Routes, r => Assert.Matches("^/(driver|connections)(/|$)", r.Pattern));
        var keys = _routes.Routes.Select(r => $"{r.Method} {r.Pattern}").ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.Equal(_routes.Routes.Count, _routes.Routes.Select(r => r.Name).Distinct().Count());
    }

    [Fact]
    public void A_baseline_route_is_never_open_to_anyone_and_never_writes_tag_values()
    {
        Assert.All(_routes.Routes, r =>
        {
            Assert.Null(r.PublicLimits);
            Assert.False(r.WritesTagValues);
        });
    }

    [Fact]
    public void Each_route_has_a_summary_and_says_what_it_produces()
    {
        Assert.All(_routes.Routes, r =>
        {
            Assert.False(string.IsNullOrWhiteSpace(r.Summary), $"{r} has no summary");
            Assert.NotEmpty(r.Produced);
        });
        Assert.Equal([(200, "application/json")], Route("GET", "/driver").Produced);
        Assert.Equal([(200, "application/json"), (404, "application/problem+json")], Route("GET", "/connections/{connectionId}").Produced);
        Assert.Equal([(200, "application/json"), (404, "application/problem+json")], Route("PUT", "/connections/{connectionId}").Produced);
        Assert.Equal([(204, (string?)null)], Route("DELETE", "/connections/{connectionId}").Produced);
    }

    [Fact]
    public void Every_route_parameter_of_a_pattern_is_a_parameter_of_its_handler_by_the_same_name_which_is_how_the_gateway_binds_it()
    {
        foreach (var route in _routes.Routes)
        {
            var wanted = Regex.Matches(route.Pattern, @"\{(\w+)\}").Select(m => m.Groups[1].Value).ToList();
            var names = route.Handler.Method.GetParameters().Select(p => p.Name).ToList();

            foreach (var name in wanted)
                Assert.True(names.Contains(name), $"{route}: no handler parameter is named {name} (has {string.Join(", ", names)})");
        }
    }

    [Fact]
    public void The_other_parameters_of_a_handler_are_the_cancellation_token_or_the_body_of_the_request()
    {
        foreach (var route in _routes.Routes)
        {
            var others = route.Handler.Method.GetParameters().Where(p => !Regex.IsMatch(route.Pattern, $@"\{{{p.Name}\}}")).Select(p => p.ParameterType).ToList();

            Assert.All(others, type => Assert.Contains(type, new[] { typeof(CancellationToken), typeof(CreateDriverConnection), typeof(UpdateDriverConnection), typeof(DriverBrowseRequest), typeof(DriverDiscoverRequest) }));
            Assert.Equal(route.Method is "POST" or "PUT" && route.Pattern is "/connections" or "/connections/{connectionId}" or "/connections/{connectionId}/browse" or "/connections/{connectionId}/discover",
                others.Any(t => t != typeof(CancellationToken)));
        }
    }

    // ---- the answers --------------------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task The_driver_route_answers_the_descriptor_as_JSON_the_dashboard_builds_its_forms_from()
    {
        var (status, body) = await Http.CallAsync(Route("GET", "/driver"));

        Assert.Equal(200, status);
        Assert.Equal("Server", body.GetProperty("connectionLabel").GetString());
        Assert.Equal("Servers", body.GetProperty("connectionLabelPlural").GetString());
        Assert.Equal("host", body.GetProperty("connectionFields")[0].GetProperty("key").GetString());
        Assert.Equal("Text", body.GetProperty("connectionFields")[0].GetProperty("type").GetString());
        Assert.Equal(JsonValueKind.Array, body.GetProperty("bindingFields").ValueKind);
    }

    [Fact]
    public async Task The_connections_are_listed_from_the_driver_and_the_token_reaches_it()
    {
        using var source = new CancellationTokenSource();

        var (status, body) = await Http.CallAsync(Route("GET", "/connections"), source.Token);

        Assert.Equal(200, status);
        Assert.Equal(["c1", "c2"], body.EnumerateArray().Select(c => c.GetProperty("id").GetString()));
        Assert.Equal(("list", (string?)null, source.Token), Assert.Single(_driver.Calls));
    }

    [Fact]
    public async Task One_connection_is_answered_when_it_exists_and_a_404_with_a_message_when_it_does_not()
    {
        _driver.Connection = () => FakeDriver.Sample("c9", "Nine");
        var found = await Http.CallAsync(Route("GET", "/connections/{connectionId}"), "c9", CancellationToken.None);

        _driver.Connection = () => null;
        var missing = await Http.CallAsync(Route("GET", "/connections/{connectionId}"), "nope", CancellationToken.None);

        Assert.Equal(200, found.Status);
        Assert.Equal("Nine", found.Body.GetProperty("name").GetString());
        Assert.Equal("10.0.0.5", found.Body.GetProperty("configuration").GetProperty("host").GetString());
        Assert.Equal(404, missing.Status);
        Assert.Equal("Connection not found.", missing.Body.GetProperty("message").GetString());
        Assert.Equal(["c9", "nope"], _driver.Calls.Select(c => c.Id));
    }

    [Fact]
    public async Task A_connection_is_created_from_the_request_and_answered_with_what_the_driver_made()
    {
        var request = new CreateDriverConnection("Plant 2", true, JsonDocument.Parse("{\"host\":\"h\"}").RootElement.Clone());

        var (status, body) = await Http.CallAsync(Route("POST", "/connections"), request, CancellationToken.None);

        Assert.Equal(200, status);
        Assert.Equal("Plant 2", body.GetProperty("name").GetString());
        Assert.Equal("create", Assert.Single(_driver.Calls).Call);
    }

    [Fact]
    public async Task A_request_the_driver_says_can_never_work_is_a_400_with_its_sentence_when_creating()
    {
        _driver.Throws = () => new ArgumentException("The host must not have a port in it.");

        var (status, body) = await Http.CallAsync(Route("POST", "/connections"), new CreateDriverConnection("X", null, default), CancellationToken.None);

        Assert.Equal(400, status);
        Assert.Equal("The host must not have a port in it.", body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task A_failure_that_is_not_the_callers_mistake_is_not_hidden_when_creating_updating_or_discovering()
    {
        _driver.Throws = () => new InvalidOperationException("The driver is broken.");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Http.CallAsync(Route("POST", "/connections"), new CreateDriverConnection("X", null, default), CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Http.CallAsync(Route("PUT", "/connections/{connectionId}"), "c1", new UpdateDriverConnection("X", null, null), CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Http.CallAsync(Route("POST", "/connections/{connectionId}/discover"), "c1", new DriverDiscoverRequest(["a"]), CancellationToken.None));
    }

    [Fact]
    public async Task An_argument_exception_that_is_a_subclass_is_the_callers_mistake_too()
    {
        _driver.Throws = () => new ArgumentNullException("host", "The host is missing.");

        var (status, body) = await Http.CallAsync(Route("POST", "/connections"), new CreateDriverConnection("X", null, default), CancellationToken.None);

        Assert.Equal(400, status);
        Assert.Contains("The host is missing.", body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task An_update_answers_the_connection_a_404_when_there_is_none_and_a_400_when_the_driver_refuses_it()
    {
        _driver.Connection = () => FakeDriver.Sample("c1", "Renamed");
        var updated = await Http.CallAsync(Route("PUT", "/connections/{connectionId}"), "c1", new UpdateDriverConnection("Renamed", null, null), CancellationToken.None);

        _driver.Connection = () => null;
        var missing = await Http.CallAsync(Route("PUT", "/connections/{connectionId}"), "nope", new UpdateDriverConnection("X", null, null), CancellationToken.None);

        _driver.Throws = () => new ArgumentException("Not an address.");
        var refused = await Http.CallAsync(Route("PUT", "/connections/{connectionId}"), "c1", new UpdateDriverConnection(null, null, default(JsonElement)), CancellationToken.None);

        Assert.Equal((200, "Renamed"), (updated.Status, updated.Body.GetProperty("name").GetString()));
        Assert.Equal((404, "Connection not found."), (missing.Status, missing.Body.GetProperty("message").GetString()));
        Assert.Equal((400, "Not an address."), (refused.Status, refused.Body.GetProperty("message").GetString()));
    }

    [Fact]
    public async Task A_connection_the_driver_says_cannot_be_deleted_is_a_400_with_its_sentence()
    {
        _driver.Throws = () => new ArgumentException("Another module keeps this connection.");

        var (status, body) = await Http.CallAsync(Route("DELETE", "/connections/{connectionId}"), "c1", CancellationToken.None);

        Assert.Equal((400, "Another module keeps this connection."), (status, body.GetProperty("message").GetString()));
    }

    [Fact]
    public async Task Deleting_is_a_204_with_nothing_in_it_and_the_driver_is_asked_for_that_id()
    {
        var (status, body) = await Http.CallAsync(Route("DELETE", "/connections/{connectionId}"), "c1", CancellationToken.None);

        Assert.Equal(204, status);
        Assert.Equal(JsonValueKind.Undefined, body.ValueKind);
        Assert.Equal(("delete", "c1"), (_driver.Calls.Single().Call, _driver.Calls.Single().Id));
    }

    [Fact]
    public async Task Testing_a_connection_answers_the_drivers_result_as_it_is()
    {
        var (status, body) = await Http.CallAsync(Route("POST", "/connections/{connectionId}/test"), "c1", CancellationToken.None);

        Assert.Equal(200, status);
        Assert.True(body.GetProperty("success").GetBoolean());
        Assert.Equal("ok", body.GetProperty("status").GetString());
        Assert.Equal("reachable", body.GetProperty("message").GetString());
        Assert.Equal(12.5, body.GetProperty("latencyMs").GetDouble());
    }

    [Fact]
    public async Task The_tags_of_a_connection_are_listed_from_the_driver()
    {
        var (status, body) = await Http.CallAsync(Route("GET", "/connections/{connectionId}/tags"), "c1", CancellationToken.None);

        Assert.Equal(200, status);
        Assert.Equal("[P]A", body[0].GetProperty("path").GetString());
        Assert.Equal("tags", _driver.Calls.Single().Call);
    }

    [Fact]
    public async Task Browsing_gives_the_driver_the_request_and_answers_what_it_found()
    {
        var (status, body) = await Http.CallAsync(Route("POST", "/connections/{connectionId}/browse"), "c1", new DriverBrowseRequest("folder-1"), CancellationToken.None);

        Assert.Equal(200, status);
        Assert.Equal("ok", body.GetProperty("status").GetString());
        Assert.Equal("Node", body.GetProperty("items")[0].GetProperty("label").GetString());
        Assert.Equal(("browse", "folder-1"), (_driver.Calls.Single().Call, _driver.Calls.Single().Id));
    }

    [Fact]
    public async Task Discovering_answers_one_proposal_for_each_source_and_a_400_when_the_driver_refuses_the_request()
    {
        var ok = await Http.CallAsync(Route("POST", "/connections/{connectionId}/discover"), "c1", new DriverDiscoverRequest(["a", "b"]), CancellationToken.None);
        _driver.Throws = () => new ArgumentException("Choose a data type.");
        var refused = await Http.CallAsync(Route("POST", "/connections/{connectionId}/discover"), "c1", new DriverDiscoverRequest(["a"]), CancellationToken.None);

        Assert.Equal(200, ok.Status);
        Assert.Equal(["[P]a", "[P]b"], ok.Body.EnumerateArray().Select(p => p.GetProperty("suggestedPath").GetString()));
        Assert.Equal((400, "Choose a data type."), (refused.Status, refused.Body.GetProperty("message").GetString()));
    }

    [Fact]
    public async Task The_token_the_gateway_hands_a_handler_is_the_one_the_driver_gets_on_every_route()
    {
        using var source = new CancellationTokenSource();
        var token = source.Token;
        _driver.Connection = () => FakeDriver.Sample();

        await Http.CallAsync(Route("GET", "/connections"), token);
        await Http.CallAsync(Route("GET", "/connections/{connectionId}"), "c1", token);
        await Http.CallAsync(Route("POST", "/connections"), new CreateDriverConnection("X", null, default), token);
        await Http.CallAsync(Route("PUT", "/connections/{connectionId}"), "c1", new UpdateDriverConnection("X", null, null), token);
        await Http.CallAsync(Route("DELETE", "/connections/{connectionId}"), "c1", token);
        await Http.CallAsync(Route("POST", "/connections/{connectionId}/test"), "c1", token);
        await Http.CallAsync(Route("GET", "/connections/{connectionId}/tags"), "c1", token);
        await Http.CallAsync(Route("POST", "/connections/{connectionId}/browse"), "c1", new DriverBrowseRequest(), token);
        await Http.CallAsync(Route("POST", "/connections/{connectionId}/discover"), "c1", new DriverDiscoverRequest(["a"]), token);

        Assert.Equal(["list", "get", "create", "update", "delete", "test", "tags", "browse", "discover"], _driver.Calls.Select(c => c.Call));
        Assert.All(_driver.Calls, c => Assert.Equal(token, c.Token));
    }

    [Fact]
    public void Mapping_the_baseline_twice_on_one_builder_is_the_callers_to_avoid_and_each_builder_gets_its_own_ten()
    {
        var other = new RecordingRoutes();
        other.MapStandardDriverEndpoints(new FakeDriver());

        Assert.Equal(Baseline.Length, other.Routes.Count(r => Baseline.Any(b => b.Method == r.Method && b.Pattern == r.Pattern)));
        Assert.Equal(_routes.Routes.Count, other.Routes.Count);
    }
}
