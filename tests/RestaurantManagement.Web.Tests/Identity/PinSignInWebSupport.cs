using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RestaurantManagement.Modules.Identity.Data;
using static RestaurantManagement.Web.Tests.DeviceWebSupport;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.MemberPinWebSupport;
using static RestaurantManagement.Web.Tests.PinSessionWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// The world of the PIN sign-in endpoint tests (plan 2026-11-26-pin-sign-in), on top of <see cref="PinSessionWebSupport"/>: Ana (Owner)
/// enrolled two tablets at Batel of Cantina da Nonna and set the real PIN <see cref="Pin"/> for Bia, Caio, Davi, Kaue, Nina and Maria
/// (Waiter, Cashier, Waiter, Kitchen, Manager and Admin at Batel); Tereza (Owner of Trattoria do Sol) set it for Paolo (Centro).
/// Every last name is "Silva". The app serves the requests with the real session service, with no sign-in token.
/// </summary>
internal static class PinSignInWebSupport
{
    public const string MembersUrl = "/api/v1/auth/pin/members";
    public const string LoginUrl = "/api/v1/auth/pin/login";
    public const string DeviceTokenHeader = "X-Device-Token";
    public const string WrongPin = "0000";

    public sealed record Tablet(Guid Id, string Token);

    public static readonly Guid[] FiveMembers = { BiaId, CaioId, DaviId, KaueId, NinaId };

    public static async Task<(TenantApiFactory Factory, WebApplicationFactory<Program> App, Tablet First, Tablet Second)> CreatePinSignInFactoryAsync(
        PostgresDatabaseFixture postgres)
    {
        var (factory, app) = await CreatePinSessionFactoryAsync(postgres);
        var ana = factory.ClientFor(AnaId, CantinaId);
        foreach (var userId in FiveMembers.Append(MariaId))
            (await SendAsync(ana, "PUT", userId, Pin)).EnsureSuccessStatusCode();
        (await SendAsync(factory.ClientFor(TerezaId, TrattoriaId), "PUT", PaoloId, Pin)).EnsureSuccessStatusCode();
        return (factory, app, await EnrollTabletAsync(factory, CantinaId, AnaId, BatelId), await EnrollTabletAsync(factory, CantinaId, AnaId, BatelId));
    }

    /// <summary>Enrolls a tablet through the endpoint and keeps the one-time token from the answer.</summary>
    public static async Task<Tablet> EnrollTabletAsync(TenantApiFactory factory, Guid organizationId, Guid ownerId, Guid locationId)
    {
        var response = await EnrollAsync(factory.ClientFor(ownerId, organizationId), locationId);
        response.EnsureSuccessStatusCode();
        var reply = (await response.Content.ReadFromJsonAsync<DeviceReply>())!;
        return new Tablet(reply.Id, reply.DeviceToken!);
    }

    public static Task<HttpResponseMessage> MembersAsync(WebApplicationFactory<Program> app, string? deviceToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, MembersUrl);
        if (deviceToken is not null) request.Headers.Add(DeviceTokenHeader, deviceToken);
        return app.CreateClient().SendAsync(request);
    }

    public static Task<HttpResponseMessage> LoginAsync(WebApplicationFactory<Program> app, string? deviceToken, Guid userId, string pin)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, LoginUrl) { Content = JsonContent.Create(new { userId, pin }) };
        if (deviceToken is not null) request.Headers.Add(DeviceTokenHeader, deviceToken);
        return app.CreateClient().SendAsync(request);
    }

    /// <summary>Posts a raw JSON body, so a test can send fields that are missing or empty.</summary>
    public static Task<HttpResponseMessage> RawLoginAsync(WebApplicationFactory<Program> app, string deviceToken, string json)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, LoginUrl) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };
        request.Headers.Add(DeviceTokenHeader, deviceToken);
        return app.CreateClient().SendAsync(request);
    }

    /// <summary>Signs in with a wrong PIN <paramref name="times"/> times and ignores each answer.</summary>
    public static async Task WrongPinsAsync(WebApplicationFactory<Program> app, string deviceToken, Guid userId, int times)
    {
        for (var attempt = 0; attempt < times; attempt++)
            (await LoginAsync(app, deviceToken, userId, WrongPin)).Dispose();
    }

    public static async Task<JsonObject> BodyOfAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<JsonObject>())!;

    public static async Task<int> StoredRefreshTokenCountAsync(TenantApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().RefreshTokens.CountAsync();
    }
}
