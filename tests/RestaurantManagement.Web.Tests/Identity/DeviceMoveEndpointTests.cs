using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Shouldly;
using static RestaurantManagement.Web.Tests.DeviceWebSupport;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.LocalizedResponses;
using static RestaurantManagement.Web.Tests.MemberPinWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// <c>PUT api/v1/devices/{deviceId}/location</c> on a real PostgreSQL database (plan 2026-11-26-device-enrollment, T2).
/// Ana (Owner) enrolls tablets; Maria (Admin with Locations = Manage at Batel only) tries to move them; Davi (Waiter)
/// holds Locations = Read at Batel; Tereza owns Trattoria do Sol, which has a tablet at Centro.
/// </summary>
public class DeviceMoveEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private readonly PostgresDatabaseFixture _postgres;

    public DeviceMoveEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private static Task<HttpResponseMessage> MoveAsync(HttpClient client, Guid deviceId, Guid locationId)
        => client.PutAsJsonAsync(LocationUrl(deviceId), new { locationId });

    [Fact]
    [Trait("Rule", "T245")]
    public async Task Move_OwnerMovesATabletToMercado_Returns200WithoutATokenAndWritesOneAuditEntry()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var client = factory.ClientFor(AnaId, CantinaId);
        var deviceId = await EnrolledAsync(client, BatelId);

        // Act
        var response = await MoveAsync(client, deviceId, MercadoId);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the Owner may move a tablet between locations");
        var body = (await response.Content.ReadFromJsonAsync<JsonObject>())!;
        body["locationId"]!.GetValue<Guid>().ShouldBe(MercadoId, "the answer shows the new location");
        body.Select(p => p.Key.ToLowerInvariant()).ShouldNotContain(key => key.Contains("token"), "a move never shows the token again");
        (await StoredDeviceAsync(factory, CantinaId, deviceId)).LocationId.ShouldBe(MercadoId, "the new location is stored");
        var entry = (await AuditEntriesAsync(factory, CantinaId, "device.location_changed"))
            .ShouldHaveSingleItem("one move writes exactly one audit entry");
        entry.EntityId.ShouldBe(deviceId, "the entry names the device");
    }

    [Theory]
    [InlineData("Batel", "Mercado")]
    [InlineData("Mercado", "Batel")]
    [Trait("Rule", "T246")]
    public async Task Move_AdminWithManageAtOnlyOneOfTheTwoLocations_ReturnsForbiddenAndTheTabletStays(string from, string to)
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var fromId = from == "Batel" ? BatelId : MercadoId;
        var deviceId = await EnrolledAsync(factory.ClientFor(AnaId, CantinaId), fromId);

        // Act
        var response = await MoveAsync(factory.ClientFor(MariaId, CantinaId), deviceId, to == "Batel" ? BatelId : MercadoId);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "a move needs Locations = Manage at both the old and the new location");
        (await StoredDeviceAsync(factory, CantinaId, deviceId)).LocationId.ShouldBe(fromId, "a refused move leaves the tablet where it was");
    }

    [Fact]
    [Trait("Rule", "T247")]
    public async Task Move_TabletOfAnotherOrganization_Returns404AndTheTabletIsUnchanged()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var deviceId = await EnrolledAsync(factory.ClientFor(TerezaId, TrattoriaId), CentroId);

        // Act
        var response = await MoveAsync(factory.ClientFor(AnaId, CantinaId), deviceId, BatelId);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound, "another organization's tablet answers like a missing one");
        (await StoredDeviceAsync(factory, TrattoriaId, deviceId)).LocationId.ShouldBe(CentroId, "the other organization's tablet is unchanged");
    }

    [Fact]
    [Trait("Rule", "T248")]
    public async Task Move_CallerWithoutManageAsksAboutAnUnknownTablet_Returns404NotForbidden()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var client = factory.ClientFor(DaviId, CantinaId);

        // Act
        var response = await MoveAsync(client, Guid.NewGuid(), BatelId);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound, "a missing tablet is answered before access is checked, so a 403 never confirms that a tablet exists");
        (await CodeAsync(response)).ShouldBe("device.not_found");
    }

    [Fact]
    [Trait("Rule", "T253")]
    public async Task Move_ToALocationOfAnotherOrganization_Returns404LocationNotFoundAndTheTabletStays()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var client = factory.ClientFor(AnaId, CantinaId);
        var deviceId = await EnrolledAsync(client, BatelId);

        // Act
        var response = await MoveAsync(client, deviceId, CentroId);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound, "another organization's location answers like a missing one");
        (await CodeAsync(response)).ShouldBe("location.not_found");
        (await StoredDeviceAsync(factory, CantinaId, deviceId)).LocationId.ShouldBe(BatelId, "a tablet is never moved out of its organization");
    }
}
