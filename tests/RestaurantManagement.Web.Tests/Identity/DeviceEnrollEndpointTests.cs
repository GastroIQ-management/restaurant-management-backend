using System.Net;
using System.Net.Http.Json;
using RestaurantManagement.Modules.Identity.Services.Invitations;
using Shouldly;
using static RestaurantManagement.Web.Tests.DeviceWebSupport;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.LocalizedResponses;
using static RestaurantManagement.Web.Tests.MemberPinWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// <c>POST api/v1/devices</c> on a real PostgreSQL database (plan 2026-11-26-device-enrollment, T1), with the real access
/// grid. Ana (Owner) and Maria (Admin with Locations = Manage at Batel only) enroll tablets of Cantina da Nonna; Nina,
/// Caio, Davi and Kaue hold Locations = Read; Tereza owns Trattoria do Sol (location Centro).
/// </summary>
public class DeviceEnrollEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private readonly PostgresDatabaseFixture _postgres;

    public DeviceEnrollEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    [Fact]
    [Trait("Rule", "T233")]
    public async Task Enroll_OwnerAtBatel_Returns200WithTheTokenAndStoresOnlyItsFingerprint()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var client = factory.ClientFor(AnaId, CantinaId);
        var id = Guid.NewGuid();

        // Act
        var response = await EnrollAsync(client, BatelId, id);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the Owner may enroll a tablet at any location");
        var reply = (await response.Content.ReadFromJsonAsync<DeviceReply>())!;
        (reply.Id, reply.Name, reply.LocationId).ShouldBe((id, TabletName, BatelId), "the answer repeats the client's ID, the name and the location");
        reply.DeviceToken.ShouldNotBeNullOrEmpty("the token is shown once, in the answer to the enrollment");
        reply.EnrolledAt.ShouldNotBe(default, "the answer shows when the tablet was enrolled");
        var stored = await StoredDeviceAsync(factory, CantinaId, id);
        stored.TokenHash.ShouldBe(InvitationTokens.Hash(reply.DeviceToken!), "the database holds only the fingerprint of the token");
        stored.EnrolledByUserId.ShouldBe(AnaId, "the device remembers who enrolled it");
    }

    [Fact]
    [Trait("Rule", "T234")]
    public async Task Enroll_OwnerAtBatel_WritesOneAuditEntryThatNeverHoldsTheToken()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var client = factory.ClientFor(AnaId, CantinaId);
        var id = Guid.NewGuid();

        // Act
        var response = await EnrollAsync(client, BatelId, id);

        // Assert
        var token = (await response.Content.ReadFromJsonAsync<DeviceReply>())!.DeviceToken!;
        var entry = (await AuditEntriesAsync(factory, CantinaId, "device.enrolled"))
            .ShouldHaveSingleItem("one enrollment writes exactly one audit entry");
        entry.EntityId.ShouldBe(id, "the entry names the device");
        entry.LocationId.ShouldBe(BatelId, "the entry names the location of the tablet");
        $"{entry.Before}{entry.After}".ShouldNotContain(token, Case.Sensitive, "the readable token is never written to the audit log");
    }

    [Theory]
    [InlineData("Manager")]
    [InlineData("Cashier")]
    [InlineData("Waiter")]
    [InlineData("Kitchen")]
    [Trait("Rule", "T235")]
    public async Task Enroll_CallerWithLocationsReadOnly_ReturnsForbiddenAndStoresNothing(string role)
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var client = factory.ClientFor(CallerOf(role), CantinaId);

        // Act
        var response = await EnrollAsync(client, BatelId);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "enrolling a tablet needs Locations = Manage at its location");
        (await StoredDevicesAsync(factory, CantinaId)).ShouldBeEmpty("a refused enrollment stores nothing");
    }

    [Theory]
    [InlineData("Batel", 200)]
    [InlineData("Mercado", 403)]
    [Trait("Rule", "T236")]
    public async Task Enroll_AdminWithLocationsManageAtBatelOnly_EnrollsAtBatelButNotAtMercado(string location, int status)
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var client = factory.ClientFor(MariaId, CantinaId);

        // Act
        var response = await EnrollAsync(client, location == "Batel" ? BatelId : MercadoId);

        // Assert
        ((int)response.StatusCode).ShouldBe(status, "the Manage level counts only at the location where it is held");
    }

    [Fact]
    [Trait("Rule", "T237")]
    public async Task Enroll_LocationOfAnotherOrganization_Returns404LocationNotFoundAndStoresNothing()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await EnrollAsync(client, CentroId);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound, "another organization's location answers like a missing one");
        (await CodeAsync(response)).ShouldBe("location.not_found");
        (await StoredDevicesAsync(factory, CantinaId)).ShouldBeEmpty("nothing is stored in the caller's organization");
        (await StoredDevicesAsync(factory, TrattoriaId)).ShouldBeEmpty("nothing is stored in the other organization either");
    }

    [Fact]
    [Trait("Rule", "T238")]
    public async Task Enroll_IdAlreadyUsed_Returns409IdAlreadyUsedAndKeepsOneDevice()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var client = factory.ClientFor(AnaId, CantinaId);
        var id = Guid.NewGuid();
        (await EnrollAsync(client, BatelId, id)).EnsureSuccessStatusCode();

        // Act
        var response = await EnrollAsync(client, MercadoId, id);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict, "a client ID may be used once");
        (await CodeAsync(response)).ShouldBe("id.already_used");
        (await StoredDevicesAsync(factory, CantinaId)).ShouldHaveSingleItem("the second request stores nothing").LocationId
            .ShouldBe(BatelId, "the first device is unchanged");
    }

    [Fact]
    [Trait("Rule", "T256")]
    public async Task Enroll_NameOnlyBlanks_Returns400AndStoresNothing()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await client.PostAsJsonAsync(DevicesUrl, new { id = Guid.NewGuid(), name = "   ", locationId = BatelId });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, "a tablet needs a name that managers can tell apart");
        (await StoredDevicesAsync(factory, CantinaId)).ShouldBeEmpty("a refused enrollment stores nothing");
    }
}
