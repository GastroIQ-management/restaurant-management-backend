using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Entities.Devices;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.MemberPinWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// The world of the device endpoint tests, on top of <see cref="MemberPinWebSupport"/> (Cantina da Nonna with Batel and
/// Mercado Municipal; Ana the Owner; Maria an Admin with Locations = Manage at Batel only; Nina, Caio, Davi and Kaue
/// with Locations = Read at Batel; Tereza the Owner of Trattoria do Sol, whose location is Centro).
/// </summary>
internal static class DeviceWebSupport
{
    public const string DevicesUrl = "/api/v1/devices";

    public const string TabletName = "Tablet do salão";

    public static string LocationUrl(Guid deviceId) => $"{DevicesUrl}/{deviceId}/location";

    public static string DeviceUrl(Guid deviceId) => $"{DevicesUrl}/{deviceId}";

    public sealed record DeviceReply(Guid Id, string Name, Guid LocationId, DateTime EnrolledAt, string? DeviceToken);

    public static Task<TenantApiFactory> CreateDeviceFactoryAsync(PostgresDatabaseFixture postgres) => CreatePinFactoryAsync(postgres);

    public static Task<HttpResponseMessage> EnrollAsync(HttpClient client, Guid locationId, Guid? id = null)
        => client.PostAsJsonAsync(DevicesUrl, new { id = id ?? Guid.NewGuid(), name = TabletName, locationId });

    /// <summary>Enrolls through the endpoint and returns the new device's ID.</summary>
    public static async Task<Guid> EnrolledAsync(HttpClient client, Guid locationId)
    {
        var response = await EnrollAsync(client, locationId);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<DeviceReply>())!.Id;
    }

    public static HttpClient BoundClient(TenantApiFactory factory, Guid userId, Guid locationId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", TestAccessTokens.CreateBoundToLocation(factory.Services, userId, CantinaId, locationId.ToString()));
        return client;
    }

    public static Task<List<Device>> StoredDevicesAsync(TenantApiFactory factory, Guid organizationId)
        => factory.InOrganizationAsync<IdentityDbContext, List<Device>>(organizationId,
            db => db.Set<Device>().AsNoTracking().Where(d => d.OrganizationId == organizationId).ToListAsync());

    public static async Task<Device> StoredDeviceAsync(TenantApiFactory factory, Guid organizationId, Guid deviceId)
        => (await StoredDevicesAsync(factory, organizationId)).Single(d => d.Id == deviceId);
}
