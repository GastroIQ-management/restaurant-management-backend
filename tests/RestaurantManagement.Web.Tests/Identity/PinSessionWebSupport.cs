using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using static RestaurantManagement.Web.Tests.DeviceWebSupport;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.MemberPinWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// The world of the PIN session endpoint tests (plan 2026-11-26-pin-session-tokens), on top of <see cref="DeviceWebSupport"/>:
/// Davi (Waiter at Batel, Menus = Read) has a PIN, and Ana (Owner) has enrolled the tablets. Nothing signs in with a PIN
/// over HTTP yet, so the session is started through the session service, exactly as the sign-in slice will.
/// </summary>
internal static class PinSessionWebSupport
{
    private const string RefreshUrl = "/api/v1/auth/refresh";
    private const string CookieName = "__Secure-refresh_token";

    public static readonly ClientInfo Tablet = new() { DeviceDescription = "Mozilla/5.0 (iPad; CPU OS 17_4 like Mac OS X) Safari/604.1", IpAddress = "203.0.113.10" };

    /// <summary>
    /// The device endpoint world with Davi holding a PIN. The test host replaces the session service substitute of the
    /// factory with the real one, so a refresh runs the real rules; <c>App</c> serves the refresh, <c>Factory</c> signs Ana in.
    /// </summary>
    public static async Task<(TenantApiFactory Factory, WebApplicationFactory<Program> App)> CreatePinSessionFactoryAsync(PostgresDatabaseFixture postgres)
    {
        var factory = await CreateDeviceFactoryAsync(postgres);
        await HavePinAsync(factory, CantinaId, DaviId);
        var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISessionService>();
            services.AddScoped<ISessionService, SessionService>();
        }));
        return (factory, app);
    }

    public static async Task<SessionResult> StartPinSessionAsync(WebApplicationFactory<Program> app, Guid deviceId, Guid locationId)
    {
        using var scope = app.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISessionService>()
            .StartPinSessionAsync(DaviId, CantinaId, locationId, deviceId, Tablet);
    }

    public static async Task<string> StartPasswordSessionAsync(WebApplicationFactory<Program> app)
    {
        using var scope = app.Services.CreateScope();
        var issued = await scope.ServiceProvider.GetRequiredService<IRefreshTokenService>()
            .IssueAsync(DaviId, CantinaId, Tablet.DeviceDescription, Tablet.IpAddress);
        return issued.Token;
    }

    /// <summary>A web refresh: the refresh token travels in the cookie.</summary>
    public static Task<HttpResponseMessage> RefreshAsync(WebApplicationFactory<Program> app, string refreshToken)
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var request = new HttpRequestMessage(HttpMethod.Post, RefreshUrl);
        request.Headers.Add("Cookie", $"{CookieName}={refreshToken}");
        return client.SendAsync(request);
    }

    public static async Task<JsonObject> BodyAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<JsonObject>())!;
}
