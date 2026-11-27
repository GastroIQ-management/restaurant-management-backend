using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Shared.Data.Idempotency;
using RestaurantManagement.Shared.Services.Idempotency;
using Shouldly;
using static RestaurantManagement.Web.Tests.DeviceWebSupport;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// The credential side of the device endpoints on a real PostgreSQL database (plan 2026-11-26-device-enrollment, T1):
/// the token never lands in the idempotency store, and a pass bound to one location manages no devices.
/// Maria holds Locations = Manage at Batel, so only the bound pass can explain a refusal there.
/// </summary>
public class DeviceSecretEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private readonly PostgresDatabaseFixture _postgres;

    public DeviceSecretEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    [Fact]
    [Trait("Rule", "T239")]
    public async Task Enroll_RequestWithAnIdempotencyKey_StoresNoIdempotencyRow()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var client = factory.ClientFor(AnaId, CantinaId);
        var request = new HttpRequestMessage(HttpMethod.Post, DevicesUrl)
        {
            Content = JsonContent.Create(new { id = Guid.NewGuid(), name = TabletName, locationId = BatelId })
        };
        request.Headers.Add(IdempotencyKeyFilter.HeaderName, Guid.NewGuid().ToString());

        // Act
        var response = await client.SendAsync(request);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the enrollment itself goes through");
        (await factory.InOrganizationAsync<IdentityDbContext, int>(CantinaId, db => db.Set<IdempotencyKey>().CountAsync()))
            .ShouldBe(0, "the answer holds the device token, so a replay store must never keep it");
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("GET")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    [Trait("Rule", "T240")]
    public async Task DeviceRoutes_PassBoundToBatelEvenWithManageThere_ReturnForbidden(string method)
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var bound = BoundClient(factory, MariaId, BatelId);
        var unknownDevice = Guid.NewGuid();
        var request = method switch
        {
            "POST" => new HttpRequestMessage(HttpMethod.Post, DevicesUrl) { Content = JsonContent.Create(new { id = Guid.NewGuid(), name = TabletName, locationId = BatelId }) },
            "GET" => new HttpRequestMessage(HttpMethod.Get, DevicesUrl),
            "PUT" => new HttpRequestMessage(HttpMethod.Put, LocationUrl(unknownDevice)) { Content = JsonContent.Create(new { locationId = BatelId }) },
            _ => new HttpRequestMessage(HttpMethod.Delete, DeviceUrl(unknownDevice))
        };

        // Act
        var response = await bound.SendAsync(request);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "a staff member on the tablet must not enroll, list, move or remove tablets");
        (await LocalizedResponses.CodeAsync(response)).ShouldBe("access.denied", "the refusal uses the ordinary access-denied code");
        (await StoredDevicesAsync(factory, CantinaId)).ShouldBeEmpty("a refused request stores nothing");
    }
}
