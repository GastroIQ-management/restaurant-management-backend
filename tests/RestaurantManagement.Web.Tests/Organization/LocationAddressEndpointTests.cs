using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Organization.Data;
using RestaurantManagement.Modules.Organization.Entities;
using RestaurantManagement.Shared.Auth;
using Shouldly;
using static RestaurantManagement.Web.Tests.LocalizedResponses;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// Street number, address line 2, district, CNPJ (Brazilian company tax ID) and legal name on locations, on a real
/// PostgreSQL database. Ana owns Cantina da Nonna (Batel, in Curitiba) and Trattoria do Sol (Centro); Caio is a member of
/// Cantina with Locations Read only at Batel.
/// </summary>
public class LocationAddressEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string Route = "/api/v1/locations";

    private static readonly Guid AnaId = Guid.Parse("11111111-aaaa-4aaa-8aaa-00000000000a");
    private static readonly Guid CaioId = Guid.Parse("33333333-cccc-4ccc-8ccc-00000000000c");
    private static readonly Guid CantinaId = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");
    private static readonly Guid TrattoriaId = Guid.Parse("b2b2b2b2-0000-4000-8000-000000000002");
    private static readonly Guid BatelId = Guid.Parse("44444444-dddd-4ddd-8ddd-000000000001");
    private static readonly Guid CentroId = Guid.Parse("44444444-dddd-4ddd-8ddd-000000000003");

    private readonly PostgresDatabaseFixture _postgres;

    public LocationAddressEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private async Task<TenantApiFactory> CreateFactoryAsync()
    {
        var factory = await TenantApiFactory.CreateAsync(_postgres);
        await factory.SeedOrganizationAsync(CantinaId, "Cantina da Nonna", Currency.BRL);
        await factory.SeedOrganizationAsync(TrattoriaId, "Trattoria do Sol", Currency.BRL);
        await factory.SeedLocationAsync(CantinaId, BatelId, "Unidade Batel", "BATEL", "America/Sao_Paulo");
        await factory.SeedLocationAsync(TrattoriaId, CentroId, "Unidade Centro", "CENTRO", "America/Sao_Paulo");
        await factory.SeedUserAsync(AnaId, "ana@cantinadanonna.com.br", "Ana", TenantApiFactory.OwnerOf(CantinaId), TenantApiFactory.OwnerOf(TrattoriaId));
        await factory.SeedUserAsync(CaioId, "caio@cantinadanonna.com.br", "Caio", TenantApiFactory.MemberOf(CantinaId));
        await factory.GrantAsync(CaioId, CantinaId, BatelId, (AccessModule.Locations, AccessLevel.Read));
        return factory;
    }

    private static JsonObject CreateBody(Guid id, string name = "Unidade Água Verde") => new()
    {
        ["id"] = id,
        ["name"] = name,
        ["address"] = "Av. República Argentina",
        ["city"] = "Curitiba",
        ["state"] = "PR",
        ["postalCode"] = "80240-210",
        ["country"] = "Brasil",
        ["timeZone"] = "America/Sao_Paulo"
    };

    /// <summary>The body of an edit that leaves Batel as seeded; the caller adds the fields under test.</summary>
    private static JsonObject BatelEditBody(uint version) => new()
    {
        ["name"] = "Unidade Batel",
        ["address"] = "Rua XV de Novembro, 300",
        ["city"] = "Curitiba",
        ["state"] = "PR",
        ["postalCode"] = "80020-310",
        ["country"] = "Brasil",
        ["phoneNumber"] = "+55 41 3000-2000",
        ["timeZone"] = "America/Sao_Paulo",
        ["code"] = "BATEL",
        ["version"] = version
    };

    private static async Task<JsonNode> BodyOfAsync(HttpResponseMessage response)
        => JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

    private static string? Text(JsonNode body, string field) => body[field]?.GetValue<string>();

    private static Task<Location> StoredAsync(TenantApiFactory factory, Guid organizationId, Guid locationId)
        => factory.InOrganizationAsync<OrganizationDbContext, Location>(organizationId, db => db.Locations.SingleAsync(l => l.Id == locationId));

    [Theory]
    [InlineData("Curitiba", "PR", "80240-210", "Brasil", "America/Sao_Paulo", "1578", "Sala 12", "Água Verde")]
    [InlineData("Toronto", "ON", "M5V 2T6", "Canada", "America/Toronto", "290", "Suite 4", "Entertainment District")]
    [Trait("Rule", "OR86")]
    public async Task CreateLocation_AddressDetailsSent_ReturnsListsAndStoresThem(string city, string state, string postalCode, string country, string timeZone, string streetNumber, string addressLine2, string district)
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);
        var id = Guid.NewGuid();
        var body = CreateBody(id);
        body["city"] = city;
        body["state"] = state;
        body["postalCode"] = postalCode;
        body["country"] = country;
        body["timeZone"] = timeZone;
        body["streetNumber"] = streetNumber;
        body["addressLine2"] = addressLine2;
        body["district"] = district;

        // Act
        var response = await client.PostAsJsonAsync(Route, body);
        var list = await BodyOfAsync(await client.GetAsync(Route));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "a location may carry the address details, in Brazil and Canada");
        var created = await BodyOfAsync(response);
        Text(created, "streetNumber").ShouldBe(streetNumber, "the create answer carries the street number");
        Text(created, "addressLine2").ShouldBe(addressLine2, "the create answer carries address line 2");
        Text(created, "district").ShouldBe(district, "the create answer carries the district");
        var listed = list.AsArray().Single(l => l!["id"]!.GetValue<Guid>() == id)!;
        Text(listed, "district").ShouldBe(district, "the location list carries the district");
        (await StoredAsync(factory, CantinaId, id)).District.ShouldBe(district, "the district is stored");
    }

    [Fact]
    [Trait("Rule", "OR86")]
    public async Task CreateLocation_NoNewFieldsSent_ReturnsNullForEachOfThem()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await client.PostAsJsonAsync(Route, CreateBody(Guid.NewGuid()));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "none of the new fields is required");
        var created = await BodyOfAsync(response);
        new[] { "streetNumber", "addressLine2", "district", "cnpj", "legalName" }
            .Select(field => Text(created, field)).ShouldAllBe(v => v == null, "a field that was not sent comes back empty");
    }

    [Fact]
    [Trait("Rule", "OR88")]
    public async Task CreateLocation_CnpjWithMaskAndLegalName_StoresAndReturnsFourteenDigits()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);
        var id = Guid.NewGuid();
        var body = CreateBody(id);
        body["cnpj"] = "11.222.333/0001-81";
        body["legalName"] = "Cantina da Nonna Ltda";

        // Act
        var response = await client.PostAsJsonAsync(Route, body);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "a CNPJ with a valid check digit is accepted with its mask");
        var created = await BodyOfAsync(response);
        Text(created, "cnpj").ShouldBe("11222333000181", "the CNPJ is returned as 14 digits");
        Text(created, "legalName").ShouldBe("Cantina da Nonna Ltda");
        var stored = await StoredAsync(factory, CantinaId, id);
        stored.Cnpj.ShouldBe("11222333000181", "the CNPJ is stored as 14 digits");
        stored.LegalName.ShouldBe("Cantina da Nonna Ltda", "the legal name is stored");
    }

    [Fact]
    [Trait("Rule", "OR88")]
    public async Task CreateLocation_SameCnpjOnTwoLocations_BothAreAccepted()
    {
        // Arrange: branches may share one CNPJ
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);
        var first = CreateBody(Guid.NewGuid(), "Unidade Água Verde");
        first["cnpj"] = "11222333000181";
        var second = CreateBody(Guid.NewGuid(), "Unidade Portão");
        second["cnpj"] = "11.222.333/0001-81";

        // Act
        var firstResponse = await client.PostAsJsonAsync(Route, first);
        var secondResponse = await client.PostAsJsonAsync(Route, second);

        // Assert
        firstResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        secondResponse.StatusCode.ShouldBe(HttpStatusCode.OK, "a CNPJ is not unique: another location of the organization may use it");
    }

    [Theory]
    [InlineData("11.222.333/0001-82")]
    [InlineData("1122233300018")]
    [InlineData("11111111111111")]
    [InlineData("11.222.333/0001-8A")]
    [Trait("Rule", "OR89")]
    public async Task CreateLocation_InvalidCnpj_ReturnsBadRequestOnCnpjAndStoresNothing(string cnpj)
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);
        var body = CreateBody(Guid.NewGuid());
        body["cnpj"] = cnpj;

        // Act
        var response = await client.PostAsJsonAsync(Route, body);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, "a CNPJ with a wrong length, letters, equal digits or a bad check digit is refused");
        (await response.ReadErrorFieldsAsync()).ShouldBe(new List<string> { "cnpj" }, "the answer names the cnpj field");
        (await factory.InOrganizationAsync<OrganizationDbContext, int>(CantinaId, db => db.Locations.CountAsync()))
            .ShouldBe(1, "a refused create stores nothing");
    }

    [Theory]
    [InlineData("en", "Cnpj must be a valid CNPJ.")]
    [InlineData("pt", "O campo Cnpj deve ser um CNPJ válido.")]
    [InlineData("fr", "Le champ Cnpj doit être un CNPJ valide.")]
    [Trait("Rule", "OR89")]
    public async Task CreateLocation_InvalidCnpj_ReturnsTheMessageInTheLanguageAsked(string culture, string expected)
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);
        var body = CreateBody(Guid.NewGuid());
        body["cnpj"] = "11.222.333/0001-82";

        // Act
        var response = await client.SendAsync(Request("POST", Route, culture, body));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, "Cnpj")).ShouldContain(expected, customMessage: "the CNPJ error is in English, Portuguese or French as asked");
    }

    [Theory]
    [InlineData("district", 101, "District", "O campo District deve ter no máximo 100 caracteres.")]
    [InlineData("legalName", 151, "LegalName", "O campo LegalName deve ter no máximo 150 caracteres.")]
    [Trait("Rule", "OR87")]
    public async Task CreateLocation_DistrictOrLegalNameOverItsLimit_ReturnsTranslatedLimitErrorAndStoresNothing(string field, int length, string errorField, string expected)
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);
        var body = CreateBody(Guid.NewGuid());
        body[field] = new string('B', length);

        // Act
        var response = await client.SendAsync(Request("POST", Route, "pt", body));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, "a value over its limit is refused");
        (await FieldErrorsAsync(response, errorField)).ShouldContain(expected, "the limit error is translated");
        (await factory.InOrganizationAsync<OrganizationDbContext, int>(CantinaId, db => db.Locations.CountAsync()))
            .ShouldBe(1, "a refused create stores nothing");
    }

    [Fact]
    [Trait("Rule", "OR90")]
    public async Task EditLocation_LocationOfAnotherOrganizationWithNewFields_ReturnsNotFoundAndKeepsItsData()
    {
        // Arrange: Ana owns both organizations, but the token says Cantina
        await using var factory = await CreateFactoryAsync();
        var realVersion = await factory.ClientFor(AnaId, TrattoriaId).ReadVersionAsync(Route, CentroId);
        var body = BatelEditBody(realVersion);
        body["streetNumber"] = "1";
        body["addressLine2"] = "Sala 1";
        body["district"] = "Invasão";
        body["cnpj"] = "11.222.333/0001-81";
        body["legalName"] = "Invasores Ltda";

        // Act
        var response = await factory.ClientFor(AnaId, CantinaId).PutAsJsonAsync($"{Route}/{CentroId}", body);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound, "another organization's location is not found, also when the edit carries the new fields");
        var stored = await StoredAsync(factory, TrattoriaId, CentroId);
        new[] { stored.StreetNumber, stored.AddressLine2, stored.District, stored.Cnpj, stored.LegalName }
            .ShouldAllBe(v => v == null, "the other organization's location keeps its data");
        stored.Name.ShouldBe("Unidade Centro");
    }

    [Fact]
    [Trait("Rule", "OR91")]
    public async Task EditLocation_MemberWithLocationsReadOnly_ReturnsForbiddenAndKeepsTheFieldsUnchanged()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var version = await factory.ClientFor(AnaId, CantinaId).ReadVersionAsync(Route, BatelId);
        var body = BatelEditBody(version);
        body["district"] = "Batel";
        body["cnpj"] = "11222333000181";
        body["legalName"] = "Cantina da Nonna Ltda";

        // Act
        var response = await factory.ClientFor(CaioId, CantinaId).PutAsJsonAsync($"{Route}/{BatelId}", body);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "Locations Read does not allow editing a location");
        var stored = await StoredAsync(factory, CantinaId, BatelId);
        new[] { stored.District, stored.Cnpj, stored.LegalName }
            .ShouldAllBe(v => v == null, "a refused edit leaves the new fields unchanged");
    }
}
