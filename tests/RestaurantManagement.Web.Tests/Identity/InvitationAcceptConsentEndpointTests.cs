using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using Shouldly;
using Xunit;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.LocalizedResponses;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// POST api/v1/auth/accept-invitation on a real PostgreSQL database with the real session service: a person without an
/// account gives the same consent proof as at registration. Ana (Owner of Cantina da Nonna) invites Bruno as a Waiter at Batel.
/// </summary>
public class InvitationAcceptConsentEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string AcceptUrl = "/api/v1/auth/accept-invitation";

    private readonly PostgresDatabaseFixture _postgres;

    public InvitationAcceptConsentEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private async Task<(TenantApiFactory Tenant, WebApplicationFactory<Program> App, string Token)> StartAsync()
    {
        var tenant = await CreateFactoryAsync(_postgres);
        var app = tenant.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISessionService>();
            services.AddScoped<ISessionService, SessionService>();
        }));
        await InviteAsync(tenant, AnaId, BrunoEmail, BatelId, new[] { "Waiter" });
        return (tenant, app, LatestTokenSentTo(tenant, BrunoEmail));
    }

    private static Dictionary<string, object?> Body(string token) => new()
    {
        ["token"] = token,
        ["firstName"] = "Bruno",
        ["lastName"] = "Souza",
        ["password"] = "Senha@Segura9",
        ["termsVersion"] = "2026-11-01",
        ["privacyPolicyVersion"] = "2026-09-15"
    };

    private static async Task<List<RestaurantManagement.Modules.Identity.Entities.Users.UserConsent>> ConsentsAsync(WebApplicationFactory<Program> app)
    {
        using var scope = app.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().UserConsents.ToListAsync();
    }

    // Failure first
    [Theory]
    [InlineData("termsVersion", null, "TermsVersion")]
    [InlineData("termsVersion", "   ", "TermsVersion")]
    [InlineData("privacyPolicyVersion", null, "PrivacyPolicyVersion")]
    [InlineData("privacyPolicyVersion", "   ", "PrivacyPolicyVersion")]
    [InlineData("termsVersion", "vvvvvvvvvvvvvvvvvvvvv", "TermsVersion")]
    [InlineData("privacyPolicyVersion", "vvvvvvvvvvvvvvvvvvvvv", "PrivacyPolicyVersion")]
    [Trait("Rule", "T192")]
    public async Task AcceptWithNewAccount_VersionMissingBlankOrOver20Characters_Returns400CreatesNothingAndKeepsTheLinkUsable(string jsonField, string? value, string errorField)
    {
        // Arrange
        var (tenant, app, token) = await StartAsync();
        await using var _ = tenant;
        var body = Body(token);
        body[jsonField] = value;

        // Act
        var refused = await app.CreateClient().PostAsJsonAsync(AcceptUrl, body);
        var retried = await app.CreateClient().PostAsJsonAsync(AcceptUrl, Body(token));

        // Assert
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest, "accepting without both document versions is refused");
        (await FieldErrorsAsync(refused, errorField)).ShouldNotBeEmpty("the answer names the missing document version");
        retried.StatusCode.ShouldBe(HttpStatusCode.OK, "the refused request did not use up the link");
        (await ConsentsAsync(app)).Count.ShouldBe(2, "only the accepted request stored consent: the refused one stored none");
    }

    [Fact]
    [Trait("Rule", "T190")]
    public async Task AcceptWithNewAccount_ValidLink_StoresTheConsentRowsForTheNewUserWithTheConnectionsAddress()
    {
        // Arrange
        var (tenant, app, token) = await StartAsync();
        await using var _ = tenant;
        var request = new HttpRequestMessage(HttpMethod.Post, AcceptUrl) { Content = JsonContent.Create(Body(token)) };
        request.Headers.Add(TestRemoteIpStartupFilter.RemoteIpHeader, "203.0.113.20");

        // Act
        var response = await app.CreateClient().SendAsync(request);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var scope = app.Services.CreateScope();
        var bruno = await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users.SingleAsync(u => u.Email == BrunoEmail);
        var rows = await ConsentsAsync(app);
        rows.Count.ShouldBe(2, "an invited person gives one consent row per document");
        rows.ShouldAllBe(c => c.UserId == bruno.Id, "the rows belong to the new user");
        rows.ShouldAllBe(c => c.IpAddress == "203.0.113.20", "the address comes from the connection");
        rows.Single(c => c.Document == "terms").Version.ShouldBe("2026-11-01");
        rows.Single(c => c.Document == "privacy_policy").Version.ShouldBe("2026-09-15");
    }

    [Fact]
    [Trait("Rule", "T193")]
    public async Task AcceptWithNewAccount_SameLinkTwiceAtTheSameMoment_StoresOneSetOfConsentRows()
    {
        // Arrange
        var (tenant, app, token) = await StartAsync();
        await using var _ = tenant;

        // Act
        var responses = await Task.WhenAll(
            app.CreateClient().PostAsJsonAsync(AcceptUrl, Body(token)), app.CreateClient().PostAsJsonAsync(AcceptUrl, Body(token)));

        // Assert
        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1, "a link joins once, even when used twice at the same moment");
        (await ConsentsAsync(app)).Count.ShouldBe(2, "the refused request stores no consent row");
    }
}
