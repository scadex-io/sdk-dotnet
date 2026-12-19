using Scadex.Sdk.AspNetCore.Modules;

namespace Scadex.Sdk.AspNetCore.Tests;

/// <summary>
/// An <see cref="IModuleEndpointRouteBuilder"/> that remembers what was mapped (method, pattern, handler and the conventions asked for), so a
/// module's routes can be listed and their handlers called without a gateway.
/// (The gateway's own collector also checks the patterns and applies the policy; its tests live in the gateway's repository.)
/// </summary>
internal sealed class RecordingRoutes : IModuleEndpointRouteBuilder
{
    public sealed class Route(string method, string pattern, Delegate handler)
    {
        public string Method { get; } = method;
        public string Pattern { get; } = pattern;
        public Delegate Handler { get; } = handler;
        public string? Name { get; set; }
        public string? Summary { get; set; }
        public List<(int Status, string? ContentType)> Produced { get; } = [];
        public PublicRoute? PublicLimits { get; set; }
        public bool WritesTagValues { get; set; }
        public override string ToString() => $"{Method} {Pattern}";
    }

    private readonly List<Route> _routes = [];

    public IReadOnlyList<Route> Routes => _routes;

    public Route? Find(string method, string pattern) => _routes.FirstOrDefault(r => r.Method == method && r.Pattern == pattern);

    public IModuleEndpointConventionBuilder MapGet(string pattern, Delegate handler) => Add("GET", pattern, handler);
    public IModuleEndpointConventionBuilder MapPost(string pattern, Delegate handler) => Add("POST", pattern, handler);
    public IModuleEndpointConventionBuilder MapPut(string pattern, Delegate handler) => Add("PUT", pattern, handler);
    public IModuleEndpointConventionBuilder MapPatch(string pattern, Delegate handler) => Add("PATCH", pattern, handler);
    public IModuleEndpointConventionBuilder MapDelete(string pattern, Delegate handler) => Add("DELETE", pattern, handler);

    private Convention Add(string method, string pattern, Delegate handler)
    {
        var route = new Route(method, pattern, handler);
        _routes.Add(route);
        return new Convention(route);
    }

    private sealed class Convention(Route route) : IModuleEndpointConventionBuilder
    {
        public IModuleEndpointConventionBuilder WithName(string name) { route.Name = name; return this; }
        public IModuleEndpointConventionBuilder WithSummary(string summary) { route.Summary = summary; return this; }
        public IModuleEndpointConventionBuilder WithDescription(string description) => this;
        public IModuleEndpointConventionBuilder Produces(int statusCode, string? contentType = null) { route.Produced.Add((statusCode, contentType)); return this; }
        public IModuleEndpointConventionBuilder WritesTagValues() { route.WritesTagValues = true; return this; }
        public IModuleEndpointConventionBuilder Public(PublicRoute limits) { route.PublicLimits = limits; return this; }
    }
}
