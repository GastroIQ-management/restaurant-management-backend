using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Organization.Data;
using RestaurantManagement.Shared.Auth;
using Shouldly;
using Currency = RestaurantManagement.Modules.Organization.Entities.Currency;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// The new location fields for a device that works offline: versions, conflicts and the "changes since" feed. Ana owns
/// Cantina da Nonna, which has Batel in Curitiba.
/// </summary>
[Collection(ChangesFeedCollection.Name)]
public class LocationAddressSyncEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string Route = "/api/v1/locations";

    private static readonly Guid AnaId = Guid.Parse("11111111-aaaa-4aaa-8aaa-00000000000a");
    private static readonly Guid CantinaId = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");
    private static readonly Guid BatelId = Guid.Parse("44444444-dddd-4ddd-8ddd-000000000001");
    private static readonly string BatelUrl = $"{Route}/{BatelId}";

    private sealed record LocationRow(Guid Id, string? StreetNumber, string? AddressLine2, string? District, string? Cnpj, string? LegalName);

    private readonly PostgresDatabaseFixture _postgres;

    public LocationAddressSyncEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private async Task<TenantApiFactory> CreateFactoryAsync()
    {
        var factory = await TenantApiFactory.CreateAsync(_postgres);
        await factory.SeedOrganizationAsync(CantinaId, "Cantina da Nonna", Currency.BRL);
        await factory.SeedLocationAsync(CantinaId, BatelId, "Unidade Batel", "BATEL", "America/Sao_Paulo");
        await factory.SeedUserAsync(AnaId, "ana@cantinadanonna.com.br", "Ana", TenantApiFactory.OwnerOf(CantinaId));
        return factory;
    }

    /// <summary>An edit that leaves Batel as seeded, plus one changed field.</summary>
    private static JsonObject EditBody(uint version, string? field = null, string? value = null)
    {
        var body = new JsonObject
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
        if (field is not null)
            body[field] = value;
        return body;
    }

    private static async Task<JsonNode> BodyOfAsync(HttpResponseMessage response)
        => JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

    [Theory]
    [InlineData("district", "Batel", "district")]
    [InlineData("cnpj", "11.222.333/0001-81", "cnpj")]
    [Trait("Rule", "OR92")]
    public async Task EditLocation_OnlyDistrictOrCnpjChanges_ReturnsNewVersionAndTheNewValue(string field, string sent, string returnedField)
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);
        var version = await client.ReadVersionAsync(Route, BatelId);

        // Act
        var response = await client.PutAsJsonAsync(BatelUrl, EditBody(version, field, sent));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var edited = await BodyOfAsync(response);
        edited[returnedField].ShouldNotBeNull("the edit answer carries the changed field");
        edited["version"]!.GetValue<uint>().ShouldNotBe(version, "changing only that field gives the location a new version");
        (await client.ReadVersionAsync(Route, BatelId)).ShouldBe(edited["version"]!.GetValue<uint>(), "the version returned is the stored one");
    }

    [Fact]
    [Trait("Rule", "OR92")]
    public async Task EditLocation_StaleVersionAfterAddressChange_ReturnsConflictCarryingTheNewFields()
    {
        // Arrange: a first device saves the district and CNPJ; a second one still holds the old version
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);
        var staleVersion = await client.ReadVersionAsync(Route, BatelId);
        var first = EditBody(staleVersion, "district", "Batel");
        first["cnpj"] = "11222333000181";
        first["legalName"] = "Cantina da Nonna Ltda";
        first["streetNumber"] = "300";
        first["addressLine2"] = "Sala 2";
        (await client.PutAsJsonAsync(BatelUrl, first)).EnsureSuccessStatusCode();

        // Act
        var response = await client.PutAsJsonAsync(BatelUrl, EditBody(staleVersion, "district", "Centro Cívico"));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict, "an edit with an old version is refused");
        var current = (await BodyOfAsync(response))["current"]!;
        current["district"]?.GetValue<string>().ShouldBe("Batel", "the conflict body carries the district as stored now");
        current["cnpj"]?.GetValue<string>().ShouldBe("11222333000181", "the conflict body carries the CNPJ as stored now");
        current["legalName"]?.GetValue<string>().ShouldBe("Cantina da Nonna Ltda", "the conflict body carries the legal name");
        current["streetNumber"]?.GetValue<string>().ShouldBe("300", "the conflict body carries the street number");
        current["addressLine2"]?.GetValue<string>().ShouldBe("Sala 2", "the conflict body carries address line 2");
        var stored = await factory.InOrganizationAsync<OrganizationDbContext, string?>(CantinaId, async db => (await db.Locations.SingleAsync(l => l.Id == BatelId)).District);
        stored.ShouldBe("Batel", "the stale edit changed nothing");
    }

    [Fact]
    [Trait("Rule", "OR92")]
    public async Task GetLocationChanges_AddressAndFiscalFieldsEdited_FeedReturnsAllFiveFields()
    {
        // Arrange: a device read the feed, then Batel got its address details and fiscal data
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);
        var cursor = (await client.ReadChangesAsync<LocationRow>($"{Route}/changes")).Cursor;
        var version = await client.ReadVersionAsync(Route, BatelId);
        var body = EditBody(version, "district", "Batel");
        body["streetNumber"] = "300";
        body["addressLine2"] = "Sala 2";
        body["cnpj"] = "45.723.174/0001-10";
        body["legalName"] = "Cantina da Nonna Ltda";
        (await client.PutAsJsonAsync(BatelUrl, body)).EnsureSuccessStatusCode();

        // Act
        var feed = await client.ReadChangesAsync<LocationRow>($"{Route}/changes", cursor);

        // Assert
        var row = feed.Changed.ShouldHaveSingleItem("only Batel changed since the last read");
        row.Id.ShouldBe(BatelId);
        row.StreetNumber.ShouldBe("300", "the feed carries the street number");
        row.AddressLine2.ShouldBe("Sala 2", "the feed carries address line 2");
        row.District.ShouldBe("Batel", "the feed carries the district");
        row.Cnpj.ShouldBe("45723174000110", "the feed carries the CNPJ as 14 digits");
        row.LegalName.ShouldBe("Cantina da Nonna Ltda", "the feed carries the legal name");
    }
}
