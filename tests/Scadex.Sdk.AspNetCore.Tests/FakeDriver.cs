using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Scadex.Sdk.Drivers;
using Scadex.Sdk.Modules;

namespace Scadex.Sdk.AspNetCore.Tests;

/// <summary>A driver module that remembers how it was called and answers from what a test gave it.</summary>
internal sealed class FakeDriver : IScadexDriverModule
{
    public ModuleManifest Manifest { get; } = new("io.example.fake", "Fake", ScadexModuleKind.Driver, "A driver for tests", ["connections"], "fake");

    public DriverExperienceDescriptor Driver { get; set; } = new("Server", "Servers", [new DriverConfigurationField("host", "Host", DriverConfigurationFieldType.Text, Required: true)]);

    public List<(string Call, string? Id, CancellationToken Token)> Calls { get; } = [];

    public Func<DriverConnection?> Connection { get; set; } = () => null;
    public Func<Exception?> Throws { get; set; } = () => null;

    private static JsonElement Binding => JsonDocument.Parse("{\"address\":1}").RootElement.Clone();

    public static DriverConnection Sample(string id = "c1", string name = "Plant") =>
        new(id, name, true, JsonDocument.Parse("{\"host\":\"10.0.0.5\"}").RootElement.Clone(), DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);

    private T Record<T>(string call, string? id, CancellationToken token, Func<T> answer)
    {
        Calls.Add((call, id, token));
        if (Throws() is { } error) throw error;
        return answer();
    }

    public ValueTask StartAsync(IModuleContext context, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    public ValueTask StopAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    public ValueTask<IReadOnlyList<DriverConnection>> ListConnectionsAsync(CancellationToken cancellationToken) =>
        ValueTask.FromResult(Record<IReadOnlyList<DriverConnection>>("list", null, cancellationToken, () => [Sample("c1"), Sample("c2", "Other")]));

    public ValueTask<DriverConnection?> GetConnectionAsync(string connectionId, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Record("get", connectionId, cancellationToken, Connection));

    public ValueTask<DriverConnection> CreateConnectionAsync(CreateDriverConnection request, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Record("create", request.Name, cancellationToken, () => Sample("new", request.Name)));

    public ValueTask<DriverConnection?> UpdateConnectionAsync(string connectionId, UpdateDriverConnection request, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Record("update", connectionId, cancellationToken, Connection));

    public ValueTask DeleteConnectionAsync(string connectionId, CancellationToken cancellationToken)
    {
        Record<object?>("delete", connectionId, cancellationToken, () => null);
        return ValueTask.CompletedTask;
    }

    public ValueTask<DriverConnectionTestResult> TestConnectionAsync(string connectionId, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Record("test", connectionId, cancellationToken, () => new DriverConnectionTestResult(true, "ok", "reachable", 12.5)));

    public ValueTask<IReadOnlyList<DriverLinkedTag>> ListLinkedTagsAsync(string connectionId, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Record<IReadOnlyList<DriverLinkedTag>>("tags", connectionId, cancellationToken, () => [new DriverLinkedTag("t1", "[P]A", "A", true, Binding)]));

    public ValueTask<DriverBrowseResult> BrowseAsync(string connectionId, DriverBrowseRequest request, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Record("browse", request.ParentId, cancellationToken, () => new DriverBrowseResult("ok", [new DriverBrowseItem("n1", "Node", "folder", true, null, Binding)])));

    public ValueTask<IReadOnlyList<DriverTagProposal>> DiscoverAsync(string connectionId, DriverDiscoverRequest request, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Record<IReadOnlyList<DriverTagProposal>>("discover", string.Join(",", request.SourceIds), cancellationToken,
            () => [.. request.SourceIds.Select(id => new DriverTagProposal(id, $"[P]{id}", "native", 6, Binding))]));
}

/// <summary>What the gateway does around a handler: services for writing a result, and an answer kept in memory.</summary>
internal static class Http
{
    private static readonly IServiceProvider Services = new ServiceCollection().AddLogging().AddOptions().BuildServiceProvider();

    /// <summary>Calls a mapped handler the way the gateway would once it has bound the request: with these arguments, in the order the handler takes them.</summary>
    public static async Task<(int Status, JsonElement Body)> CallAsync(RecordingRoutes.Route route, params object?[] arguments)
    {
        var returned = route.Handler.DynamicInvoke(arguments);
        var result = returned switch
        {
            Task<IResult> task => await task,
            IResult direct => direct,
            _ => throw new InvalidOperationException($"{route} returned {returned?.GetType().Name ?? "null"}."),
        };

        var context = new DefaultHttpContext { RequestServices = Services };
        context.Response.Body = new MemoryStream();
        await result.ExecuteAsync(context);
        context.Response.Body.Position = 0;
        var text = await new StreamReader(context.Response.Body).ReadToEndAsync();
        return (context.Response.StatusCode, text.Length > 0 ? JsonDocument.Parse(text).RootElement.Clone() : default);
    }
}
