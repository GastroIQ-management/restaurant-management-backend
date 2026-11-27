using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using RestaurantManagement.Shared.Auth;
using Shouldly;
using Currency = RestaurantManagement.Modules.Organization.Entities.Currency;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// The Owner reads the setup checklist through GET api/v1/organizations/setup-progress, on a real PostgreSQL
/// database. Ana owns Cantina da Nonna (BRL) and Maple Leaf Bistro (CAD); Joao is an Admin of Cantina with
/// Locations Manage at every location (Batel is the only one). The steps themselves are tested by the module
/// that owns each one; here only the answer around them.
/// </summary>
public class OrganizationSetupProgressEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string ProgressUrl = "/api/v1/organizations/setup-progress";
    private const string CompleteUrl = "/api/v1/organizations/onboarding/complete";

    private static readonly Guid AnaId = Guid.Parse("11111111-aaaa-4aaa-8aaa-00000000000a");
    private static readonly Guid JoaoId = Guid.Parse("22222222-bbbb-4bbb-8bbb-00000000000b");
    private static readonly Guid CantinaId = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");
    private static readonly Guid MapleId = Guid.Parse("b2b2b2b2-0000-4000-8000-000000000002");
    private static readonly Guid BatelId = Guid.Parse("44444444-dddd-4ddd-8ddd-000000000001");

    private sealed record ErrorBody(string Title);

    private readonly PostgresDatabaseFixture _postgres;

    public OrganizationSetupProgressEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private async Task<TenantApiFactory> CreateFactoryAsync()
    {
        var factory = await TenantApiFactory.CreateAsync(_postgres);
        await factory.SeedOrganizationAsync(CantinaId, "Cantina da Nonna", Currency.BRL);
        await factory.SeedOrganizationAsync(MapleId, "Maple Leaf Bistro", Currency.CAD);
        await factory.SeedLocationAsync(CantinaId, BatelId, "Unidade Batel", "BATEL", "America/Sao_Paulo");
        await factory.SeedUserAsync(AnaId, "ana@cantinadanonna.com.br", "Ana", TenantApiFactory.OwnerOf(CantinaId), TenantApiFactory.OwnerOf(MapleId));
        await factory.SeedUserAsync(JoaoId, "joao@cantinadanonna.com.br", "Joao", TenantApiFactory.MemberOf(CantinaId));
        await factory.GrantAsync(JoaoId, CantinaId, BatelId, (AccessModule.Locations, AccessLevel.Manage));
        return factory;
    }

    // Scenario 10
    [Fact]
    [Trait("Rule", "OR108")]
    public async Task GetSetupProgress_AdminWithManageAtEveryLocation_Returns403()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var admin = factory.ClientFor(JoaoId, CantinaId);

        // Act
        var response = await admin.GetAsync(ProgressUrl);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "only the Owner reads the setup progress, whatever an Admin may manage");
    }

    // Scenario 11
    [Fact]
    [Trait("Rule", "OR108")]
    public async Task GetSetupProgress_TokenWithNoOrganization_Returns403OrganizationRequired()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, organizationId: null);

        // Act
        var response = await client.GetAsync(ProgressUrl);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "a token with no organization chosen is refused");
        (await response.Content.ReadFromJsonAsync<ErrorBody>())!.Title.ShouldBe(factory.Message("OrganizationRequired"), "the refusal says an organization is required");
    }

    // Scenario 12
    [Fact]
    [Trait("Rule", "OR109")]
    public async Task GetSetupProgress_OwnerBeforeOnboardingCompleted_Returns200WithNullTimeAndAStepList()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await client.GetAsync(ProgressUrl);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the Owner may read the setup progress");
        var body = await response.ReadBodyAsync();
        body.GetProperty("onboardingCompletedAt").ValueKind.ShouldBe(JsonValueKind.Null, "an organization that has not finished onboarding shows null");
        body.GetProperty("steps").ValueKind.ShouldBe(JsonValueKind.Array, "the checklist is a list of steps");
    }

    // Scenario 13
    [Fact]
    [Trait("Rule", "OR110")]
    public async Task GetSetupProgress_OwnerOfTwoOrganizationsOneCompleted_ReturnsTheTokenOrganizationsTimeOnly()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var cantina = factory.ClientFor(AnaId, CantinaId);
        var maple = factory.ClientFor(AnaId, MapleId);
        var completed = await (await cantina.PostAsync(CompleteUrl, null)).ReadBodyAsync();

        // Act
        var cantinaResponse = await cantina.GetAsync(ProgressUrl);
        var mapleResponse = await maple.GetAsync(ProgressUrl);

        // Assert
        cantinaResponse.StatusCode.ShouldBe(HttpStatusCode.OK, "the Owner reads the progress of the first organization");
        mapleResponse.StatusCode.ShouldBe(HttpStatusCode.OK, "the Owner reads the progress of the other organization");
        var cantinaProgress = await cantinaResponse.ReadBodyAsync();
        var mapleProgress = await mapleResponse.ReadBodyAsync();
        cantinaProgress.GetProperty("onboardingCompletedAt").GetDateTime().ShouldBe(completed.GetProperty("onboardingCompletedAt").GetDateTime(), "the token organization's completion time is returned");
        mapleProgress.GetProperty("onboardingCompletedAt").ValueKind.ShouldBe(JsonValueKind.Null, "the other organization of the same Owner never borrows the completion time");
    }
}
