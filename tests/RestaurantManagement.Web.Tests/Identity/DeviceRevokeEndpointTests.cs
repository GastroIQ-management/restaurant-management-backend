using System.Net;
using Shouldly;
using static RestaurantManagement.Web.Tests.DeviceWebSupport;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.MemberPinWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// <c>DELETE api/v1/devices/{deviceId}</c> on a real PostgreSQL database (plan 2026-11-26-device-enrollment, T2).
/// Ana (Owner) enrolls and removes tablets; Davi (Waiter) holds Locations = Read at Batel; Tereza owns Trattoria do Sol,
/// which has a tablet at Centro.
/// </summary>
public class DeviceRevokeEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private readonly PostgresDatabaseFixture _postgres;

    public DeviceRevokeEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    [Fact]
    [Trait("Rule", "T249")]
    public async Task Revoke_OwnerRemovesATablet_Returns204KeepsTheRowWithItsRevokedTimeAndWritesOneAuditEntry()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var client = factory.ClientFor(AnaId, CantinaId);
        var deviceId = await EnrolledAsync(client, BatelId);

        // Act
        var response = await client.DeleteAsync(DeviceUrl(deviceId));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, "removing a lost tablet answers with no body");
        (await StoredDeviceAsync(factory, CantinaId, deviceId)).RevokedAt.ShouldNotBeNull("the row is kept and marked revoked, so its token stops working");
        var entry = (await AuditEntriesAsync(factory, CantinaId, "device.revoked"))
            .ShouldHaveSingleItem("one removal writes exactly one audit entry");
        entry.EntityId.ShouldBe(deviceId, "the entry names the device");
    }

    [Fact]
    [Trait("Rule", "T250")]
    public async Task Revoke_TabletAlreadyRevoked_Returns404()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var client = factory.ClientFor(AnaId, CantinaId);
        var deviceId = await EnrolledAsync(client, BatelId);
        (await client.DeleteAsync(DeviceUrl(deviceId))).EnsureSuccessStatusCode();

        // Act
        var response = await client.DeleteAsync(DeviceUrl(deviceId));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound, "a revoked tablet answers like a missing one");
        (await AuditEntriesAsync(factory, CantinaId, "device.revoked")).ShouldHaveSingleItem("the second request writes no second entry");
    }

    [Fact]
    [Trait("Rule", "T251")]
    public async Task Revoke_TabletOfAnotherOrganization_Returns404AndTheTabletStaysActive()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var deviceId = await EnrolledAsync(factory.ClientFor(TerezaId, TrattoriaId), CentroId);

        // Act
        var response = await factory.ClientFor(AnaId, CantinaId).DeleteAsync(DeviceUrl(deviceId));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound, "another organization's tablet answers like a missing one");
        (await StoredDeviceAsync(factory, TrattoriaId, deviceId)).RevokedAt.ShouldBeNull("the other organization's tablet is not revoked");
    }

    [Fact]
    [Trait("Rule", "T252")]
    public async Task Revoke_WaiterWithLocationsReadOnly_ReturnsForbiddenAndTheTabletStaysActive()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var deviceId = await EnrolledAsync(factory.ClientFor(AnaId, CantinaId), BatelId);

        // Act
        var response = await factory.ClientFor(DaviId, CantinaId).DeleteAsync(DeviceUrl(deviceId));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "removing a tablet needs Locations = Manage at its location");
        (await StoredDeviceAsync(factory, CantinaId, deviceId)).RevokedAt.ShouldBeNull("a refused removal leaves the tablet active");
    }

    [Fact]
    [Trait("Rule", "T255")]
    public async Task Revoke_AdminWithManageAtBatelOnlyRemovesATabletAtMercado_ReturnsForbiddenAndTheTabletStaysActive()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var deviceId = await EnrolledAsync(factory.ClientFor(AnaId, CantinaId), MercadoId);

        // Act
        var response = await factory.ClientFor(MariaId, CantinaId).DeleteAsync(DeviceUrl(deviceId));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "Manage held at another location does not allow removing this tablet");
        (await StoredDeviceAsync(factory, CantinaId, deviceId)).RevokedAt.ShouldBeNull("a refused removal leaves the tablet active");
    }
}
