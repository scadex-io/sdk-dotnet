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

    /// <summary>
    /// One handler for every method, HEAD, OPTIONS and any custom one included: for a module that has a table of routes of its own behind one
    /// pattern (<c>/call/{**path}</c>) and answers what it doesn't know itself. The route must be <see cref="IModuleEndpointConventionBuilder.Public"/>:
    /// without a method there is no telling whether a call reads or changes something, which is what the sign-in policies go by.
    /// Added in contract 1.13.
    /// </summary>
    IModuleEndpointConventionBuilder MapAny(string pattern, Delegate handler) =>
        throw new NotSupportedException("This gateway doesn't offer modules a route for every method.");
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

    /// <summary>
    /// Serves the endpoint at the short address the module asked for as well (<c>address</c> in module.json, granted as
    /// <see cref="Scadex.Sdk.Modules.IModuleContext.Address"/>), at <paramref name="pattern"/> below it. Without a granted address it answers only at
    /// its usual one, <c>/api/v1/modules/&lt;id&gt;/...</c>. Only for a <see cref="Public"/> endpoint.
    /// <para>
    /// What answers there is the module's, on the dashboard's own origin, so Core sees to it at both addresses that it can never act as the dashboard: a signed-in
    /// browser is nobody there (its session is not looked at; an API key in the Authorization header still says who calls), an answer can set
    /// no cookie and none of the headers that speak for the whole origin, and it is always sent with <c>nosniff</c> and a policy that lets a
    /// page be shown but run nothing.
    /// </para>
    /// Added in contract 1.13.
    /// </summary>
    IModuleEndpointConventionBuilder AtAddress(string pattern) =>
        throw new NotSupportedException("This gateway doesn't give modules an address of their own.");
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
