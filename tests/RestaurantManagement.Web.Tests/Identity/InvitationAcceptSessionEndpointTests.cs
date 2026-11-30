using System.Net;
using System.Net.Http.Json;
using System.IdentityModel.Tokens.Jwt;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Net.Http.Headers;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using RestaurantManagement.Shared.Auth;
using Shouldly;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.LocalizedResponses;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// Accepting an invitation with a new account signs the person in, on a real PostgreSQL database with the real
/// session service. Ana (Owner of Cantina da Nonna) invites Bruno (no account yet) as a Waiter at Batel; Rita already
/// has an account. Trattoria do Sol belongs to another organization.
/// </summary>
public class InvitationAcceptSessionEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string AcceptUrl = "/api/v1/auth/accept-invitation";
    private const string CookieName = "__Secure-refresh_token";
    private const string NativeOrigin = "https://localhost";
    private const string BrunoPhone = "+55 41 99876-5432";

    private readonly PostgresDatabaseFixture _postgres;

    public InvitationAcceptSessionEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private async Task<(TenantApiFactory Tenant, WebApplicationFactory<Program> App)> StartAsync()
    {
        var tenant = await CreateFactoryAsync(_postgres);
        var app = tenant.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISessionService>();
            services.AddScoped<ISessionService, SessionService>();
        }));
        return (tenant, app);
    }

    private static HttpClient NewClient(WebApplicationFactory<Program> app)
        => app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    private static HttpRequestMessage Accept(string token, string? phone = null, string? origin = null, string language = "en")
    {
        var request = Request("POST", AcceptUrl, language,
            new { token, firstName = "Bruno", lastName = "Souza", password = "Senha@Segura9", phoneNumber = phone, termsVersion = "2026-11-01", privacyPolicyVersion = "2026-11-01" });
        if (origin is not null)
            request.Headers.TryAddWithoutValidation("Origin", origin);
        return request;
    }

    private static async Task<int> RefreshTokenCountAsync(WebApplicationFactory<Program> app)
    {
        using var scope = app.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().RefreshTokens.CountAsync();
    }

    private static async Task<bool> AccountExistsAsync(WebApplicationFactory<Program> app, string email)
    {
        using var scope = app.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users.AnyAsync(u => u.Email == email);
    }

    private static SetCookieHeaderValue? RefreshCookieOf(HttpResponseMessage response)
        => response.Headers.TryGetValues(HeaderNames.SetCookie, out var values)
            ? SetCookieHeaderValue.ParseList(values.ToList()).SingleOrDefault(c => c.Name == CookieName)
            : null;

    // Failure first
    [Theory]
    [InlineData("+55 41 ABCD-EFGH")]
    [InlineData("55419987654321098765432")]
    [Trait("Rule", "T184")]
    public async Task AcceptWithNewAccount_InvalidOrTooLongPhoneNumber_Returns400AndJoinsNothing(string phone)
    {
        // Arrange
        var (tenant, app) = await StartAsync();
        await using var _ = tenant;
        await InviteAsync(tenant, AnaId, BrunoEmail, BatelId, new[] { "Waiter" });
        var token = LatestTokenSentTo(tenant, BrunoEmail);

        // Act
        var response = await NewClient(app).SendAsync(Accept(token, phone));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, "an invalid phone number is refused like at registration");
        (await FieldErrorsAsync(response)).ShouldNotBeEmpty("the answer names the broken field");
        (await AccountExistsAsync(app, BrunoEmail)).ShouldBeFalse("nothing is created when the phone number is refused");
        (await RefreshTokenCountAsync(app)).ShouldBe(0, "no session starts for a refused request");
    }

    [Theory]
    [InlineData("pt", "O campo PhoneNumber não é um número de telefone válido.")]
    [InlineData("en", "The PhoneNumber field is not a valid phone number.")]
    [Trait("Rule", "T184")]
    public async Task AcceptWithNewAccount_InvalidPhoneNumber_ReturnsLocalizedPhoneError(string culture, string expected)
    {
        // Arrange
        var (tenant, app) = await StartAsync();
        await using var _ = tenant;
        await InviteAsync(tenant, AnaId, BrunoEmail, BatelId, new[] { "Waiter" });
        var token = LatestTokenSentTo(tenant, BrunoEmail);

        // Act
        var response = await NewClient(app).SendAsync(Accept(token, "+55 41 ABCD-EFGH", language: culture));

        // Assert
        (await FieldErrorsAsync(response)).ShouldContain(expected, "the error is written in the language asked for, as at registration");
    }

    [Fact]
    [Trait("Rule", "T188")]
    public async Task AcceptWithNewAccount_LinkUnknown_Returns400AndStoresNoRefreshToken()
    {
        // Arrange
        var (tenant, app) = await StartAsync();
        await using var _ = tenant;

        // Act
        var response = await NewClient(app).SendAsync(Accept("bGluay1kZS1jb252aXRlLWRlc2NvbmhlY2lkbw"));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, "an unknown link is refused");
        RefreshCookieOf(response).ShouldBeNull("a refused accept sets no refresh cookie");
        (await RefreshTokenCountAsync(app)).ShouldBe(0, "a refused accept stores no refresh token");
    }

    [Fact]
    [Trait("Rule", "T188")]
    public async Task AcceptWithNewAccount_InvitedEmailAlreadyHasAnAccount_Returns400AndStoresNoRefreshToken()
    {
        // Arrange
        var (tenant, app) = await StartAsync();
        await using var _ = tenant;
        await InviteAsync(tenant, AnaId, RitaEmail, BatelId, new[] { "Waiter" });
        var token = LatestTokenSentTo(tenant, RitaEmail);

        // Act
        var response = await NewClient(app).SendAsync(Accept(token));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, "a person with an account is asked to sign in instead");
        RefreshCookieOf(response).ShouldBeNull("a refused accept sets no refresh cookie");
        (await RefreshTokenCountAsync(app)).ShouldBe(0, "a refused accept stores no refresh token");
        (await IsMemberAsync(tenant, CantinaId, RitaId)).ShouldBeFalse("nothing is joined");
    }

    [Fact]
    [Trait("Rule", "T188")]
    public async Task AcceptWithNewAccount_AccountAlreadyMemberOfTheOrganization_Returns400AndStoresNoRefreshToken()
    {
        // Arrange
        var (tenant, app) = await StartAsync();
        await using var _ = tenant;
        await InviteAsync(tenant, AnaId, RitaEmail, BatelId, new[] { "Waiter" });
        var token = LatestTokenSentTo(tenant, RitaEmail);
        await tenant.AddMembershipAsync(RitaId, TenantApiFactory.MemberOf(CantinaId));

        // Act
        var response = await NewClient(app).SendAsync(Accept(token));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, "a person who already belongs is refused");
        RefreshCookieOf(response).ShouldBeNull("a refused accept sets no refresh cookie");
        (await RefreshTokenCountAsync(app)).ShouldBe(0, "a refused accept stores no refresh token");
    }

    [Fact]
    [Trait("Rule", "T189")]
    public async Task AcceptWithNewAccount_SameLinkTwiceAtTheSameMoment_StartsOneSessionAndRefusesTheOtherWithNoToken()
    {
        // Arrange
        var (tenant, app) = await StartAsync();
        await using var _ = tenant;
        await InviteAsync(tenant, AnaId, BrunoEmail, BatelId, new[] { "Waiter" });
        var token = LatestTokenSentTo(tenant, BrunoEmail);

        // Act
        var responses = await Task.WhenAll(NewClient(app).SendAsync(Accept(token)), NewClient(app).SendAsync(Accept(token)));

        // Assert
        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1, "a link starts one session, even when used twice at the same moment");
        var refused = responses.Single(r => r.StatusCode != HttpStatusCode.OK);
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest, "the other request gets the generic refusal");
        RefreshCookieOf(refused).ShouldBeNull("the refused request gets no refresh cookie");
        (await RefreshTokenCountAsync(app)).ShouldBe(1, "only the accepted request stored a refresh token");
    }

    [Fact]
    [Trait("Rule", "T185")]
    public async Task AcceptWithNewAccount_FromTheWeb_Returns200WithTokenForTheInvitationsOrganizationAndCookie()
    {
        // Arrange
        var (tenant, app) = await StartAsync();
        await using var _ = tenant;
        await InviteAsync(tenant, AnaId, BrunoEmail, BatelId, new[] { "Waiter" });
        var token = LatestTokenSentTo(tenant, BrunoEmail);

        // Act
        var response = await NewClient(app).SendAsync(Accept(token, BrunoPhone));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "accepting signs the person in instead of answering with no content");
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        body["email"]!.GetValue<string>().ShouldBe(BrunoEmail);
        body["refreshToken"].ShouldBeNull("for the web the refresh token is only in the cookie, as at login");
        var organizationClaim = new JwtSecurityTokenHandler().ReadJwtToken(body["token"]!.GetValue<string>()).Claims
            .Single(c => c.Type == AppClaimTypes.OrganizationId).Value;
        organizationClaim.ShouldBe(CantinaId.ToString(), "the session is for the organization that invited");
        var cookie = RefreshCookieOf(response);
        cookie.ShouldNotBeNull("the web gets the refresh token in the cookie");
        cookie!.HttpOnly.ShouldBeTrue("the refresh cookie is HttpOnly");
        cookie.Secure.ShouldBeTrue("the refresh cookie is Secure");
        cookie.SameSite.ShouldBe(SameSiteMode.Strict, "the refresh cookie is SameSite=Strict");
        cookie.Path.ToString().ShouldBe("/api/v1/auth", "the refresh cookie is only sent to the auth path");
        (await RefreshTokenCountAsync(app)).ShouldBe(1, "accepting starts exactly one session, so one refresh token is stored");
    }

    [Fact]
    [Trait("Rule", "T183")]
    public async Task AcceptWithNewAccount_PhoneNumberGiven_StoresItOnTheNewAccount()
    {
        // Arrange
        var (tenant, app) = await StartAsync();
        await using var _ = tenant;
        await InviteAsync(tenant, AnaId, BrunoEmail, BatelId, new[] { "Waiter" });
        var token = LatestTokenSentTo(tenant, BrunoEmail);

        // Act
        var response = await NewClient(app).SendAsync(Accept(token, BrunoPhone));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var scope = app.Services.CreateScope();
        var bruno = await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users.SingleAsync(u => u.Email == BrunoEmail);
        bruno.PhoneNumber.ShouldBe(BrunoPhone, "the phone number given while accepting is stored");
    }

    [Fact]
    [Trait("Rule", "T186")]
    public async Task AcceptWithNewAccount_FromANativeApp_ReturnsRefreshTokenAndExpiryInBodyAndSetsNoCookie()
    {
        // Arrange
        var (tenant, app) = await StartAsync();
        await using var _ = tenant;
        await InviteAsync(tenant, AnaId, BrunoEmail, BatelId, new[] { "Waiter" });
        var token = LatestTokenSentTo(tenant, BrunoEmail);

        // Act
        var response = await NewClient(app).SendAsync(Accept(token, origin: NativeOrigin));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        body["refreshToken"]?.GetValue<string>().ShouldNotBeNullOrEmpty("a native app gets the refresh token in the body");
        body["refreshTokenExpiresAt"].ShouldNotBeNull("a native app gets the refresh token expiry in the body");
        RefreshCookieOf(response).ShouldBeNull("a native app origin gets no cookie");
    }

    [Fact]
    [Trait("Rule", "T187")]
    public async Task AcceptWithNewAccount_NewSession_GivesNotFoundOnALocationOfAnotherOrganization()
    {
        // Arrange
        var (tenant, app) = await StartAsync();
        await using var _ = tenant;
        await InviteAsync(tenant, AnaId, BrunoEmail, BatelId, new[] { "Waiter" });
        var token = LatestTokenSentTo(tenant, BrunoEmail);
        var accepted = await NewClient(app).SendAsync(Accept(token));
        var access = JsonNode.Parse(await accepted.Content.ReadAsStringAsync())!["token"]!.GetValue<string>();
        var client = NewClient(app);
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", access);

        // Act
        var other = await client.GetAsync($"/api/v1/menus/location/{CentroId}");
        var own = await client.GetAsync($"/api/v1/menus/location/{BatelId}");

        // Assert
        own.StatusCode.ShouldBe(HttpStatusCode.OK, "the same token reaches the invitation's own location, so the 404 below is about tenancy, not a bad token or route");
        other.StatusCode.ShouldBe(HttpStatusCode.NotFound, "the session reaches only the invitation's organization; another organization's location does not exist for it");
    }
}
