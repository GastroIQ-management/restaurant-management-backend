using RestaurantManagement.Modules.Identity.Models.Devices;
using RestaurantManagement.Shared.Utils.Exceptions;
using Shouldly;
using static RestaurantManagement.Modules.Identity.Tests.DeviceTestSupport;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Moving a tablet (plan 2026-11-26-device-enrollment, T2), against SQLite with the access guard and the location lookup replaced.
    /// The tablet is enrolled at Batel through the service first.
    /// </summary>
    public class DeviceServiceMoveTests
    {
        [Fact]
        [Trait("Rule", "T254")]
        public async Task MoveAsync_NewLocationIsClosed_Refuses400AndTheTabletStays()
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            var enrolled = await CreateDeviceService(database).EnrollAsync(new EnrollDeviceRequest { Id = Guid.NewGuid(), Name = "Tablet do salão", LocationId = BatelId });
            var sut = CreateDeviceService(database, nonClosedLocationIds: new[] { BatelId });

            // Act
            var act = () => sut.MoveAsync(enrolled.Id, new MoveDeviceRequest { LocationId = MercadoId });

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.Code.ShouldBe("device.location_closed", "a closed location cannot get devices");
            exception.StatusCode.ShouldBe(400);
            using var context = database.CreateContext();
            context.Set<RestaurantManagement.Modules.Identity.Entities.Devices.Device>().Single(d => d.Id == enrolled.Id).LocationId
                .ShouldBe(BatelId, "a refused move leaves the tablet where it was");
        }
    }
}
