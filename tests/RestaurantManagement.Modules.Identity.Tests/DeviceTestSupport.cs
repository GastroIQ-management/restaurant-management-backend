using NSubstitute;
using RestaurantManagement.Modules.Identity.Services.Devices;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Services.AuditLog;
using RestaurantManagement.Shared.Services.Organization;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Shared setup of the device service tests: Ana works in Cantina da Nonna, whose locations are Batel and
    /// Mercado Municipal (from <see cref="MemberAccessTestSupport"/>); Trattoria do Sol's Centro belongs to another organization.
    /// </summary>
    public static class DeviceTestSupport
    {
        public static readonly Guid UnknownLocationId = Guid.Parse("44444444-dddd-4ddd-8ddd-0000000000ff");

        /// <param name="boundLocationId">The location of a location-bound pass; null for a password session.</param>
        /// <param name="nonClosedLocationIds">The locations of Cantina that are not closed; Batel and Mercado Municipal when null.</param>
        public static DeviceService CreateDeviceService(
            IdentityTestDatabase database,
            IAccessGuard? guard = null,
            IAuditLog? auditLog = null,
            Guid? boundLocationId = null,
            Guid[]? nonClosedLocationIds = null,
            IRefreshTokenService? refreshTokens = null)
        {
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.UserId.Returns(AnaId);
            currentUser.OrganizationId.Returns(CantinaId);
            currentUser.LocationId.Returns(boundLocationId);
            var locations = Locations();
            locations.GetLocationAsync(UnknownLocationId).Returns((LocationSummaryDto?)null);
            locations.GetNonClosedLocationIdsAsync(CantinaId).Returns((nonClosedLocationIds ?? new[] { BatelId, MercadoId }).ToList());
            return new DeviceService(database.CreateContext(), Tenant(CantinaId), currentUser, guard ?? Substitute.For<IAccessGuard>(),
                locations, auditLog ?? Substitute.For<IAuditLog>(), TimeProvider.System, TestLocalizer.Create(),
                refreshTokens ?? Substitute.For<IRefreshTokenService>());
        }
    }
}
