using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Organization.Data;
using RestaurantManagement.Modules.Organization.Entities;
using RestaurantManagement.Shared;
using Shouldly;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// Location and organization endpoints on a real PostgreSQL database: the organization comes only from
/// the sign-in token (Rule 3) and another organization's location answers 404 (Rule 5).
/// Ana is Owner of both Cantina da Nonna and Trattoria do Sol, and is signed in to Cantina.
/// </summary>
public class OrganizationTenantEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string Cantina = "a1a1a1a1-0000-4000-8000-000000000001";

    private static readonly Guid AnaId = Guid.Parse("11111111-aaaa-4aaa-8aaa-00000000000a");
    private static readonly Guid CantinaId = Guid.Parse(Cantina);
    private static readonly Guid TrattoriaId = Guid.Parse("b2b2b2b2-0000-4000-8000-000000000002");
    private static readonly Guid CantinaBatelId = Guid.Parse("44444444-dddd-4ddd-8ddd-000000000001");
    private static readonly Guid TrattoriaCentroId = Guid.Parse("44444444-dddd-4ddd-8ddd-000000000003");

    // Also carries the organization settings, so the same body passes validation on PUT api/v1/organizations/edit.
    private static readonly object LocationBody = new
    {
        id = Guid.Parse("01933b2e-7c10-7a55-9d3e-5b1f0c2a4e88"),
        organizationId = TrattoriaId,
        name = "Unidade Mercado Municipal",
        address = "Av. Sete de Setembro, 1865",
        city = "Curitiba",
        state = "PR",
        postalCode = "80060-070",
        country = "Brasil",
        phoneNumber = "+55 41 3000-3000",
        status = "Closed",
        timeZone = "America/Sao_Paulo",
        code = "MERCADO",
        version = 1u,
        serviceChargeRate = 10m,
        discountApprovalLimit = 5m,
        businessDayCutoff = "04:00"
    };

    private static object OrganizationBodyAt(uint version) => new
    {
        organizationId = TrattoriaId,
        name = "Cantina da Nonna Batel",
        description = "Cozinha italiana de família",
        serviceChargeRate = 10m,
        discountApprovalLimit = 5m,
        businessDayCutoff = "04:00",
        version
    };

    private readonly PostgresDatabaseFixture _postgres;

    public OrganizationTenantEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private sealed record Row(Guid Id, Guid OrganizationId);

    private sealed record ErrorBody(string Title);

    private async Task<TenantApiFactory> CreateFactoryWithTwoOrganizationsAsync()
    {
        var factory = await TenantApiFactory.CreateAsync(_postgres);
        await factory.SeedUserAsync(AnaId, "ana@cantinadanonna.com.br", "Ana",
            TenantApiFactory.OwnerOf(CantinaId),
            TenantApiFactory.OwnerOf(TrattoriaId));
        await factory.SeedOrganizationAsync(CantinaId, "Cantina da Nonna", Currency.BRL);
        await factory.SeedOrganizationAsync(TrattoriaId, "Trattoria do Sol", Currency.BRL);
        await factory.SeedLocationAsync(CantinaId, CantinaBatelId, "Unidade Batel", "BATEL", "America/Sao_Paulo");
        await factory.SeedLocationAsync(TrattoriaId, TrattoriaCentroId, "Unidade Centro", "CENTRO", "America/Sao_Paulo");
        return factory;
    }

    /// <summary>Every request carries a JSON body; endpoints that take no body ignore it. A delete carries `?version=1`: the version is only checked after the location is found.</summary>
    private static HttpRequestMessage Request(string method, string url, object body)
        => new(new HttpMethod(method), method == "DELETE" ? url + "?version=1" : url) { Content = JsonContent.Create(body) };

    // Scenario 18
    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    [Trait("Rule", "OR14")]
    public async Task LocationById_LocationOfAnotherOrganization_ReturnsNotFoundAndLeavesItUnchanged(string method)
    {
        // Arrange
        await using var factory = await CreateFactoryWithTwoOrganizationsAsync();
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await client.SendAsync(Request(method, $"/api/v1/locations/{TrattoriaCentroId}", LocationBody));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound, "another organization's location is answered as not found, as if it did not exist");
        var stored = await factory.InOrganizationAsync<OrganizationDbContext, Location?>(TrattoriaId,
            db => db.Locations.SingleOrDefaultAsync(l => l.Id == TrattoriaCentroId));
        stored.ShouldNotBeNull("the other organization's location still exists");
        stored.Name.ShouldBe("Unidade Centro", "the other organization's location keeps its name");
        stored.Status.ShouldBe(LocationStatus.Active, "the other organization's location stays open");
    }

    // Scenario 22
    [Fact]
    [Trait("Rule", "OR15")]
    public async Task GetLocations_LocationsInTwoOrganizations_ReturnsOnlyTokenOrganizationsLocations()
    {
        // Arrange
        await using var factory = await CreateFactoryWithTwoOrganizationsAsync();
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await client.GetAsync("/api/v1/locations");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "a signed-in user may list locations");
        var locations = await response.Content.ReadFromJsonAsync<List<Row>>();
        locations!.Select(l => l.Id).ShouldBe(new[] { CantinaBatelId }, ignoreOrder: false, customMessage: "the list holds only the token organization's locations");
    }

    // Scenario 23
    [Fact]
    [Trait("Rule", "OR16")]
    public async Task CreateLocation_BodyNamesAnotherOrganization_StoresLocationInTokenOrganization()
    {
        // Arrange
        await using var factory = await CreateFactoryWithTwoOrganizationsAsync();
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/locations", LocationBody);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "a location may be created even when the body names another organization");
        (await response.Content.ReadFromJsonAsync<Row>())!.OrganizationId.ShouldBe(CantinaId, "the location is created in the token organization, never the one named in the body");
    }

    // Scenario 24
    [Fact]
    [Trait("Rule", "OR16")]
    public async Task EditOrganization_SignedInToCantina_EditsCantinaAndLeavesTrattoriaUnchanged()
    {
        // Arrange
        await using var factory = await CreateFactoryWithTwoOrganizationsAsync();
        var client = factory.ClientFor(AnaId, CantinaId);
        var version = await client.ReadVersionAsync("/api/v1/organizations", CantinaId);

        // Act
        var response = await client.PutAsJsonAsync("/api/v1/organizations/edit", OrganizationBodyAt(version));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "an Owner may edit the organization they are signed in to");
        var names = await factory.InOrganizationAsync<OrganizationDbContext, Dictionary<Guid, string>>(CantinaId,
            db => db.Organizations.ToDictionaryAsync(o => o.Id, o => o.Name));
        names[CantinaId].ShouldBe("Cantina da Nonna Batel", "the organization signed in to is the one edited");
        names[TrattoriaId].ShouldBe("Trattoria do Sol", "the user's other organization is left unchanged");
    }

    // Scenario 25
    [Theory]
    [InlineData("GET", "/api/v1/locations/" + Cantina)]
    [InlineData("POST", "/api/v1/locations/" + Cantina)]
    [InlineData("PUT", "/api/v1/organizations/edit/" + Cantina)]
    [Trait("Rule", "OR18")]
    public async Task OldOrganizationInUrlRoute_Called_IsNotRouted(string method, string url)
    {
        // Arrange
        await using var factory = await CreateFactoryWithTwoOrganizationsAsync();
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await client.SendAsync(Request(method, url, LocationBody));

        // Assert
        ((int)response.StatusCode).ShouldBeOneOf(404, 405);
    }

    // Scenario 26
    [Theory]
    [InlineData("GET", "/api/v1/locations")]
    [InlineData("POST", "/api/v1/locations")]
    [InlineData("PUT", "/api/v1/organizations/edit")]
    [InlineData("POST", "/api/v1/organizations/onboarding/complete")]
    [Trait("Rule", "OR104")]
    [Trait("Rule", "OR12")]
    public async Task OrganizationEndpoints_NoOrganizationInToken_ReturnsForbiddenOrganizationRequired(string method, string url)
    {
        // Arrange
        await using var factory = await CreateFactoryWithTwoOrganizationsAsync();
        var client = factory.ClientFor(AnaId, organizationId: null);

        // Act
        var response = await client.SendAsync(Request(method, url, LocationBody));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "a token with no organization chosen is refused");
        (await response.Content.ReadFromJsonAsync<ErrorBody>())!.Title.ShouldBe(factory.Message("OrganizationRequired"), "the refusal says an organization is required");
    }

    [Fact]
    [Trait("Rule", "OR46")]
    public async Task EditLocation_LocationOfAnotherOrganization_AnswersTheSameStatusTitleAndCodeAsAMissingOne()
    {
        // Arrange
        await using var factory = await CreateFactoryWithTwoOrganizationsAsync();
        var client = factory.ClientFor(AnaId, CantinaId);
        var missingLocationId = Guid.Parse("44444444-dddd-4ddd-8ddd-0000000000ff");

        // Act
        var otherOrganization = await client.SendAsync(Request("PUT", $"/api/v1/locations/{TrattoriaCentroId}", LocationBody));
        var missing = await client.SendAsync(Request("PUT", $"/api/v1/locations/{missingLocationId}", LocationBody));

        // Assert
        otherOrganization.StatusCode.ShouldBe(HttpStatusCode.NotFound, "another organization's location is answered as not found");
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound, "a missing location is not found too");
        (await LocalizedResponses.CodeAsync(otherOrganization)).ShouldBe("location.not_found", "the code names the location");
        (await LocalizedResponses.CodeAsync(missing)).ShouldBe("location.not_found", "another organization's location has the same code as a missing one, so nobody can tell it exists");
        (await LocalizedResponses.MessageAsync(otherOrganization)).ShouldBe(await LocalizedResponses.MessageAsync(missing), "the title is the same too");
    }
}
