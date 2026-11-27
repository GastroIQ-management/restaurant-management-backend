using System.Net;
using RestaurantManagement.Modules.Identity.Entities.Members;
using Shouldly;
using Currency = RestaurantManagement.Modules.Organization.Entities.Currency;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// The full checklist answer of GET api/v1/organizations/setup-progress on a real PostgreSQL database: the
/// "menu" step then the "staffPins" step. Ana owns Cantina da Nonna (BRL); Joao is staff there.
/// </summary>
public class OrganizationSetupProgressStepsEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string ProgressUrl = "/api/v1/organizations/setup-progress";

    private static readonly Guid AnaId = Guid.Parse("11111111-aaaa-4aaa-8aaa-00000000000a");
    private static readonly Guid JoaoId = Guid.Parse("22222222-bbbb-4bbb-8bbb-00000000000b");
    private static readonly Guid CantinaId = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");

    private readonly PostgresDatabaseFixture _postgres;

    public OrganizationSetupProgressStepsEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private async Task<TenantApiFactory> CreateFactoryAsync(OrganizationMember staff)
    {
        var factory = await TenantApiFactory.CreateAsync(_postgres);
        await factory.SeedOrganizationAsync(CantinaId, "Cantina da Nonna", Currency.BRL);
        await factory.SeedUserAsync(AnaId, "ana@cantinadanonna.com.br", "Ana", TenantApiFactory.OwnerOf(CantinaId));
        await factory.SeedUserAsync(JoaoId, "joao@cantinadanonna.com.br", "Joao", staff);
        return factory;
    }

    [Fact]
    [Trait("Rule", "OR112")]
    public async Task GetSetupProgress_OwnerWithStaffWithoutPin_ListsMenuThenStaffPinsNotDone()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync(TenantApiFactory.MemberOf(CantinaId));
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await client.GetAsync(ProgressUrl);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the Owner reads the setup progress");
        var steps = (await response.ReadBodyAsync()).GetProperty("steps").EnumerateArray().ToList();
        steps.Select(s => s.GetProperty("key").GetString()).ShouldBe(new[] { "menu", "staffPins" }, "the checklist lists the menu step, then the staff PINs step");
        steps[1].GetProperty("done").GetBoolean().ShouldBeFalse("staff without a PIN keep the staff PINs step open");
    }

    [Fact]
    [Trait("Rule", "OR112")]
    public async Task GetSetupProgress_OwnerWhenEveryStaffMemberHasAPin_ListsStaffPinsDone()
    {
        // Arrange
        var staff = TenantApiFactory.MemberOf(CantinaId);
        staff.PinHash = "4f2a9c7e1b3d5f60718293a4b5c6d7e8f90123456789abcdef0123456789abcd";
        await using var factory = await CreateFactoryAsync(staff);
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await client.GetAsync(ProgressUrl);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the Owner reads the setup progress");
        var steps = (await response.ReadBodyAsync()).GetProperty("steps").EnumerateArray();
        steps.Single(s => s.GetProperty("key").GetString() == "staffPins").GetProperty("done").GetBoolean()
            .ShouldBeTrue("every staff member with a PIN finishes the staff PINs step");
    }
}
