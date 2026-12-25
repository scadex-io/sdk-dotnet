using Scadex.Sdk.AspNetCore.Modules;

namespace Scadex.Sdk.AspNetCore.Tests;

/// <summary>What the gateway holds a public route to, and the ceilings that keep a module from opening a flood gate.</summary>
public sealed class PublicRouteTests
{
    [Fact]
    public void The_defaults_suit_a_sign_in_and_are_within_the_ceilings()
    {
        var limits = new PublicRoute();

        Assert.Equal((30, 600, 32 * 1024), (limits.RequestsPerMinutePerAddress, limits.RequestsPerMinuteInTotal, limits.MaxBodyBytes));
        Assert.Null(limits.Problem());
    }

    [Fact]
    public void The_ceilings_are_these_numbers()
    {
        Assert.Equal(600, PublicRoute.MaxPerAddress);
        Assert.Equal(6_000, PublicRoute.MaxInTotal);
        Assert.Equal(1024 * 1024, PublicRoute.MaxBody);
    }

    [Fact]
    public void The_ceilings_themselves_are_allowed()
    {
        Assert.Null(new PublicRoute(PublicRoute.MaxPerAddress, PublicRoute.MaxInTotal, PublicRoute.MaxBody).Problem());
        Assert.Null(new PublicRoute(1, 1, 0).Problem());
        Assert.Null(new PublicRoute(600, 600, 1).Problem());
    }

    [Theory]
    [InlineData(0, 600, 1024, "RequestsPerMinutePerAddress")]
    [InlineData(-1, 600, 1024, "RequestsPerMinutePerAddress")]
    [InlineData(601, 6000, 1024, "RequestsPerMinutePerAddress")]
    [InlineData(30, 0, 1024, "RequestsPerMinuteInTotal")]
    [InlineData(30, 6001, 1024, "RequestsPerMinuteInTotal")]
    [InlineData(30, 29, 1024, "RequestsPerMinuteInTotal")]
    [InlineData(30, 600, -1, "MaxBodyBytes")]
    [InlineData(30, 600, 1048577, "MaxBodyBytes")]
    public void A_limit_outside_what_is_allowed_is_named_in_the_problem(int perAddress, int inTotal, int body, string name)
    {
        var problem = new PublicRoute(perAddress, inTotal, body).Problem();

        Assert.NotNull(problem);
        Assert.Contains(name, problem);
    }

    [Fact]
    public void The_total_may_not_be_below_the_per_address_limit_even_when_each_is_in_range()
    {
        var problem = new PublicRoute(500, 400, 1024).Problem();

        Assert.Equal("RequestsPerMinuteInTotal cannot be below RequestsPerMinutePerAddress.", problem);
    }

    [Fact]
    public void The_limits_are_compared_as_values()
    {
        Assert.Equal(new PublicRoute(10, 100, 1000), new PublicRoute(10, 100, 1000));
        Assert.NotEqual(new PublicRoute(10, 100, 1000), new PublicRoute(10, 100, 1001));
    }
}

/// <summary>What contract 1.13 added to the route contract has a default, so a gateway or a test double from before it still compiles and says what it lacks.</summary>
public sealed class ShortAddressContractTests
{
    private sealed class OlderRoutes : IModuleEndpointRouteBuilder
    {
        private sealed class Convention : IModuleEndpointConventionBuilder
        {
            public IModuleEndpointConventionBuilder WithName(string name) => this;
            public IModuleEndpointConventionBuilder WithSummary(string summary) => this;
            public IModuleEndpointConventionBuilder WithDescription(string description) => this;
            public IModuleEndpointConventionBuilder Produces(int statusCode, string? contentType = null) => this;
            public IModuleEndpointConventionBuilder WritesTagValues() => this;
            public IModuleEndpointConventionBuilder Public(PublicRoute limits) => this;
        }

        public IModuleEndpointConventionBuilder MapGet(string pattern, Delegate handler) => new Convention();
        public IModuleEndpointConventionBuilder MapPost(string pattern, Delegate handler) => new Convention();
        public IModuleEndpointConventionBuilder MapPut(string pattern, Delegate handler) => new Convention();
        public IModuleEndpointConventionBuilder MapPatch(string pattern, Delegate handler) => new Convention();
        public IModuleEndpointConventionBuilder MapDelete(string pattern, Delegate handler) => new Convention();
    }

    [Fact]
    public void A_route_builder_from_before_1_13_says_that_it_has_neither()
    {
        IModuleEndpointRouteBuilder routes = new OlderRoutes();
        Assert.Throws<NotSupportedException>(() => routes.MapAny("/x", () => 1));
        Assert.Throws<NotSupportedException>(() => routes.MapGet("/x", () => 1).AtAddress("/x"));
    }
}
