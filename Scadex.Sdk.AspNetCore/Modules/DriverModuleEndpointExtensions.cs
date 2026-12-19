using Microsoft.AspNetCore.Http;
using Scadex.Sdk.Drivers;

namespace Scadex.Sdk.AspNetCore.Modules;

/// <summary>
/// Maps the guaranteed baseline API for any driver module. Core invokes this
/// automatically, so third-party drivers receive the same route shape as the
/// built-in drivers without taking a dependency on Core.
/// </summary>
public static class DriverModuleEndpointExtensions
{
    public static void MapStandardDriverEndpoints(
        this IModuleEndpointRouteBuilder endpoints,
        IScadexDriverModule driver)
    {
        endpoints.MapGet("/driver", () => Results.Ok(driver.Driver))
            .WithName("driver-experience")
            .WithSummary("Get the driver experience descriptor")
            .Produces(200, "application/json");

        endpoints.MapGet("/connections", async (CancellationToken ct) =>
                Results.Ok(await driver.ListConnectionsAsync(ct)))
            .WithName("list-connections")
            .WithSummary("List driver connections")
            .Produces(200, "application/json");

        endpoints.MapGet("/connections/{connectionId}", async (string connectionId, CancellationToken ct) =>
            {
                var connection = await driver.GetConnectionAsync(connectionId, ct);
                return connection is null
                    ? Results.NotFound(new { message = "Connection not found." })
                    : Results.Ok(connection);
            })
            .WithName("get-connection")
            .WithSummary("Get a driver connection")
            .Produces(200, "application/json")
            .Produces(404, "application/problem+json");

        endpoints.MapPost("/connections", async (CreateDriverConnection request, CancellationToken ct) =>
                await Refusing(async () => Results.Ok(await driver.CreateConnectionAsync(request, ct))))
            .WithName("create-connection")
            .WithSummary("Create a driver connection")
            .Produces(200, "application/json");

        endpoints.MapPut("/connections/{connectionId}", async (string connectionId, UpdateDriverConnection request, CancellationToken ct) =>
                await Refusing(async () =>
                {
                    var connection = await driver.UpdateConnectionAsync(connectionId, request, ct);
                    return connection is null
                        ? Results.NotFound(new { message = "Connection not found." })
                        : Results.Ok(connection);
                }))
            .WithName("update-connection")
            .WithSummary("Update a driver connection")
            .Produces(200, "application/json")
            .Produces(404, "application/problem+json");

        endpoints.MapDelete("/connections/{connectionId}", async (string connectionId, CancellationToken ct) =>
                await Refusing(async () =>
                {
                    await driver.DeleteConnectionAsync(connectionId, ct);
                    return Results.NoContent();
                }))
            .WithName("delete-connection")
            .WithSummary("Delete a driver connection")
            .Produces(204);

        endpoints.MapPost("/connections/{connectionId}/test", async (string connectionId, CancellationToken ct) =>
                Results.Ok(await driver.TestConnectionAsync(connectionId, ct)))
            .WithName("test-connection")
            .WithSummary("Test a driver connection")
            .Produces(200, "application/json");

        endpoints.MapGet("/connections/{connectionId}/tags", async (string connectionId, CancellationToken ct) =>
                Results.Ok(await driver.ListLinkedTagsAsync(connectionId, ct)))
            .WithName("list-connection-tags")
            .WithSummary("List canonical tags linked to a driver connection")
            .Produces(200, "application/json");

        endpoints.MapPost("/connections/{connectionId}/browse", async (
                string connectionId,
                DriverBrowseRequest request,
                CancellationToken ct) => Results.Ok(await driver.BrowseAsync(connectionId, request, ct)))
            .WithName("browse-connection")
            .WithSummary("Browse a driver connection")
            .Produces(200, "application/json");

        endpoints.MapPost("/connections/{connectionId}/discover", async (
                string connectionId,
                DriverDiscoverRequest request,
                CancellationToken ct) => await Refusing(async () => Results.Ok(await driver.DiscoverAsync(connectionId, request, ct))))
            .WithName("discover-tags")
            .WithSummary("Build neutral tag proposals from driver source identifiers")
            .Produces(200, "application/json");
    }

    /// <summary>
    /// A driver says a request can never work (a host with a port in it, an address it can't read) by throwing
    /// <see cref="ArgumentException"/> with a sentence for the person who made it. That is the caller's mistake to correct, so it
    /// answers 400 with the sentence rather than a bare 500.
    /// </summary>
    private static async Task<IResult> Refusing(Func<Task<IResult>> action)
    {
        try
        {
            return await action();
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { message = ex.Message });
        }
    }
}
