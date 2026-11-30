using NSubstitute;
using RestaurantManagement.Modules.Identity.Entities.Devices;
using RestaurantManagement.Modules.Identity.Models.Devices;
using RestaurantManagement.Modules.Identity.Services.Invitations;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Services.AuditLog;
using RestaurantManagement.Shared.Utils.Exceptions;
using Shouldly;
using static RestaurantManagement.Modules.Identity.Tests.DeviceTestSupport;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Enrolling a shared tablet (plan 2026-11-26-device-enrollment, T1), against SQLite with the access guard and the
    /// location lookup replaced. Who is refused, with the real grid, is proven in <c>DeviceEnrollEndpointTests</c>.
    /// </summary>
    public class DeviceServiceEnrollTests
    {
        private static EnrollDeviceRequest Request(Guid locationId) => new() { Id = Guid.NewGuid(), Name = "Tablet do salão", LocationId = locationId };

        private static List<Device> StoredDevices(IdentityTestDatabase database)
        {
            using var context = database.CreateContext();
            return context.Set<Device>().ToList();
        }

        [Fact]
        [Trait("Rule", "T229")]
        public async Task EnrollAsync_ValidRequest_AnswersTheTokenOnceAndStoresOnlyItsFingerprint()
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            var guard = Substitute.For<IAccessGuard>();
            var sut = CreateDeviceService(database, guard);
            var request = Request(BatelId);

            // Act
            var response = await sut.EnrollAsync(request);

            // Assert
            await guard.Received(1).RequireAtLocationAsync(AccessModule.Locations, AccessLevel.Manage, BatelId);
            response.DeviceToken.Length.ShouldBeGreaterThanOrEqualTo(43, "the token is 32 random bytes, so it cannot be guessed");
            var stored = StoredDevices(database).ShouldHaveSingleItem("one enrollment stores one device");
            stored.TokenHash.ShouldBe(InvitationTokens.Hash(response.DeviceToken), "only the SHA-256 fingerprint of the token is stored");
            stored.TokenHash.ShouldNotBe(response.DeviceToken, "the readable token is never stored");
            (stored.Id, stored.LocationId, stored.OrganizationId).ShouldBe((request.Id, BatelId, CantinaId), "the device is tied to the chosen location of the token organization");
        }

        [Fact]
        [Trait("Rule", "T230")]
        public async Task EnrollAsync_PassBoundToALocation_Refuses403AndStoresNothing()
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            var sut = CreateDeviceService(database, boundLocationId: BatelId);

            // Act
            var act = () => sut.EnrollAsync(Request(BatelId));

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.StatusCode.ShouldBe(403, "a staff member on the tablet must not enroll tablets, even at the bound location");
            exception.Code.ShouldBe("access.denied", "the refusal uses the ordinary access-denied code");
            StoredDevices(database).ShouldBeEmpty("a refused enrollment stores nothing");
        }

        [Theory]
        [InlineData("unknown")]
        [InlineData("otherOrganization")]
        [Trait("Rule", "T231")]
        public async Task EnrollAsync_LocationUnknownOrOfAnotherOrganization_Refuses404AndStoresNothing(string which)
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            var sut = CreateDeviceService(database);
            var locationId = which == "unknown" ? UnknownLocationId : TrattoriaCentroId;

            // Act
            var act = () => sut.EnrollAsync(Request(locationId));

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.Code.ShouldBe("location.not_found", "another organization's location answers like a missing one");
            exception.StatusCode.ShouldBe(404);
            StoredDevices(database).ShouldBeEmpty("nothing is stored for a location the caller cannot see");
        }

        [Fact]
        [Trait("Rule", "T232")]
        public async Task EnrollAsync_ClosedLocation_Refuses400AndStoresNothing()
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            var auditLog = Substitute.For<IAuditLog>();
            var sut = CreateDeviceService(database, auditLog: auditLog, nonClosedLocationIds: new[] { MercadoId });

            // Act
            var act = () => sut.EnrollAsync(Request(BatelId));

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.Code.ShouldBe("device.location_closed", "a closed location cannot get devices");
            exception.StatusCode.ShouldBe(400);
            StoredDevices(database).ShouldBeEmpty("a refused enrollment stores nothing");
            auditLog.ReceivedCalls().ShouldBeEmpty("a refused enrollment writes no audit entry");
        }
    }
}
