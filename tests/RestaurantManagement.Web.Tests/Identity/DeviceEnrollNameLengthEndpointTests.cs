using System.Net;
using System.Net.Http.Json;
using Shouldly;
using static RestaurantManagement.Web.Tests.DeviceWebSupport;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.MemberPinWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>The tablet name has a maximum length (plan 2026-11-26-device-enrollment, review fix).</summary>
public class DeviceEnrollNameLengthEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private readonly PostgresDatabaseFixture _postgres;

    public DeviceEnrollNameLengthEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    [Fact]
    [Trait("Rule", "T257")]
    public async Task Enroll_NameOver100Characters_Returns400AndStoresNothing()
    {
        // Arrange
        await using var factory = await CreateDeviceFactoryAsync(_postgres);
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await client.PostAsJsonAsync(DevicesUrl, new { id = Guid.NewGuid(), name = new string('a', 101), locationId = BatelId });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, "a tablet name is limited to 100 characters");
        (await StoredDevicesAsync(factory, CantinaId)).ShouldBeEmpty("a refused enrollment stores nothing");
    }
}
