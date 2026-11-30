using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using RestaurantManagement.Shared.Services.PostalCodes;
using Shouldly;
using static RestaurantManagement.Web.Tests.LocalizedResponses;
using Currency = RestaurantManagement.Modules.Organization.Entities.Currency;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// GET api/v1/postal-codes/{country}/{code} with IPostalCodeLookup (the ViaCEP client) substituted: the real service is
/// never called. Ana is the Owner of Cantina da Nonna (location Batel); Caio is a member of Cantina with nothing granted.
/// The lookup reads no organization data, so there is no cross-tenant case.
/// </summary>
public class PostalCodeLookupEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string Route = "/api/v1/postal-codes/BR/80010-000";

    private static readonly Guid AnaId = Guid.Parse("11111111-aaaa-4aaa-8aaa-00000000000a");
    private static readonly Guid CaioId = Guid.Parse("33333333-cccc-4ccc-8ccc-00000000000c");
    private static readonly Guid CantinaId = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");
    private static readonly Guid BatelId = Guid.Parse("44444444-dddd-4ddd-8ddd-000000000001");

    private static readonly PostalCodeAddressDto RuaXv = new()
    {
        PostalCode = "80010000",
        Street = "Rua XV de Novembro",
        District = "Centro",
        City = "Curitiba",
        State = "PR",
        Country = "BR"
    };

    private readonly PostgresDatabaseFixture _postgres;

    public PostalCodeLookupEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private static IPostalCodeLookup LookupAnswering(PostalCodeLookupResult result)
    {
        var lookup = Substitute.For<IPostalCodeLookup>();
        lookup.FindAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(result);
        return lookup;
    }

    private static PostalCodeLookupResult ResultFor(PostalCodeLookupStatus status) => status switch
    {
        PostalCodeLookupStatus.Invalid => PostalCodeLookupResult.Invalid(),
        PostalCodeLookupStatus.NotFound => PostalCodeLookupResult.NotFound(),
        PostalCodeLookupStatus.NotSupported => PostalCodeLookupResult.NotSupported(),
        PostalCodeLookupStatus.Unavailable => PostalCodeLookupResult.Unavailable(),
        _ => PostalCodeLookupResult.Found(RuaXv)
    };

    /// <summary>The app on a real PostgreSQL database with the lookup substituted and optional settings.</summary>
    private async Task<WebApplicationFactory<Program>> CreateAppAsync(IPostalCodeLookup lookup, Dictionary<string, string?>? settings = null)
    {
        var seeded = await TenantApiFactory.CreateAsync(_postgres);
        await seeded.SeedOrganizationAsync(CantinaId, "Cantina da Nonna", Currency.BRL);
        await seeded.SeedLocationAsync(CantinaId, BatelId, "Unidade Batel", "BATEL", "America/Sao_Paulo");
        await seeded.SeedUserAsync(AnaId, "ana@cantinadanonna.com.br", "Ana", TenantApiFactory.OwnerOf(CantinaId));
        await seeded.SeedUserAsync(CaioId, "caio@cantinadanonna.com.br", "Caio", TenantApiFactory.MemberOf(CantinaId));

        return seeded.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(settings ?? new Dictionary<string, string?>()));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPostalCodeLookup>();
                services.AddSingleton(lookup);
            });
        });
    }

    private static HttpClient SignedIn(WebApplicationFactory<Program> app, Guid userId, Guid? organizationId)
    {
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", TestAccessTokens.Create(app.Services, userId, organizationId));
        return client;
    }

    [Fact]
    [Trait("Rule", "OR96")]
    public async Task GetPostalCode_NoToken_Returns401AndLooksNothingUp()
    {
        // Arrange
        var lookup = LookupAnswering(PostalCodeLookupResult.Found(RuaXv));
        using var app = await CreateAppAsync(lookup);
        var client = app.CreateClient();

        // Act
        var response = await client.GetAsync(Route);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "the lookup is for signed-in people only, so the server is no open proxy");
        await lookup.DidNotReceiveWithAnyArgs().FindAsync(default!, default!, default);
    }

    [Fact]
    [Trait("Rule", "OR93")]
    public async Task GetPostalCode_TokenWithNoOrganization_Returns403OrganizationRequired()
    {
        // Arrange
        var lookup = LookupAnswering(PostalCodeLookupResult.Found(RuaXv));
        using var app = await CreateAppAsync(lookup);
        var client = SignedIn(app, AnaId, null);

        // Act
        var response = await client.GetAsync(Route);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "a pass with no organization selected may not look up a postal code");
        (await CodeAsync(response)).ShouldBe("organization.required");
        await lookup.DidNotReceiveWithAnyArgs().FindAsync(default!, default!, default);
    }

    [Fact]
    [Trait("Rule", "OR94")]
    public async Task GetPostalCode_MemberWithNothingGranted_Returns403AndLooksNothingUp()
    {
        // Arrange
        var lookup = LookupAnswering(PostalCodeLookupResult.Found(RuaXv));
        using var app = await CreateAppAsync(lookup);
        var client = SignedIn(app, CaioId, CantinaId);

        // Act
        var response = await client.GetAsync(Route);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "a member who has been given no access yet may not use the lookup");
        await lookup.DidNotReceiveWithAnyArgs().FindAsync(default!, default!, default);
    }

    [Theory]
    [InlineData(PostalCodeLookupStatus.Invalid, 400, "postal_code.invalid")]
    [InlineData(PostalCodeLookupStatus.NotFound, 404, "postal_code.not_found")]
    [InlineData(PostalCodeLookupStatus.NotSupported, 400, "postal_code.country_not_supported")]
    [InlineData(PostalCodeLookupStatus.Unavailable, 503, "postal_code.lookup_unavailable")]
    [Trait("Rule", "OR97")]
    public async Task GetPostalCode_LookupCannotAnswer_ReturnsTheStatusAndCodeOfThatCase(PostalCodeLookupStatus status, int httpStatus, string code)
    {
        // Arrange
        using var app = await CreateAppAsync(LookupAnswering(ResultFor(status)));
        var client = SignedIn(app, AnaId, CantinaId);

        // Act
        var response = await client.GetAsync(Route);

        // Assert
        ((int)response.StatusCode).ShouldBe(httpStatus, "each way a lookup fails has its own status; 503 tells the app to let the person type");
        (await CodeAsync(response)).ShouldBe(code, "the stable code names the case and is never translated");
    }

    [Theory]
    [InlineData(PostalCodeLookupStatus.Invalid, "postal_code.invalid")]
    [InlineData(PostalCodeLookupStatus.NotFound, "postal_code.not_found")]
    [InlineData(PostalCodeLookupStatus.NotSupported, "postal_code.country_not_supported")]
    [InlineData(PostalCodeLookupStatus.Unavailable, "postal_code.lookup_unavailable")]
    [Trait("Rule", "OR98")]
    public async Task GetPostalCode_LookupCannotAnswer_MessageIsTranslatedToPortugueseAndFrench(PostalCodeLookupStatus status, string code)
    {
        // Arrange
        using var app = await CreateAppAsync(LookupAnswering(ResultFor(status)));
        var client = SignedIn(app, AnaId, CantinaId);

        // Act
        var englishResponse = await client.SendAsync(Request("GET", Route, "en"));
        var english = await MessageAsync(englishResponse);
        var portuguese = await MessageAsync(await client.SendAsync(Request("GET", Route, "pt")));
        var french = await MessageAsync(await client.SendAsync(Request("GET", Route, "fr")));

        // Assert
        (await CodeAsync(englishResponse)).ShouldBe(code, "the messages below belong to this refusal, not to a server error");
        english.ShouldNotBeNullOrWhiteSpace("the refusal has an English message");
        english.ShouldNotContain("postal_code", customMessage: "the English message is real text, not the code or a missing-resource key");
        portuguese.ShouldNotBeNullOrWhiteSpace("the refusal has a Portuguese message");
        portuguese.ShouldNotBe(english, "the message is translated to Portuguese");
        french.ShouldNotBeNullOrWhiteSpace("the refusal has a French message");
        french.ShouldNotBe(english, "the message is translated to French");
    }

    [Fact]
    [Trait("Rule", "OR99")]
    public async Task GetPostalCode_OverTheLimitFromOneAddress_Returns429WithRetryAfterAndLooksNothingUp()
    {
        // Arrange
        var lookup = LookupAnswering(PostalCodeLookupResult.Found(RuaXv));
        using var app = await CreateAppAsync(lookup, new Dictionary<string, string?>
        {
            ["AuthRateLimit:PostalCodeLookup:PermitLimit"] = "2",
            ["AuthRateLimit:PostalCodeLookup:WindowSeconds"] = "60"
        });
        var client = SignedIn(app, AnaId, CantinaId);
        client.DefaultRequestHeaders.Add(TestRemoteIpStartupFilter.RemoteIpHeader, "203.0.113.20");
        await client.GetAsync(Route);
        await client.GetAsync(Route);

        // Act
        var response = await client.GetAsync(Route);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests, "the limit is 2 lookups per window and this is the third from the same address");
        response.Headers.RetryAfter.ShouldNotBeNull("a blocked person is told how long to wait");
        await lookup.Received(2).FindAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Rule", "OR101")]
    public async Task GetPostalCode_CepFound_Returns200WithTheAddress()
    {
        // Arrange
        using var app = await CreateAppAsync(LookupAnswering(PostalCodeLookupResult.Found(RuaXv)));
        var client = SignedIn(app, AnaId, CantinaId);

        // Act
        var response = await client.GetAsync(Route);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the Owner may look up a CEP during onboarding");
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        body["postalCode"]!.GetValue<string>().ShouldBe("80010-000", "the CEP is shown with its hyphen");
        body["street"]!.GetValue<string>().ShouldBe("Rua XV de Novembro");
        body["district"]!.GetValue<string>().ShouldBe("Centro");
        body["city"]!.GetValue<string>().ShouldBe("Curitiba");
        body["state"]!.GetValue<string>().ShouldBe("PR");
        body["country"]!.GetValue<string>().ShouldBe("BR");
    }
}
