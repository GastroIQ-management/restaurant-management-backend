using System.Net;
using System.Text.Json;
using Shouldly;
using Currency = RestaurantManagement.Modules.Organization.Entities.Currency;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// The "menu" step of the setup checklist, read through GET api/v1/organizations/setup-progress on a real
/// PostgreSQL database. Ana owns Cantina da Nonna (BRL) and Maple Leaf Bistro (CAD).
/// </summary>
public class MenuSetupStepEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string ProgressUrl = "/api/v1/organizations/setup-progress";

    private static readonly Guid AnaId = Guid.Parse("11111111-aaaa-4aaa-8aaa-00000000000a");
    private static readonly Guid CantinaId = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");
    private static readonly Guid MapleId = Guid.Parse("b2b2b2b2-0000-4000-8000-000000000002");
    private static readonly Guid MenuId = Guid.Parse("55555555-eeee-4eee-8eee-000000000001");

    private readonly PostgresDatabaseFixture _postgres;

    public MenuSetupStepEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private async Task<TenantApiFactory> CreateFactoryAsync()
    {
        var factory = await TenantApiFactory.CreateAsync(_postgres);
        await factory.SeedOrganizationAsync(CantinaId, "Cantina da Nonna", Currency.BRL);
        await factory.SeedOrganizationAsync(MapleId, "Maple Leaf Bistro", Currency.CAD);
        await factory.SeedUserAsync(AnaId, "ana@cantinadanonna.com.br", "Ana", TenantApiFactory.OwnerOf(CantinaId), TenantApiFactory.OwnerOf(MapleId));
        return factory;
    }

    private static async Task<JsonElement> MenuStepAsync(HttpClient client)
    {
        var response = await client.GetAsync(ProgressUrl);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the Owner reads the setup progress");
        var steps = (await response.ReadBodyAsync()).GetProperty("steps").EnumerateArray();
        return steps.Single(s => s.GetProperty("key").GetString() == "menu");
    }

    // Scenario 14
    [Fact]
    [Trait("Rule", "M95")]
    public async Task GetSetupProgress_OrganizationWithNoMenu_ListsTheMenuStepNotDone()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var step = await MenuStepAsync(client);

        // Assert
        step.GetProperty("done").GetBoolean().ShouldBeFalse("with no menu the menu step is not done");
    }

    // Scenario 15
    [Fact]
    [Trait("Rule", "M95")]
    public async Task GetSetupProgress_OrganizationWithAMenu_ListsTheMenuStepDone()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        await factory.SeedMenuAsync(CantinaId, MenuId, "Cardapio Principal");
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var step = await MenuStepAsync(client);

        // Assert
        step.GetProperty("done").GetBoolean().ShouldBeTrue("one menu finishes the menu step");
    }

    // Scenario 16
    [Fact]
    [Trait("Rule", "M96")]
    public async Task GetSetupProgress_OnlyTheOwnersOtherOrganizationHasAMenu_ListsTheMenuStepNotDone()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync();
        await factory.SeedMenuAsync(MapleId, MenuId, "Lunch Menu");
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var step = await MenuStepAsync(client);

        // Assert
        step.GetProperty("done").GetBoolean().ShouldBeFalse("a menu of another organization never makes the token organization's step done");
    }
}
