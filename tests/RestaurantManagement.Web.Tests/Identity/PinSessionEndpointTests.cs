using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using Microsoft.Net.Http.Headers;
using RestaurantManagement.Shared.Auth;
using Shouldly;
using static RestaurantManagement.Web.Tests.DeviceWebSupport;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.MemberPinWebSupport;
using static RestaurantManagement.Web.Tests.PinSessionWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// A PIN session over HTTP on a real PostgreSQL database (plan 2026-11-26-pin-session-tokens, T1): Davi (Waiter at Batel,
/// Menus = Read) signed in with his PIN on the tablet at Batel of Cantina da Nonna, whose Owner is Ana. Tereza owns
/// Trattoria do Sol, whose location is Centro. The refresh limits and the refusals are proven in the module's unit tests.
/// </summary>
public class PinSessionEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private readonly PostgresDatabaseFixture _postgres;

    public PinSessionEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private static string? Claim(string accessToken, string type)
        => new JwtSecurityTokenHandler().ReadJwtToken(accessToken).Claims.SingleOrDefault(c => c.Type == type)?.Value;

    // Failure first: a PIN session reaches only its own organization
    [Fact]
    [Trait("Rule", "T269")]
    public async Task GetMenusByLocation_PinSessionAsksALocationOfAnotherOrganization_Returns404()
    {
        // Arrange
        var (factory, app) = await CreatePinSessionFactoryAsync(_postgres);
        await using var _ = factory;
        var deviceId = await EnrolledAsync(factory.ClientFor(AnaId, CantinaId), BatelId);
        var session = await StartPinSessionAsync(app, deviceId, BatelId);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.Auth.Token);

        // Act
        var own = await client.GetAsync($"/api/v1/menus/location/{BatelId}");
        var foreign = await client.GetAsync($"/api/v1/menus/location/{CentroId}");

        // Assert
        own.StatusCode.ShouldBe(HttpStatusCode.OK, "the PIN session reads its own location");
        foreign.StatusCode.ShouldBe(HttpStatusCode.NotFound, "another organization's location answers like a missing one");
    }

    [Fact]
    [Trait("Rule", "F32")]
    public async Task Refresh_PinSessionCookie_Returns200WithTheLocationInTheBodyAndANewCookie()
    {
        // Arrange
        var (factory, app) = await CreatePinSessionFactoryAsync(_postgres);
        await using var _ = factory;
        var deviceId = await EnrolledAsync(factory.ClientFor(AnaId, CantinaId), BatelId);
        var session = await StartPinSessionAsync(app, deviceId, BatelId);

        // Act
        var response = await RefreshAsync(app, session.RefreshToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "a live PIN session renews");
        var body = await BodyAsync(response);
        body["locationId"]!.GetValue<Guid>().ShouldBe(BatelId, "the answer names the tablet's location");
        Claim(body["token"]!.GetValue<string>(), AppClaimTypes.LocationId).ShouldBe(BatelId.ToString(), "the new access token stays bound to that location");
        body.ContainsKey("refreshToken").ShouldBeFalse("a web session keeps its refresh token in the cookie, never in the body");
        response.Headers.GetValues(HeaderNames.SetCookie).ShouldContain(c => c.StartsWith("__Secure-refresh_token="), "the replacement token is sent as the cookie");
    }

    // Guard: password sessions answer as before
    [Fact]
    [Trait("Rule", "F33")]
    public async Task Refresh_PasswordSessionCookie_BodyHasNoLocationId()
    {
        // Arrange
        var (factory, app) = await CreatePinSessionFactoryAsync(_postgres);
        await using var _ = factory;
        var refreshToken = await StartPasswordSessionAsync(app);

        // Act
        var response = await RefreshAsync(app, refreshToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "a password session still renews");
        (await BodyAsync(response)).ContainsKey("locationId").ShouldBeFalse("a password session is not bound to a location, so the answer leaves the field out");
    }
}
