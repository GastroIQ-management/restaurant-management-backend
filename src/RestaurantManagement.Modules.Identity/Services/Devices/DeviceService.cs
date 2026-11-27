using Microsoft.Extensions.Localization;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Models.Devices;
using RestaurantManagement.Shared;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Data.Tenancy;
using RestaurantManagement.Shared.Services.AuditLog;
using RestaurantManagement.Shared.Services.Organization;

namespace RestaurantManagement.Modules.Identity.Services.Devices
{
    public class DeviceService : IDeviceService
    {
        public DeviceService(
            IdentityDbContext db,
            ITenantContext tenantContext,
            ICurrentUser currentUser,
            IAccessGuard accessGuard,
            IOrganizationLookup organizationLookup,
            IAuditLog auditLog,
            TimeProvider timeProvider,
            IStringLocalizer<SharedResource> localizer)
        {
        }

        public Task<EnrolledDeviceResponse> EnrollAsync(EnrollDeviceRequest request) => throw new NotImplementedException();

        public Task<List<DeviceResponse>> ListAsync() => throw new NotImplementedException();

        public Task<DeviceResponse> MoveAsync(Guid deviceId, MoveDeviceRequest request) => throw new NotImplementedException();

        public Task RevokeAsync(Guid deviceId) => throw new NotImplementedException();
    }
}
