using System.Net;
using System.Net.Http.Json;
using Shouldly;
using static RestaurantManagement.Web.Tests.DeviceWebSupport;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.LocalizedResponses;
using static RestaurantManagement.Web.Tests.MemberPinWebSupport;
using static RestaurantManagement.Web.Tests.PinSessionWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// A lost tablet or a changed PIN cuts a PIN session off at once (plan 2026-11-26-pin-session-tokens, T2), through the real endpoints on
/// a real PostgreSQL database. Davi signed in with his PIN on the tablet at Batel; Ana (Owner) manages the tablets and Davi's PIN.
/// </summary>
public class PinSessionRevocationEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private readonly PostgresDatabaseFixture _postgres;

    public PinSessionRevocationEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    [Fact]
    [Trait("Rule", "T270")]
    public async Task Refresh_TabletMovedToAnotherLocation_Returns401AndTheOtherTabletsSessionStillRenews()
    {
        // Arrange
        var (factory, app) = await CreatePinSessionFactoryAsync(_postgres);
        await using var _ = factory;
        var ana = factory.ClientFor(AnaId, CantinaId);
        var movedTablet = await EnrolledAsync(ana, BatelId);
        var otherTablet = await EnrolledAsync(ana, BatelId);
        var onMoved = await StartPinSessionAsync(app, movedTablet, BatelId);
        var onOther = await StartPinSessionAsync(app, otherTablet, BatelId);
        (await ana.PutAsJsonAsync(LocationUrl(movedTablet), new { locationId = MercadoId })).EnsureSuccessStatusCode();

        // Act
        var movedRefresh = await RefreshAsync(app, onMoved.RefreshToken);
        var otherRefresh = await RefreshAsync(app, onOther.RefreshToken);

        // Assert
        movedRefresh.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "a session started on a tablet that moved ends at once");
        (await CodeAsync(movedRefresh)).ShouldBe("session.invalid_or_expired", "the refusal is the same as for any invalid session");
        otherRefresh.StatusCode.ShouldBe(HttpStatusCode.OK, "another tablet's session of the same member survives");
    }

    [Fact]
    [Trait("Rule", "T271")]
    public async Task Refresh_TabletRemoved_Returns401()
    {
        // Arrange
        var (factory, app) = await CreatePinSessionFactoryAsync(_postgres);
        await using var _ = factory;
        var ana = factory.ClientFor(AnaId, CantinaId);
        var deviceId = await EnrolledAsync(ana, BatelId);
        var session = await StartPinSessionAsync(app, deviceId, BatelId);
        (await ana.DeleteAsync(DeviceUrl(deviceId))).EnsureSuccessStatusCode();

        // Act
        var response = await RefreshAsync(app, session.RefreshToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "a lost tablet's session ends at once");
        (await CodeAsync(response)).ShouldBe("session.invalid_or_expired", "the refusal is the same as for any invalid session");
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    [Trait("Rule", "T272")]
    public async Task Refresh_ManagerSetsOrClearsThePin_Returns401AndThePasswordSessionStillRenews(string method)
    {
        // Arrange
        var (factory, app) = await CreatePinSessionFactoryAsync(_postgres);
        await using var _ = factory;
        var deviceId = await EnrolledAsync(factory.ClientFor(AnaId, CantinaId), BatelId);
        var pinSession = await StartPinSessionAsync(app, deviceId, BatelId);
        var passwordSession = await StartPasswordSessionAsync(app);
        (await SendAsync(factory.ClientFor(AnaId, CantinaId), method, DaviId, "7305")).EnsureSuccessStatusCode();

        // Act
        var pinRefresh = await RefreshAsync(app, pinSession.RefreshToken);
        var passwordRefresh = await RefreshAsync(app, passwordSession);

        // Assert
        pinRefresh.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "a changed or cleared PIN ends the member's PIN sessions at once");
        (await CodeAsync(pinRefresh)).ShouldBe("session.invalid_or_expired", "the refusal is the same as for any invalid session");
        passwordRefresh.StatusCode.ShouldBe(HttpStatusCode.OK, "the member's password session stays");
    }

    [Fact]
    [Trait("Rule", "F34")]
    public async Task Refresh_PinSessionWhoseTabletBelongsToAnotherOrganization_Returns401()
    {
        // Arrange
        var (factory, app) = await CreatePinSessionFactoryAsync(_postgres);
        await using var _ = factory;
        var foreignTablet = await EnrolledAsync(factory.ClientFor(TerezaId, TrattoriaId), CentroId);
        var session = await StartPinSessionAsync(app, foreignTablet, CentroId);

        // Act
        var response = await RefreshAsync(app, session.RefreshToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "a session of Cantina whose tablet belongs to Trattoria do Sol is not renewed, though the tablet is active at that location");
        (await CodeAsync(response)).ShouldBe("session.invalid_or_expired", "the refusal is the same as for any invalid session");
    }
}
