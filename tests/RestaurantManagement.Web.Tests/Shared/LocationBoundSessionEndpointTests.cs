using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using RestaurantManagement.Shared.Auth;
using Shouldly;
using Currency = RestaurantManagement.Modules.Organization.Entities.Currency;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// A pass bound to one location (a tablet session) through the real pipeline. Cantina da Nonna has
/// Batel and Mercado Municipal; Trattoria do Sol has Centro. Bia is a Waiter with Menus Read at both
/// Cantina locations; Ana is the Owner of Cantina da Nonna. Both passes below are bound to Batel.
/// </summary>
public class LocationBoundSessionEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string Batel = "44444444-dddd-4ddd-8ddd-000000000001";
    private const string MercadoMunicipal = "44444444-dddd-4ddd-8ddd-000000000002";
    private const string TrattoriaCentro = "44444444-dddd-4ddd-8ddd-000000000003";

    private static readonly Guid AnaId = Guid.Parse("11111111-aaaa-4aaa-8aaa-00000000000a");
    private static readonly Guid BiaId = Guid.Parse("22222222-bbbb-4bbb-8bbb-00000000000b");
    private static readonly Guid CantinaId = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");
    private static readonly Guid TrattoriaId = Guid.Parse("b2b2b2b2-0000-4000-8000-000000000002");

    private readonly PostgresDatabaseFixture _postgres;

    public LocationBoundSessionEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private async Task<TenantApiFactory> CreateFactoryAsync()
    {
        var factory = await TenantApiFactory.CreateAsync(_postgres);
        await factory.SeedOrganizationAsync(CantinaId, "Cantina da Nonna", Currency.BRL);
        await factory.SeedOrganizationAsync(TrattoriaId, "Trattoria do Sol", Currency.BRL);
        await factory.SeedLocationAsync(CantinaId, Guid.Parse(Batel), "Unidade Batel", "BATEL", "America/Sao_Paulo");
        await factory.SeedLocationAsync(CantinaId, Guid.Parse(MercadoMunicipal), "Unidade Mercado Municipal", "MERCADO", "America/Sao_Paulo");
        await factory.SeedLocationAsync(TrattoriaId, Guid.Parse(TrattoriaCentro), "Unidade Centro", "CENTRO", "America/Sao_Paulo");
        await factory.SeedUserAsync(AnaId, "ana@cantinadanonna.com.br", "Ana", TenantApiFactory.OwnerOf(CantinaId));
        await factory.SeedUserAsync(BiaId, "bia@cantinadanonna.com.br", "Bia", TenantApiFactory.MemberOf(CantinaId));
        foreach (var location in new[] { Batel, MercadoMunicipal })
            await factory.GrantAsync(BiaId, CantinaId, Guid.Parse(location), (AccessModule.Menus, AccessLevel.Read));
        return factory;
    }

    private static HttpClient BoundClient(TenantApiFactory factory, Guid userId, string locationClaim, string? locationHeader = null)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", TestAccessTokens.CreateBoundToLocation(factory.Services, userId, CantinaId, locationClaim));
        if (locationHeader is not null)
            client.DefaultRequestHeaders.Add(TenantApiFactory.LocationHeader, locationHeader);
        return client;
    }

    [Fact]
    [Trait("Rule", "SH168")]
    public async Task GetMenusByLocation_PassBoundToBatelAsksMercadoMunicipal_ReturnsForbidden()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var bound = BoundClient(factory, BiaId, Batel);
        var unbound = factory.ClientFor(BiaId, CantinaId);

        // Act
        var response = await bound.GetAsync($"/api/v1/menus/location/{MercadoMunicipal}");
        var sameMemberUnbound = await unbound.GetAsync($"/api/v1/menus/location/{MercadoMunicipal}");

        // Assert
        sameMemberUnbound.StatusCode.ShouldBe(HttpStatusCode.OK, "the same member reads Mercado Municipal with a normal pass");
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "a pass bound to Batel gets nothing at another location");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Batel)]
    [Trait("Rule", "SH169")]
    public async Task GetMenusByLocation_PassBoundToBatelWithNoHeaderOrTheSameHeader_ReturnsOk(string? header)
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = BoundClient(factory, BiaId, Batel, header);

        // Act
        var response = await client.GetAsync($"/api/v1/menus/location/{Batel}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "a bound pass reads its own location, with or without the location header");
    }

    [Fact]
    [Trait("Rule", "SH170")]
    public async Task GetMenusByLocation_PassBoundToBatelSendsAnotherLocationHeader_ReturnsForbiddenWithLocationCode()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = BoundClient(factory, BiaId, Batel, MercadoMunicipal);

        // Act
        var response = await client.GetAsync($"/api/v1/menus/location/{Batel}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "a bound pass may not select another location through the header");
        (await LocalizedResponses.CodeAsync(response)).ShouldBe("location.access_denied", "the refusal is the existing location access denied code");
    }

    [Fact]
    [Trait("Rule", "SH171")]
    public async Task GetMenus_PassBoundToBatelAndMemberHoldsLevelsAtTwoLocations_ReturnsForbidden()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var bound = BoundClient(factory, BiaId, Batel);
        var unbound = factory.ClientFor(BiaId, CantinaId);

        // Act
        var response = await bound.GetAsync("/api/v1/menus");
        var sameMemberUnbound = await unbound.GetAsync("/api/v1/menus");

        // Assert
        sameMemberUnbound.StatusCode.ShouldBe(HttpStatusCode.OK, "the same member lists every menu with a normal pass");
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "listing menus of every location is refused on a pass bound to one of two locations");
    }

    [Fact]
    [Trait("Rule", "SH172")]
    public async Task EditOrganization_OwnerWithPassBoundToBatel_ReturnsForbidden()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = BoundClient(factory, AnaId, Batel);
        var body = new { name = "Cantina da Nonna", description = "Cozinha italiana de família", serviceChargeRate = 10m, discountApprovalLimit = 5m, businessDayCutoff = "04:00", version = 1 };

        // Act
        var response = await client.PutAsJsonAsync("/api/v1/organizations/edit", body);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "a bound pass never counts as the Owner: editing the organization needs a password session");
    }

    [Fact]
    [Trait("Rule", "SH173")]
    public async Task GetMenusByLocation_PassBoundToBatelAsksAnotherOrganizationsLocation_ReturnsNotFound()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = BoundClient(factory, BiaId, Batel);

        // Act
        var response = await client.GetAsync($"/api/v1/menus/location/{TrattoriaCentro}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound, "another organization's location does not exist for a bound pass either");
    }

    [Fact]
    [Trait("Rule", "SH174")]
    public async Task GetMenusByLocation_PassBoundToBatelSendsAnotherOrganizationsLocationHeader_ReturnsForbiddenAndNothingOfIt()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = BoundClient(factory, BiaId, Batel, TrattoriaCentro);

        // Act
        var response = await client.GetAsync($"/api/v1/menus/location/{Batel}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "a bound pass of one organization may not select another organization's location");
        (await LocalizedResponses.CodeAsync(response)).ShouldBe("location.access_denied", "it gets the same code as any refused location, so nothing says the other location exists");
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("Centro", Case.Insensitive, "nothing of the other organization is returned");
    }

    [Theory]
    [InlineData("batel")]
    [InlineData("")]
    [Trait("Rule", "SH175")]
    public async Task GetMenus_OwnerWithLocationClaimThatIsNotAnId_IsRejectedAsUnauthorized(string locationClaim)
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = BoundClient(factory, AnaId, locationClaim);

        // Act
        var response = await client.GetAsync("/api/v1/menus");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "a malformed location claim never widens a pass: the token is rejected with 401, not read as no claim");
    }

    [Theory]
    [InlineData(TrattoriaCentro)]
    [InlineData("44444444-dddd-4ddd-8ddd-0000000000ff")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [Trait("Rule", "SH176")]
    public async Task GetMenusByLocation_PassBoundToAnotherOrganizationsOrUnknownLocation_ReturnsForbiddenAndNoData(string locationClaim)
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        await factory.SeedMenuAsync(CantinaId, Guid.Parse("55555555-eeee-4eee-8eee-000000000001"), "Cardápio do Almoço");
        var client = BoundClient(factory, BiaId, locationClaim);

        // Act
        var response = await client.GetAsync($"/api/v1/menus/location/{Batel}");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "a pass bound to a location the member holds nothing at (another organization's or unknown) has no access anywhere");
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("Almoço", Case.Insensitive, "no menu data is returned to such a pass");
    }
}
