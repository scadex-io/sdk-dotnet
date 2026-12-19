namespace Scadex.Sdk.AspNetCore.Modules;

/// <summary>
/// Optional HTTP surface for a SCADEx module. Core owns the route prefix,
/// authentication policy, availability checks, and endpoint diagnostics. A GET needs
/// the viewer role and any other method needs engineer, unless it declares
/// <see cref="IModuleEndpointConventionBuilder.WritesTagValues"/> or opens itself to anyone with
/// <see cref="IModuleEndpointConventionBuilder.Public"/>.
/// </summary>
public interface IScadexApiModule
{
    void MapEndpoints(IModuleEndpointRouteBuilder endpoints);
}

/// <summary>
/// Restricted endpoint collector. It intentionally does not expose ASP.NET's
/// raw route builder, so modules cannot escape their namespace or disable the
/// authorization policy applied by Core.
/// </summary>
public interface IModuleEndpointRouteBuilder
{
    IModuleEndpointConventionBuilder MapGet(string pattern, Delegate handler);
    IModuleEndpointConventionBuilder MapPost(string pattern, Delegate handler);
    IModuleEndpointConventionBuilder MapPut(string pattern, Delegate handler);
    IModuleEndpointConventionBuilder MapPatch(string pattern, Delegate handler);
    IModuleEndpointConventionBuilder MapDelete(string pattern, Delegate handler);
}

public interface IModuleEndpointConventionBuilder
{
    IModuleEndpointConventionBuilder WithName(string name);
    IModuleEndpointConventionBuilder WithSummary(string summary);
    IModuleEndpointConventionBuilder WithDescription(string description);
    IModuleEndpointConventionBuilder Produces(int statusCode, string? contentType = null);

    /// <summary>
    /// Marks a mutating endpoint as writing tag values rather than changing configuration,
    /// so operators may call it as well as engineers. It should go through
    /// <c>ITagRuntime.WriteAsync</c> with the caller as principal, so the write is audited.
    /// </summary>
    IModuleEndpointConventionBuilder WritesTagValues();

    /// <summary>
    /// Opens the endpoint to anyone who can reach the gateway: no sign-in is asked for, and the handler decides who the caller is (a module
    /// that has customers of its own keeps its own accounts and its own cookie). Core still holds the line for the module, with the limits
    /// in <paramref name="limits"/>: per client address and in total per minute (429 with Retry-After beyond them), a cap on the body (413),
    /// and, for a request that carries a cookie and changes something, the same Origin check every write to the gateway gets. A public
    /// endpoint is marked as such in the module's endpoint list, so the dashboard shows an administrator which doors are open.
    /// Not available together with <see cref="WritesTagValues"/>.
    /// </summary>
    IModuleEndpointConventionBuilder Public(PublicRoute limits);
}

/// <summary>
/// What Core holds a public endpoint to. The defaults suit a sign-in; a route that is called more often asks for more, within the ceilings.
/// </summary>
public sealed record PublicRoute(int RequestsPerMinutePerAddress = 30, int RequestsPerMinuteInTotal = 600, int MaxBodyBytes = 32 * 1024)
{
    /// <summary>The most any public route may ask for, so a module cannot open a flood gate.</summary>
    public const int MaxPerAddress = 600, MaxInTotal = 6_000, MaxBody = 1024 * 1024;

    /// <summary>Why these limits are not allowed, or null when they are.</summary>
    public string? Problem() =>
        RequestsPerMinutePerAddress is < 1 or > MaxPerAddress ? $"RequestsPerMinutePerAddress must be 1 to {MaxPerAddress}."
        : RequestsPerMinuteInTotal is < 1 or > MaxInTotal ? $"RequestsPerMinuteInTotal must be 1 to {MaxInTotal}."
        : RequestsPerMinuteInTotal < RequestsPerMinutePerAddress ? "RequestsPerMinuteInTotal cannot be below RequestsPerMinutePerAddress."
        : MaxBodyBytes is < 0 or > MaxBody ? $"MaxBodyBytes must be 0 to {MaxBody}."
        : null;
}
