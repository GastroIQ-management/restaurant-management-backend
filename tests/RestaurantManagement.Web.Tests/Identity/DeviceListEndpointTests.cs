using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Shouldly;
using static RestaurantManagement.Web.Tests.DeviceWebSupport;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.MemberPinWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// <c>GET api/v1/devices</c> on a real PostgreSQL database (plan 2026-11-26-device-enrollment, T1 and T2). Ana (Owner)
/// enrolls tablets at Batel and Mercado Municipal; Davi (Waiter) holds Locations = Read at Batel only; Tereza owns
/// Trattoria do Sol, which has a tablet at Centro.
/// </summary>
public class DeviceListEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private readonly PostgresDatabaseFixture _postgres;

    public DeviceListEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private static async Task<JsonArray> ListAsync(HttpClient client)
    {
        var response = await client.GetAsync(DevicesUrl);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "listing devices works for a member with Locations = Read");
        return (await response.Content.ReadFromJsonAsync<JsonArray>())!;
    }

    [Fact]
    [Trait("Rule", "T241")]
    public async Task List_OwnerWithTabletsAtTwoLocations_ReturnsBothAndNeverATokenOrFingerprint()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var owner = factory.ClientFor(AnaId, CantinaId);
        var atBatel = await EnrolledAsync(owner, BatelId);
        var atMercado = await EnrolledAsync(owner, MercadoId);

        // Act
        var list = await ListAsync(owner);

        // Assert
        list.Select(d => d!["id"]!.GetValue<Guid>()).ShouldBe(new[] { atBatel, atMercado }, ignoreOrder: true, "the Owner reads the tablets of every location");
        list.SelectMany(d => d!.AsObject().Select(p => p.Key.ToLowerInvariant()))
            .ShouldNotContain(key => key.Contains("token") || key.Contains("hash"), "a listed device never carries its token or its fingerprint");
    }

    [Fact]
    [Trait("Rule", "T242")]
    public async Task List_WaiterWithLocationsReadAtBatelOnly_ReturnsOnlyTheTabletsAtBatel()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var owner = factory.ClientFor(AnaId, CantinaId);
        var atBatel = await EnrolledAsync(owner, BatelId);
        await EnrolledAsync(owner, MercadoId);

        // Act
        var list = await ListAsync(factory.ClientFor(DaviId, CantinaId));

        // Assert
        list.Select(d => d!["id"]!.GetValue<Guid>()).ShouldBe(new[] { atBatel }, "a member sees only the tablets of locations where Locations = Read is held");
    }

    [Fact]
    [Trait("Rule", "T243")]
    public async Task List_AnotherOrganizationHasATablet_NeverListsIt()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var own = await EnrolledAsync(factory.ClientFor(AnaId, CantinaId), BatelId);
        await EnrolledAsync(factory.ClientFor(TerezaId, TrattoriaId), CentroId);

        // Act
        var list = await ListAsync(factory.ClientFor(AnaId, CantinaId));

        // Assert
        list.Select(d => d!["id"]!.GetValue<Guid>()).ShouldBe(new[] { own }, "another organization's tablets never appear in the list");
    }

    [Fact]
    [Trait("Rule", "T244")]
    public async Task List_RevokedTablet_IsNotListed()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var owner = factory.ClientFor(AnaId, CantinaId);
        var kept = await EnrolledAsync(owner, BatelId);
        var lost = await EnrolledAsync(owner, BatelId);
        (await owner.DeleteAsync(DeviceUrl(lost))).EnsureSuccessStatusCode();

        // Act
        var list = await ListAsync(owner);

        // Assert
        list.Select(d => d!["id"]!.GetValue<Guid>()).ShouldBe(new[] { kept }, "a revoked tablet is gone from the list");
    }
}
