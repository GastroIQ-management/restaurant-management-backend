using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Organization.Data;
using RestaurantManagement.Modules.Organization.Entities;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Services.Idempotency;
using Shouldly;
using static RestaurantManagement.Web.Tests.LocalizedResponses;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// Creating and editing a location with no phone number and no code, on a real PostgreSQL database,
/// including what a device that created one offline sees after sync. Ana owns Cantina da Nonna
/// (location Batel); Bia is a member with Locations Manage at Batel (not the Owner).
/// </summary>
[Collection(ChangesFeedCollection.Name)]
public class LocationOptionalFieldsEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string Route = "/api/v1/locations";

    private static readonly Guid AnaId = Guid.Parse("11111111-aaaa-4aaa-8aaa-00000000000a");
    private static readonly Guid BiaId = Guid.Parse("22222222-bbbb-4bbb-8bbb-00000000000b");
    private static readonly Guid CantinaId = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");
    private static readonly Guid BatelId = Guid.Parse("44444444-dddd-4ddd-8ddd-000000000001");
    private static readonly Guid RetriedLocationId = Guid.Parse("01933b2e-7c10-7a55-9d3e-5b1f0c2a4e77");
    private static readonly Guid Key = Guid.Parse("01933b2e-7c10-7a55-9d3e-5b1f0c2a4e11");

    private sealed record LocationRow(Guid Id, string Code, string? PhoneNumber);

    private readonly PostgresDatabaseFixture _postgres;

    public LocationOptionalFieldsEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private async Task<TenantApiFactory> CreateFactoryAsync()
    {
        var factory = await TenantApiFactory.CreateAsync(_postgres);
        await factory.SeedOrganizationAsync(CantinaId, "Cantina da Nonna", Currency.BRL);
        await factory.SeedLocationAsync(CantinaId, BatelId, "Unidade Batel", "BATEL", "America/Sao_Paulo");
        await factory.SeedUserAsync(AnaId, "ana@cantinadanonna.com.br", "Ana", TenantApiFactory.OwnerOf(CantinaId));
        await factory.SeedUserAsync(BiaId, "bia@cantinadanonna.com.br", "Bia", TenantApiFactory.MemberOf(CantinaId));
        await factory.GrantAsync(BiaId, CantinaId, BatelId, (AccessModule.Locations, AccessLevel.Manage));
        return factory;
    }

    /// <summary>A location body with neither phoneNumber nor code, as the onboarding step sends it.</summary>
    private static JsonObject BareBody(Guid id, string name = "Unidade Moema") => new()
    {
        ["id"] = id,
        ["name"] = name,
        ["address"] = "Rua Augusta, 1200",
        ["city"] = "São Paulo",
        ["state"] = "SP",
        ["postalCode"] = "01304-001",
        ["country"] = "Brasil",
        ["timeZone"] = "America/Sao_Paulo"
    };

    private static async Task<JsonNode> BodyOfAsync(HttpResponseMessage response)
        => JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

    private static Task<int> CountLocationsAsync(TenantApiFactory factory)
        => factory.InOrganizationAsync<OrganizationDbContext, int>(CantinaId, db => db.Locations.CountAsync());

    [Fact]
    [Trait("Rule", "OR84")]
    public async Task CreateLocation_NonOwnerWithLocationsManageSendsNoCode_ReturnsForbiddenAndStoresNothing()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(BiaId, CantinaId);

        // Act
        var response = await client.PostAsJsonAsync(Route, BareBody(Guid.NewGuid()));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "only the Owner creates locations, also when no code is sent");
        (await CountLocationsAsync(factory)).ShouldBe(1, "a refused create generates and stores nothing");
    }

    [Fact]
    [Trait("Rule", "OR27")]
    public async Task CreateLocation_NoPhoneNumberAndNoCode_ReturnsOkWithNullPhoneAndNextLocCode()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var first = await client.PostAsJsonAsync(Route, BareBody(Guid.NewGuid(), "Unidade Moema"));
        var second = await client.PostAsJsonAsync(Route, BareBody(Guid.NewGuid(), "Unidade Itaim"));

        // Assert
        first.StatusCode.ShouldBe(HttpStatusCode.OK, "a location needs neither a phone number nor a code");
        var firstBody = await BodyOfAsync(first);
        firstBody["phoneNumber"].ShouldBeNull("no phone number sent means none stored");
        firstBody["code"]!.GetValue<string>().ShouldBe("LOC1", "the first generated code is LOC1");
        (await BodyOfAsync(second))["code"]!.GetValue<string>().ShouldBe("LOC2", "the next generated code is LOC2");
    }

    [Fact]
    [Trait("Rule", "OR28")]
    public async Task CreateLocation_SeveralCreatesWithoutCodeAtOnce_AllSucceedWithDistinctCodes()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var clients = Enumerable.Range(1, 5).Select(_ => factory.ClientFor(AnaId, CantinaId)).ToList();

        // Act
        var responses = await Task.WhenAll(clients.Select((client, i) =>
            client.PostAsJsonAsync(Route, BareBody(Guid.NewGuid(), $"Unidade Moema {i + 1}"))));

        // Assert
        responses.Select(r => r.StatusCode).ShouldAllBe(s => s == HttpStatusCode.OK, "creates without a code at once never fail: a lost race on the code is generated again");
        var codes = await factory.InOrganizationAsync<OrganizationDbContext, List<string>>(CantinaId,
            db => db.Locations.Where(l => l.Name.StartsWith("Unidade Moema")).Select(l => l.Code).ToListAsync());
        codes.Distinct().Count().ShouldBe(5, "each concurrent create gets its own code");
    }

    [Fact]
    [Trait("Rule", "OR74")]
    public async Task CreateLocation_NoCodeSameKeyTwice_StoresOneLocationAndBothAnswersCarryTheSameCode()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);
        HttpRequestMessage Post()
        {
            var request = new HttpRequestMessage(HttpMethod.Post, Route) { Content = new StringContent(BareBody(RetriedLocationId).ToJsonString(), Encoding.UTF8, "application/json") };
            request.Headers.Add(IdempotencyKeyFilter.HeaderName, Key.ToString());
            return request;
        }
        var first = await client.SendAsync(Post());

        // Act
        var second = await client.SendAsync(Post());

        // Assert
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await BodyOfAsync(first))["code"]!.GetValue<string>().ShouldBe("LOC1");
        (await second.Content.ReadAsStringAsync()).ShouldBe(await first.Content.ReadAsStringAsync(), "the replay carries the same generated code");
        (await factory.InOrganizationAsync<OrganizationDbContext, int>(CantinaId, db => db.Locations.CountAsync(l => l.Id == RetriedLocationId)))
            .ShouldBe(1, "the location was created once");
    }

    [Fact]
    [Trait("Rule", "OR59")]
    public async Task CreateLocation_RetriedWithTheSameIdAndNoCode_ReturnsIdConflictAndUsesUpNoSecondCode()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);
        (await client.PostAsJsonAsync(Route, BareBody(RetriedLocationId))).StatusCode.ShouldBe(HttpStatusCode.OK, "the first attempt is stored");

        // Act
        var retry = await client.PostAsJsonAsync(Route, BareBody(RetriedLocationId));
        var next = await client.PostAsJsonAsync(Route, BareBody(Guid.NewGuid(), "Unidade Itaim"));

        // Assert
        retry.StatusCode.ShouldBe(HttpStatusCode.Conflict, "the retry is a reused ID (409), never a code error");
        (await CodeAsync(retry)).ShouldBe("id.already_used", "the refusal carries the reused-ID code");
        (await BodyOfAsync(next))["code"]!.GetValue<string>().ShouldBe("LOC2", "the retry used up no code, so the next location gets LOC2");
    }

    [Fact]
    [Trait("Rule", "OR85")]
    public async Task EditLocation_OnlyDropsThePhoneNumber_ReturnsNewVersionAndNullPhone()
    {
        // Arrange: Batel is seeded with a phone number
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);
        var version = await client.ReadVersionAsync(Route, BatelId);
        var body = BareBody(BatelId, "Unidade Batel");
        body.Remove("id");
        body["city"] = "Curitiba";
        body["state"] = "PR";
        body["postalCode"] = "80020-310";
        body["address"] = "Rua XV de Novembro, 300";
        body["code"] = "BATEL";
        body["version"] = version;

        // Act
        var response = await client.PutAsJsonAsync($"{Route}/{BatelId}", body);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "an edit without a phone number is accepted");
        var edited = await BodyOfAsync(response);
        edited["phoneNumber"].ShouldBeNull("an edit without a phone number clears it");
        edited["version"]!.GetValue<uint>().ShouldBeGreaterThan(version, "dropping the phone number is a change, so the location gets a new version");
    }

    [Fact]
    [Trait("Rule", "OR79")]
    public async Task GetLocationChanges_LocationCreatedWithoutCode_ReturnsGeneratedCodeAndNullPhone()
    {
        // Arrange: a device created the location offline, without a code
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);
        var cursor = (await client.ReadChangesAsync<LocationRow>($"{Route}/changes")).Cursor;
        var created = await client.PostAsJsonAsync(Route, BareBody(RetriedLocationId));
        created.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Act
        var feed = await client.ReadChangesAsync<LocationRow>($"{Route}/changes", cursor);

        // Assert
        var row = feed.Changed.ShouldHaveSingleItem("only the new location changed since the last read");
        row.Id.ShouldBe(RetriedLocationId);
        row.Code.ShouldBe("LOC1", "the device learns the generated code through the feed");
        row.PhoneNumber.ShouldBeNull("the feed carries no phone number for a location without one");
    }
}
