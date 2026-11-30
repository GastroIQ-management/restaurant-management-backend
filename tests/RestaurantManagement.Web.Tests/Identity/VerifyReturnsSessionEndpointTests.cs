using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Net.Http.Headers;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Entities.Registration;
using RestaurantManagement.Modules.Identity.Entities.Users;
using RestaurantManagement.Modules.Identity.Services.Registration;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using RestaurantManagement.Shared.Auth;
using Shouldly;
using static RestaurantManagement.Web.Tests.LocalizedResponses;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// POST api/v1/auth/verify signs the owner in, on a real PostgreSQL database with the real verification and session
/// services. Maria Souza registered minutes ago and has not verified her email; she belongs to no organization yet.
/// </summary>
public class VerifyReturnsSessionEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string VerifyUrl = "/api/v1/auth/verify";
    private const string CookieName = "__Secure-refresh_token";
    private const string NativeOrigin = "https://localhost";
    private const string MariaEmail = "maria.souza@cantina.com.br";
    private const string MariaCode = "482913";

    private static readonly Guid MariaId = Guid.Parse("66666666-ffff-4fff-8fff-00000000000f");

    private readonly PostgresDatabaseFixture _postgres;

    public VerifyReturnsSessionEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private async Task<(TenantApiFactory Tenant, WebApplicationFactory<Program> App)> StartAsync(
        bool isActive = true, DateTime? lockedUntil = null, DateTime? codeExpiresAt = null)
    {
        var tenant = await TenantApiFactory.CreateAsync(_postgres);
        var app = tenant.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISessionService>();
            services.AddScoped<ISessionService, SessionService>();
            services.RemoveAll<IVerificationService>();
            services.AddScoped<IVerificationService, VerificationService>();
        }));

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        db.Users.Add(new User
        {
            Id = MariaId,
            Email = MariaEmail,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Feijoada#2026"),
            FirstName = "Maria",
            LastName = "Souza",
            IsVerified = false,
            IsActive = isActive,
            VerificationLockedUntil = lockedUntil
        });
        db.UserVerificationCodes.Add(new UserVerificationCode
        {
            UserId = MariaId,
            CodeHash = scope.ServiceProvider.GetRequiredService<IVerificationCodeHasher>().ComputeHash(MariaId, MariaCode),
            ExpiresAt = codeExpiresAt ?? DateTime.UtcNow.AddMinutes(10),
            IsUsed = false
        });
        await db.SaveChangesAsync();
        return (tenant, app);
    }

    private static HttpClient NewClient(WebApplicationFactory<Program> app)
        => app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    private static HttpRequestMessage Verify(string email = MariaEmail, string code = MariaCode, string? origin = null)
    {
        var request = Request("POST", VerifyUrl, "en", new { email, code });
        if (origin is not null)
            request.Headers.TryAddWithoutValidation("Origin", origin);
        return request;
    }

    private static async Task<int> RefreshTokenCountAsync(WebApplicationFactory<Program> app)
    {
        using var scope = app.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().RefreshTokens.CountAsync();
    }

    private static async Task<bool> MariaIsVerifiedAsync(WebApplicationFactory<Program> app)
    {
        using var scope = app.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users.SingleAsync(u => u.Id == MariaId)).IsVerified;
    }

    private static SetCookieHeaderValue? RefreshCookieOf(HttpResponseMessage response)
        => response.Headers.TryGetValues(HeaderNames.SetCookie, out var values)
            ? SetCookieHeaderValue.ParseList(values.ToList()).SingleOrDefault(c => c.Name == CookieName)
            : null;

    // Failure first
    [Theory]
    [InlineData(MariaEmail, "000000")]
    [InlineData("ninguem@cantina.com.br", MariaCode)]
    [Trait("Rule", "V15")]
    public async Task Verify_WrongCodeOrUnknownEmail_Returns401InvalidCodeAndStoresNoRefreshToken(string email, string code)
    {
        // Arrange
        var (tenant, app) = await StartAsync();
        await using var _ = tenant;

        // Act
        var response = await NewClient(app).SendAsync(Verify(email, code));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "a wrong code or unknown email keeps today's one 401");
        (await CodeAsync(response)).ShouldBe("auth.invalid_code", "the refusal keeps today's code");
        RefreshCookieOf(response).ShouldBeNull("a refused verification sets no refresh cookie");
        (await RefreshTokenCountAsync(app)).ShouldBe(0, "a refused verification starts no session");
    }

    [Fact]
    [Trait("Rule", "V15")]
    public async Task Verify_ExpiredCode_Returns401AndStoresNoRefreshToken()
    {
        // Arrange
        var (tenant, app) = await StartAsync(codeExpiresAt: DateTime.UtcNow.AddMinutes(-1));
        await using var _ = tenant;

        // Act
        var response = await NewClient(app).SendAsync(Verify());

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "an expired code is refused");
        (await RefreshTokenCountAsync(app)).ShouldBe(0, "a refused verification starts no session");
        (await MariaIsVerifiedAsync(app)).ShouldBeFalse("an expired code does not verify the account");
    }

    [Fact]
    [Trait("Rule", "V15")]
    public async Task Verify_LockedAccountWithCorrectCode_Returns401AndStoresNoRefreshToken()
    {
        // Arrange
        var (tenant, app) = await StartAsync(lockedUntil: DateTime.UtcNow.AddMinutes(10));
        await using var _ = tenant;

        // Act
        var response = await NewClient(app).SendAsync(Verify());

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "a locked account gets the same 401 as a wrong code");
        (await RefreshTokenCountAsync(app)).ShouldBe(0, "a locked verification starts no session");
        (await MariaIsVerifiedAsync(app)).ShouldBeFalse("a locked account stays unverified");
    }

    [Fact]
    [Trait("Rule", "V8")]
    [Trait("Rule", "V17")]
    public async Task Verify_SameCodeTwice_SecondIs401AndStartsNoSecondSession()
    {
        // Arrange
        var (tenant, app) = await StartAsync();
        await using var _ = tenant;
        var first = await NewClient(app).SendAsync(Verify());

        // Act
        var second = await NewClient(app).SendAsync(Verify());

        // Assert
        first.StatusCode.ShouldBe(HttpStatusCode.OK, "the first use of the code signs Maria in");
        second.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "a used code is refused");
        RefreshCookieOf(second).ShouldBeNull("the refused second use sets no cookie");
        (await RefreshTokenCountAsync(app)).ShouldBe(1, "only the first use started a session");
    }

    [Fact]
    [Trait("Rule", "V16")]
    public async Task Verify_DeactivatedAccountWithCorrectCode_VerifiesButAnswers401WithNoToken()
    {
        // Arrange
        var (tenant, app) = await StartAsync(isActive: false);
        await using var _ = tenant;

        // Act
        var response = await NewClient(app).SendAsync(Verify());

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "a deactivated account gets no session, as at login");
        RefreshCookieOf(response).ShouldBeNull("a deactivated account gets no cookie");
        (await RefreshTokenCountAsync(app)).ShouldBe(0, "a deactivated account starts no session");
        (await MariaIsVerifiedAsync(app)).ShouldBeTrue("the email is still verified");
    }

    [Fact]
    [Trait("Rule", "V13")]
    public async Task Verify_CorrectCodeFromTheWeb_Returns200WithTheLoginBodyAndNoOrganization()
    {
        // Arrange
        var (tenant, app) = await StartAsync();
        await using var _ = tenant;

        // Act
        var response = await NewClient(app).SendAsync(Verify());

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "a correct code signs the owner in");
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        body["email"]!.GetValue<string>().ShouldBe(MariaEmail, "the answer has the login shape");
        body["refreshToken"].ShouldBeNull("for the web the refresh token is only in the cookie");
        new JwtSecurityTokenHandler().ReadJwtToken(body["token"]!.GetValue<string>()).Claims
            .Any(c => c.Type == AppClaimTypes.OrganizationId).ShouldBeFalse("the owner has no organization yet, so the token has no organization claim");
        body["organizations"]!.AsArray().ShouldBeEmpty("there are no organizations to choose from yet");
        (await RefreshTokenCountAsync(app)).ShouldBe(1, "verifying starts exactly one session");
        (await MariaIsVerifiedAsync(app)).ShouldBeTrue("the email is verified");
    }

    [Fact]
    [Trait("Rule", "V13")]
    public async Task Verify_CorrectCodeFromTheWeb_SetsTheRefreshCookieWithTheLoginFlags()
    {
        // Arrange
        var (tenant, app) = await StartAsync();
        await using var _ = tenant;

        // Act
        var response = await NewClient(app).SendAsync(Verify());

        // Assert
        var cookie = RefreshCookieOf(response);
        cookie.ShouldNotBeNull("the web gets the refresh token in the cookie");
        cookie!.HttpOnly.ShouldBeTrue("the refresh cookie is HttpOnly");
        cookie.Secure.ShouldBeTrue("the refresh cookie is Secure");
        cookie.SameSite.ShouldBe(SameSiteMode.Strict, "the refresh cookie is SameSite=Strict");
        cookie.Path.ToString().ShouldBe("/api/v1/auth", "the refresh cookie is only sent to the auth path");
    }

    [Fact]
    [Trait("Rule", "V14")]
    public async Task Verify_CorrectCodeFromANativeApp_ReturnsRefreshTokenAndExpiryInBodyAndSetsNoCookie()
    {
        // Arrange
        var (tenant, app) = await StartAsync();
        await using var _ = tenant;

        // Act
        var response = await NewClient(app).SendAsync(Verify(origin: NativeOrigin));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "a correct code from a native app signs the owner in");
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        body["refreshToken"]?.GetValue<string>().ShouldNotBeNullOrEmpty("a native app gets the refresh token in the body");
        body["refreshTokenExpiresAt"].ShouldNotBeNull("a native app gets the refresh token expiry in the body");
        RefreshCookieOf(response).ShouldBeNull("a native app origin gets no cookie");
    }
}
