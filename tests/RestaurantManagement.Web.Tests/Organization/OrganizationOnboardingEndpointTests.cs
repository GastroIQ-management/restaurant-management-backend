using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Data.AuditLog;
using RestaurantManagement.Shared.Services.AuditLog;
using Shouldly;
using Currency = RestaurantManagement.Modules.Organization.Entities.Currency;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// The Owner finishes onboarding through POST api/v1/organizations/onboarding/complete, on a real PostgreSQL
/// database. Ana owns Cantina da Nonna (BRL) and Maple Leaf Bistro (CAD); Joao is an Admin of Cantina with
/// Locations Manage at every location (Batel is the only one).
/// </summary>
public class OrganizationOnboardingEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string CompleteUrl = "/api/v1/organizations/onboarding/complete";
    private const string ListUrl = "/api/v1/organizations";
    private const string EditUrl = "/api/v1/organizations/edit";
    private const string Property = "onboardingCompletedAt";

    private static readonly Guid AnaId = Guid.Parse("11111111-aaaa-4aaa-8aaa-00000000000a");
    private static readonly Guid JoaoId = Guid.Parse("22222222-bbbb-4bbb-8bbb-00000000000b");
    private static readonly Guid RitaId = Guid.Parse("88888888-1111-4111-8111-00000000000a");
    private static readonly Guid CantinaId = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");
    private static readonly Guid MapleId = Guid.Parse("b2b2b2b2-0000-4000-8000-000000000002");
    private static readonly Guid BatelId = Guid.Parse("44444444-dddd-4ddd-8ddd-000000000001");

    private readonly PostgresDatabaseFixture _postgres;

    public OrganizationOnboardingEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private async Task<TenantApiFactory> CreateFactoryAsync()
    {
        var factory = await TenantApiFactory.CreateAsync(_postgres);
        await factory.SeedOrganizationAsync(CantinaId, "Cantina da Nonna", Currency.BRL);
        await factory.SeedOrganizationAsync(MapleId, "Maple Leaf Bistro", Currency.CAD);
        await factory.SeedLocationAsync(CantinaId, BatelId, "Unidade Batel", "BATEL", "America/Sao_Paulo");
        await factory.SeedUserAsync(AnaId, "ana@cantinadanonna.com.br", "Ana", TenantApiFactory.OwnerOf(CantinaId), TenantApiFactory.OwnerOf(MapleId));
        await factory.SeedUserAsync(JoaoId, "joao@cantinadanonna.com.br", "Joao", TenantApiFactory.MemberOf(CantinaId));
        await factory.SeedUserAsync(RitaId, "rita@cantinadanonna.com.br", "Rita");
        await factory.GrantAsync(JoaoId, CantinaId, BatelId, (AccessModule.Locations, AccessLevel.Manage));
        return factory;
    }

    private static async Task<JsonElement> ListedAsync(HttpClient client, Guid organizationId)
        => (await client.GetFromJsonAsync<JsonElement>(ListUrl)).EnumerateArray().Single(e => e.GetProperty("id").GetGuid() == organizationId);

    private static Task<int> CountCompletionEntriesAsync(TenantApiFactory factory, Guid organizationId)
        => factory.InOrganizationAsync<AuditLogDbContext, int>(organizationId,
            db => db.AuditLogEntries.CountAsync(e => e.Action == AuditActions.OrganizationOnboardingCompleted));

    // Scenario 6
    [Fact]
    [Trait("Rule", "OR102")]
    public async Task CompleteOnboarding_OwnerFirstTime_Returns200WithServerTimeAndOneAuditEntry()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await client.PostAsync(CompleteUrl, null);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the Owner may finish onboarding");
        var returned = await response.ReadBodyAsync();
        returned.GetProperty("id").GetGuid().ShouldBe(CantinaId);
        returned.GetProperty(Property).GetDateTime().ShouldBe(DateTime.UtcNow, TimeSpan.FromMinutes(5), "the answer carries the server time of the completion");
        (await ListedAsync(client, CantinaId)).GetProperty(Property).GetDateTime().ShouldBe(returned.GetProperty(Property).GetDateTime(), "the organization list shows the stored completion time");
        (await CountCompletionEntriesAsync(factory, CantinaId)).ShouldBe(1, "the first completion writes one audit entry");
    }

    // Scenario 7
    [Fact]
    [Trait("Rule", "OR103")]
    public async Task CompleteOnboarding_CalledTwice_Returns200WithTheFirstTimeAndOneAuditEntry()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);
        var first = await (await client.PostAsync(CompleteUrl, null)).ReadBodyAsync();

        // Act
        var second = await client.PostAsync(CompleteUrl, null);

        // Assert
        second.StatusCode.ShouldBe(HttpStatusCode.OK, "a retry is not an error");
        (await second.ReadBodyAsync()).GetProperty(Property).GetDateTime().ShouldBe(first.GetProperty(Property).GetDateTime(), "a repeat keeps the first completion time");
        (await ListedAsync(client, CantinaId)).GetProperty(Property).GetDateTime().ShouldBe(first.GetProperty(Property).GetDateTime(), "the stored time does not move");
        (await CountCompletionEntriesAsync(factory, CantinaId)).ShouldBe(1, "a repeat writes no new audit entry");
    }

    // Scenario 8
    [Fact]
    [Trait("Rule", "OR104")]
    public async Task CompleteOnboarding_AdminWithLocationsManageAtEveryLocation_Returns403AndSetsNothing()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var admin = factory.ClientFor(JoaoId, CantinaId);

        // Act
        var response = await admin.PostAsync(CompleteUrl, null);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "only the Owner may finish onboarding, whatever an Admin may manage");
        (await ListedAsync(factory.ClientFor(AnaId, CantinaId), CantinaId)).GetProperty(Property).ValueKind.ShouldBe(JsonValueKind.Null, "a refused completion sets nothing");
        (await CountCompletionEntriesAsync(factory, CantinaId)).ShouldBe(0, "a refused completion writes no audit entry");
    }

    // Scenario 9
    [Fact]
    [Trait("Rule", "OR106")]
    public async Task CompleteOnboarding_OwnerOfTwoOrganizations_CompletesOnlyTheTokenOrganization()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await client.PostAsync(CompleteUrl, null);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ListedAsync(client, CantinaId)).GetProperty(Property).ValueKind.ShouldBe(JsonValueKind.String, "the token organization is completed");
        (await ListedAsync(client, MapleId)).GetProperty(Property).ValueKind.ShouldBe(JsonValueKind.Null, "another organization of the same Owner is not completed");
        (await CountCompletionEntriesAsync(factory, MapleId)).ShouldBe(0, "no audit entry is written for the other organization");
    }

    // Scenario 10
    [Fact]
    [Trait("Rule", "OR107")]
    public async Task OrganizationResponses_ListAndCreate_CarryOnboardingCompletedAtAsNull()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var ana = factory.ClientFor(AnaId, CantinaId);
        var rita = factory.ClientFor(RitaId, organizationId: null);
        var body = """{ "id": "01933b2e-7c10-7a55-9d3e-5b1f0c2a4eaa", "name": "Pizzaria Vila Madalena", "currency": "BRL" }""";

        // Act
        var listed = await ListedAsync(ana, CantinaId);
        var created = await (await rita.PostAsync("/api/v1/organizations/create", new StringContent(body, Encoding.UTF8, "application/json"))).ReadBodyAsync();

        // Assert
        listed.TryGetProperty(Property, out var listedValue).ShouldBeTrue("the organization list carries the completion time");
        listedValue.ValueKind.ShouldBe(JsonValueKind.Null, "an organization that has not finished onboarding shows null");
        created.TryGetProperty(Property, out var createdValue).ShouldBeTrue("the create answer carries the completion time");
        createdValue.ValueKind.ShouldBe(JsonValueKind.Null, "a new organization has not finished onboarding");
    }

    // Scenario 11
    [Fact]
    [Trait("Rule", "OR107")]
    public async Task EditOrganization_AfterOnboardingCompleted_AnswerKeepsTheCompletionTime()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);
        var setup = await client.PostAsync(CompleteUrl, null);
        setup.StatusCode.ShouldBe(HttpStatusCode.OK, "the Owner completes onboarding first");
        var completed = await setup.ReadBodyAsync();
        var version = await client.ReadVersionAsync(ListUrl, CantinaId);
        var edit = new { name = "Cantina da Nonna Centro", description = "Cozinha italiana de família", serviceChargeRate = 10m, discountApprovalLimit = 5m, businessDayCutoff = "04:00", version };

        // Act
        var response = await client.PutAsJsonAsync(EditUrl, edit);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadBodyAsync()).GetProperty(Property).GetDateTime().ShouldBe(completed.GetProperty(Property).GetDateTime(), "an edit does not erase or move the completion time");
    }
}
