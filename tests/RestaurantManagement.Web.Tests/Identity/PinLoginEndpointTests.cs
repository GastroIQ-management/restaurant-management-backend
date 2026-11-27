using System.IdentityModel.Tokens.Jwt;
using System.Net;
using Shouldly;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.LocalizedResponses;
using static RestaurantManagement.Web.Tests.MemberPinWebSupport;
using static RestaurantManagement.Web.Tests.PinSignInWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// <c>POST api/v1/auth/pin/login</c> on a real PostgreSQL database (plan 2026-11-26-pin-sign-in, T2), with the tablet's token and no
/// sign-in, and the real session service. The counting rules are proven in the module's unit tests; here only HTTP, the stored lock
/// columns and the real tenant data. See <see cref="PinSignInWebSupport"/>.
/// </summary>
public class PinLoginEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private readonly PostgresDatabaseFixture _postgres;

    public PinLoginEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private static string? Claim(string accessToken, string type)
        => new JwtSecurityTokenHandler().ReadJwtToken(accessToken).Claims.SingleOrDefault(c => c.Type == type)?.Value;

    // Failure first
    [Theory]
    [InlineData("""{"userId":"00000000-0000-0000-0000-000000000000","pin":"4821"}""")]
    [InlineData("""{"userId":"88888888-0000-4000-8000-0000000000a3","pin":""}""")]
    [InlineData("""{"userId":"88888888-0000-4000-8000-0000000000a3"}""")]
    [Trait("Rule", "T296")]
    public async Task Login_EmptyUserIdOrEmptyOrMissingPin_Returns400(string json)
    {
        // Arrange
        var (factory, app, tablet, _) = await CreatePinSignInFactoryAsync(_postgres);
        await using var _ = factory;

        // Act
        var response = await RawLoginAsync(app, tablet.Token, json);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, "a body with no member or no PIN is invalid input, not a wrong PIN");
        (await StoredRefreshTokenCountAsync(factory)).ShouldBe(0, "an invalid request starts no session");
    }

    [Fact]
    [Trait("Rule", "T296")]
    public async Task Login_FiveRequestsWithAnEmptyPin_AreNotCountedSoTheRightPinStillSignsIn()
    {
        // Arrange
        var (factory, app, tablet, _) = await CreatePinSignInFactoryAsync(_postgres);
        await using var _ = factory;
        var emptyPin = $$"""{"userId":"{{DaviId}}","pin":""}""";
        for (var attempt = 0; attempt < 5; attempt++)
            (await RawLoginAsync(app, tablet.Token, emptyPin)).Dispose();

        // Act
        var response = await LoginAsync(app, tablet.Token, DaviId, Pin);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "invalid input is rejected before any PIN is checked, so it never counts as a wrong PIN");
    }

    [Fact]
    [Trait("Rule", "T297")]
    public async Task Login_PinOverFourCharacters_Returns400AndIsNotCounted()
    {
        // Arrange
        var (factory, app, tablet, _) = await CreatePinSignInFactoryAsync(_postgres);
        await using var _ = factory;
        var longPin = $$"""{"userId":"{{DaviId}}","pin":"48211"}""";
        var first = await RawLoginAsync(app, tablet.Token, longPin);
        for (var attempt = 0; attempt < 5; attempt++)
            (await RawLoginAsync(app, tablet.Token, longPin)).Dispose();

        // Act
        var response = await LoginAsync(app, tablet.Token, DaviId, Pin);

        // Assert
        first.StatusCode.ShouldBe(HttpStatusCode.BadRequest, "a PIN over 4 characters is invalid input, not a wrong PIN");
        (await FieldErrorsAsync(first)).ShouldContain(m => m.Contains("maximum of 4 characters"), "the message is the translated length message, not a raw key");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "six over-long PINs are never counted, so the right PIN still signs in");
    }

    [Fact]
    [Trait("Rule", "T291")]
    public async Task Login_UnknownMemberAndWrongPinOfARealMember_Answer401WithTheSameBody()
    {
        // Arrange
        var (factory, app, tablet, _) = await CreatePinSignInFactoryAsync(_postgres);
        await using var _ = factory;

        // Act
        var unknown = await LoginAsync(app, tablet.Token, Guid.NewGuid(), Pin);
        var wrongPin = await LoginAsync(app, tablet.Token, DaviId, WrongPin);

        // Assert
        unknown.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "an unknown member is refused");
        wrongPin.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "a wrong PIN is refused");
        (await CodeAsync(unknown)).ShouldBe("auth.invalid_pin", "the refusal is one code");
        (await ProblemWithoutTraceIdAsync(unknown)).ShouldBe(await ProblemWithoutTraceIdAsync(wrongPin),
            "the two refusals have the same body, so the answer never tells which members exist");
    }

    [Fact]
    [Trait("Rule", "T292")]
    public async Task Login_FiveWrongPinsOnTheDatabase_RefusesTheRightPinAndStoresNoRefreshToken()
    {
        // Arrange
        var (factory, app, tablet, _) = await CreatePinSignInFactoryAsync(_postgres);
        await using var _ = factory;
        await WrongPinsAsync(app, tablet.Token, DaviId, 5);

        // Act
        var response = await LoginAsync(app, tablet.Token, DaviId, Pin);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "the fifth wrong PIN locks the member for 15 minutes");
        (await CodeAsync(response)).ShouldBe("auth.invalid_pin", "a locked member looks like a wrong PIN");
        (await StoredRefreshTokenCountAsync(factory)).ShouldBe(0, "a refused sign-in stores no refresh token");
    }

    [Fact]
    [Trait("Rule", "T293")]
    public async Task Login_TwentyWrongPinsAcrossMembersOnTheDatabase_LocksThatTabletButNotTheOther()
    {
        // Arrange
        var (factory, app, first, second) = await CreatePinSignInFactoryAsync(_postgres);
        await using var _ = factory;
        foreach (var userId in FiveMembers)
            await WrongPinsAsync(app, first.Token, userId, 4);

        // Act
        var onLocked = await LoginAsync(app, first.Token, MariaId, Pin);
        var onOther = await LoginAsync(app, second.Token, MariaId, Pin);

        // Assert
        onLocked.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "twenty wrong PINs lock the tablet, whoever signs in");
        onOther.StatusCode.ShouldBe(HttpStatusCode.OK, "another tablet still works");
    }

    [Fact]
    [Trait("Rule", "T294")]
    public async Task Login_MemberOfAnotherOrganizationWithTheRightPin_Returns401InvalidPin()
    {
        // Arrange
        var (factory, app, tablet, _) = await CreatePinSignInFactoryAsync(_postgres);
        await using var _ = factory;

        // Act
        var response = await LoginAsync(app, tablet.Token, PaoloId, Pin);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "Paolo's PIN belongs to Trattoria do Sol and opens nothing at Cantina da Nonna");
        (await CodeAsync(response)).ShouldBe("auth.invalid_pin", "the refusal is the same as for any wrong PIN");
        (await StoredRefreshTokenCountAsync(factory)).ShouldBe(0, "a refused sign-in stores no refresh token");
    }

    // Happy path
    [Fact]
    [Trait("Rule", "T290")]
    public async Task Login_RightPin_Returns200WithTheLocationATokenBoundToItAndTheRefreshTokenOnlyInTheCookie()
    {
        // Arrange
        var (factory, app, tablet, _) = await CreatePinSignInFactoryAsync(_postgres);
        await using var _ = factory;

        // Act
        var response = await LoginAsync(app, tablet.Token, DaviId, Pin);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the right PIN signs the member in");
        var body = await BodyOfAsync(response);
        body["locationId"]!.GetValue<Guid>().ShouldBe(BatelId, "the answer names the tablet's location");
        body["userId"]!.GetValue<Guid>().ShouldBe(DaviId, "the answer is the login shape for the member");
        var token = body["token"]!.GetValue<string>();
        (Claim(token, "org_id"), Claim(token, "loc_id")).ShouldBe((CantinaId.ToString(), BatelId.ToString()),
            "the access token is for the tablet's organization and location only");
        body.ContainsKey("refreshToken").ShouldBeFalse("a web client gets the refresh token only in the cookie");
        response.Headers.GetValues("Set-Cookie").ShouldContain(c => c.StartsWith("__Secure-refresh_token="), "the refresh token travels in the cookie");
        (await StoredRefreshTokenCountAsync(factory)).ShouldBe(1, "one refresh token is stored for the new session");
    }
}
