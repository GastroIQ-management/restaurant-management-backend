using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Services.Registration;
using RestaurantManagement.Shared.Services.Email;
using Shouldly;
using Xunit;
using static RestaurantManagement.Web.Tests.LocalizedResponses;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// POST api/v1/auth/register on a real PostgreSQL database with the real registration service: the person must
/// accept the Terms of use and the Privacy policy, and the proof is stored.
/// </summary>
public class RegisterConsentEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string Email = "ana@cantinadanonna.com.br";

    private readonly PostgresDatabaseFixture _postgres;

    public RegisterConsentEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private static Dictionary<string, object?> Body() => new()
    {
        ["email"] = Email,
        ["password"] = "Massa@Fresca2026",
        ["firstName"] = "Ana",
        ["lastName"] = "Souza",
        ["termsVersion"] = "2026-11-01",
        ["privacyPolicyVersion"] = "2026-09-15"
    };

    private async Task<(TenantApiFactory Tenant, HttpClient Client, Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> App)> StartAsync()
    {
        var tenant = await TenantApiFactory.CreateAsync(_postgres);
        var app = tenant.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IRegistrationService>();
            services.AddScoped<IRegistrationService, RegistrationService>();
        }));
        return (tenant, app.CreateClient(), app);
    }

    // Failure first
    [Theory]
    [InlineData("termsVersion", null, "TermsVersion")]
    [InlineData("termsVersion", "   ", "TermsVersion")]
    [InlineData("privacyPolicyVersion", null, "PrivacyPolicyVersion")]
    [InlineData("privacyPolicyVersion", "   ", "PrivacyPolicyVersion")]
    [InlineData("termsVersion", "vvvvvvvvvvvvvvvvvvvvv", "TermsVersion")]
    [InlineData("privacyPolicyVersion", "vvvvvvvvvvvvvvvvvvvvv", "PrivacyPolicyVersion")]
    [Trait("Rule", "R20")]
    public async Task Register_VersionMissingBlankOrOver20Characters_Returns400AndCreatesNoUserAndSendsNoEmail(string jsonField, string? value, string errorField)
    {
        // Arrange
        var (tenant, client, app) = await StartAsync();
        await using var _ = tenant;
        var body = Body();
        body[jsonField] = value;

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", body);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, "registering without accepting both documents is refused");
        (await FieldErrorsAsync(response, errorField)).ShouldNotBeEmpty("the answer names the missing document version");
        using var scope = app.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users.AnyAsync(u => u.Email == Email))
            .ShouldBeFalse("no account is created without consent");
        await tenant.EmailService.DidNotReceiveWithAnyArgs().SendVerificationEmailAsync(default!, default!, default!, default, default!);
    }

    [Fact]
    [Trait("Rule", "R21")]
    public async Task Register_BodyCarriesTimeAndAddressFields_StoresTheServersTimeAndTheConnectionsAddress()
    {
        // Arrange
        var (tenant, client, app) = await StartAsync();
        await using var _ = tenant;
        var body = Body();
        body["acceptedAt"] = "2001-01-01T00:00:00Z";
        body["ipAddress"] = "6.6.6.6";
        body["userId"] = Guid.NewGuid();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/register") { Content = JsonContent.Create(body) };
        request.Headers.Add(TestRemoteIpStartupFilter.RemoteIpHeader, "203.0.113.20");
        var before = DateTime.UtcNow.AddMinutes(-1);

        // Act
        var response = await client.SendAsync(request);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "a valid registration is accepted even with extra fields");
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var user = await db.Users.SingleAsync(u => u.Email == Email);
        var rows = await db.UserConsents.ToListAsync();
        rows.Count.ShouldBe(2, "registering stores one consent row per document");
        rows.ShouldAllBe(c => c.UserId == user.Id, "the rows belong to the new user, never to an ID sent in the body");
        rows.ShouldAllBe(c => c.IpAddress == "203.0.113.20", "the address comes from the connection, never from the body");
        rows.ShouldAllBe(c => c.AcceptedAt >= before, "the time is the server's, never one sent in the body");
        rows.Single(c => c.Document == "terms").Version.ShouldBe("2026-11-01", "the terms row holds the version sent");
        rows.Single(c => c.Document == "privacy_policy").Version.ShouldBe("2026-09-15", "the privacy policy row holds the version sent");
    }
}
