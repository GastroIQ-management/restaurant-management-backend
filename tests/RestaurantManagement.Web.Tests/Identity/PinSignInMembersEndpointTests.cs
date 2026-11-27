using System.Net;
using System.Text.Json.Nodes;
using Shouldly;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.LocalizedResponses;
using static RestaurantManagement.Web.Tests.PinSignInWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// <c>POST api/v1/auth/pin/members</c> on a real PostgreSQL database (plan 2026-11-26-pin-sign-in, T1), with the tablet's token and no
/// sign-in. The rules of who is listed are proven in the module's unit tests; here only what HTTP adds. See <see cref="PinSignInWebSupport"/>.
/// </summary>
public class PinSignInMembersEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private readonly PostgresDatabaseFixture _postgres;

    public PinSignInMembersEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    // Failure first
    [Fact]
    [Trait("Rule", "T274")]
    public async Task Members_NoDeviceTokenHeader_Returns401DeviceInvalidAndNoNames()
    {
        // Arrange
        var (factory, app, _, _) = await CreatePinSignInFactoryAsync(_postgres);
        await using var _ = factory;

        // Act
        var response = await MembersAsync(app, deviceToken: null);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "a caller with no tablet token learns nobody's name");
        (await CodeAsync(response)).ShouldBe("device.invalid", "the refusal names the tablet token, not a missing sign-in");
    }

    [Fact]
    [Trait("Rule", "T273")]
    [Trait("Rule", "W4")]
    public async Task Members_TabletTokenAndNoAccessToken_Returns200WithQualifyingMembersAndOnlyTheirIdAndDisplayName()
    {
        // Arrange
        var (factory, app, tablet, _) = await CreatePinSignInFactoryAsync(_postgres);
        await using var _ = factory;

        // Act
        var response = await MembersAsync(app, tablet.Token);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the tablet endpoints are public: the tablet token is the only credential");
        var body = await BodyOfAsync(response);
        body["locationId"]!.GetValue<Guid>().ShouldBe(BatelId, "the answer names the tablet's location");
        body["locationName"]!.GetValue<string>().ShouldBe("Batel", "the answer names the tablet's location");
        var members = body["members"]!.AsArray();
        members.Select(m => m!["displayName"]!.GetValue<string>()).ShouldBe(
            new[] { "Bia S.", "Caio S.", "Davi S.", "Kaue S.", "Maria S.", "Nina S." }, customMessage: "members with a PIN and a level at Batel are listed by name");
        members.SelectMany(m => m!.AsObject().Select(p => p.Key)).Distinct().ToList().ShouldBe(
            new[] { "displayName", "userId" }, ignoreOrder: true, customMessage: "no email, phone or full last name leaves the server on a shared screen");
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("cantinadanonna.com.br", Case.Insensitive, customMessage: "no email address is shown");
    }
}
