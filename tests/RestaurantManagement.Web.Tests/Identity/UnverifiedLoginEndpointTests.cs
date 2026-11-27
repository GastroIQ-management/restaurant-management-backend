using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Entities.Users;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using Shouldly;
using Xunit;
using static RestaurantManagement.Web.Tests.LocalizedResponses;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// POST api/v1/auth/login end to end on PostgreSQL with the real session service: an account whose email is
/// not verified, with the right password, is told to verify (403) and is given no session.
/// </summary>
public class UnverifiedLoginEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string LoginUrl = "/api/v1/auth/login";
    private const string Email = "marina@cantinadanonna.com.br";
    private const string Password = "Massa@Fresca2026";

    private readonly PostgresDatabaseFixture _postgres;

    public UnverifiedLoginEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private static async Task<(WebApplicationFactory<Program> App, TenantApiFactory Tenant)> StartAsync(PostgresDatabaseFixture postgres)
    {
        var tenant = await TenantApiFactory.CreateAsync(postgres);
        var app = tenant.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISessionService>();
            services.AddScoped<ISessionService, SessionService>();
        }));

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        db.Users.Add(new User
        {
            Email = Email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password, 4),
            FirstName = "Marina",
            LastName = "Souza",
            IsVerified = false
        });
        await db.SaveChangesAsync();
        return (app, tenant);
    }

    // Scenario 5
    [Theory]
    [InlineData("en", "Verify your email to sign in.")]
    [InlineData("pt", "Verifique seu e-mail para entrar.")]
    [InlineData("fr", "Vérifiez votre courriel pour vous connecter.")]
    [Trait("Rule", "L43")]
    public async Task Login_UnverifiedAccountCorrectPassword_Answers403WithCodeAndTranslatedMessage(string culture, string expectedTitle)
    {
        // Arrange
        var (app, tenant) = await StartAsync(_postgres);
        await using var _ = tenant;
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        // Act
        var response = await client.SendAsync(Request("POST", LoginUrl, culture, new { email = Email, password = Password }));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "the owner is sent back to the verify step, not told the password is wrong");
        (await CodeAsync(response)).ShouldBe("auth.email_not_verified", "the app relies on this stable code");
        (await MessageAsync(response)).ShouldBe(expectedTitle, "the message is written in the language the person asked for");
    }

    // Scenario 6
    [Fact]
    [Trait("Rule", "L44")]
    public async Task Login_UnverifiedAccountCorrectPassword_SetsNoCookieAndReturnsNoToken()
    {
        // Arrange
        var (app, tenant) = await StartAsync(_postgres);
        await using var _ = tenant;
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        // Act
        var response = await client.PostAsJsonAsync(LoginUrl, new { email = Email, password = Password });

        // Assert
        response.Headers.Contains("Set-Cookie").ShouldBeFalse("no refresh cookie is set for an unverified account");
        var body = await response.Content.ReadAsStringAsync();
        body.ShouldNotContain("accessToken", Case.Insensitive, "no access token is returned for an unverified account");
        body.ShouldNotContain("refreshToken", Case.Insensitive, "no refresh token is returned for an unverified account");
    }
}
