using RestaurantManagement.Modules.Identity.Entities.Sessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Entities.Devices;
using RestaurantManagement.Modules.Identity.Models.Devices;
using RestaurantManagement.Modules.Identity.Services.Invitations;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using RestaurantManagement.Shared;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Data.Tenancy;
using RestaurantManagement.Shared.Services.AuditLog;
using RestaurantManagement.Shared.Services.Organization;
using RestaurantManagement.Shared.Utils.Exceptions;

namespace RestaurantManagement.Modules.Identity.Services.Devices
{
    public class DeviceService : IDeviceService
    {
        private readonly IdentityDbContext _db;
        private readonly ITenantContext _tenantContext;
        private readonly ICurrentUser _currentUser;
        private readonly IAccessGuard _accessGuard;
        private readonly IOrganizationLookup _organizationLookup;
        private readonly IAuditLog _auditLog;
        private readonly TimeProvider _timeProvider;
        private readonly IStringLocalizer<SharedResource> _localizer;
        private readonly IRefreshTokenService _refreshTokens;
        private readonly ILogger<DeviceService> _logger;

        public DeviceService(
            IdentityDbContext db,
            ITenantContext tenantContext,
            ICurrentUser currentUser,
            IAccessGuard accessGuard,
            IOrganizationLookup organizationLookup,
            IAuditLog auditLog,
            TimeProvider timeProvider,
            IStringLocalizer<SharedResource> localizer,
            IRefreshTokenService refreshTokens,
            ILogger<DeviceService>? logger = null)
        {
            _db = db;
            _tenantContext = tenantContext;
            _currentUser = currentUser;
            _accessGuard = accessGuard;
            _organizationLookup = organizationLookup;
            _auditLog = auditLog;
            _timeProvider = timeProvider;
            _localizer = localizer;
            _refreshTokens = refreshTokens;
            _logger = logger ?? NullLogger<DeviceService>.Instance;
        }

        public async Task<EnrolledDeviceResponse> EnrollAsync(EnrollDeviceRequest request)
        {
            var organizationId = RequirePasswordSession();
            var name = request.Name?.Trim() ?? string.Empty;
            if (name.Length == 0)
                throw new BusinessException(ErrorCodes.ValidationFailed, _localizer["ValidationFailed"].Value);

            await RequireUsableLocationAsync(request.LocationId, organizationId);
            await _accessGuard.RequireAtLocationAsync(AccessModule.Locations, AccessLevel.Manage, request.LocationId);

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var token = InvitationTokens.Generate();
            var userId = _currentUser.UserId
                ?? throw new BusinessException(ErrorCodes.Unauthorized, _localizer["UnauthorizedMessage"].Value);
            var device = new Device
            {
                Id = request.Id,
                OrganizationId = organizationId,
                Name = name,
                LocationId = request.LocationId,
                TokenHash = InvitationTokens.Hash(token),
                EnrolledByUserId = userId,
                EnrolledAt = now,
                CreatedAt = now,
                UpdatedAt = now,
                CreatedByUserId = userId
            };
            _db.Devices.Add(device);
            await SaveNewDeviceAsync();

            await RecordAsync(AuditActions.DeviceEnrolled, device, null, device.LocationId.ToString());
            return new EnrolledDeviceResponse
            {
                Id = device.Id,
                Name = device.Name,
                LocationId = device.LocationId,
                EnrolledAt = device.EnrolledAt,
                DeviceToken = token
            };
        }

        public async Task<List<DeviceResponse>> ListAsync()
        {
            var organizationId = RequirePasswordSession();
            var devices = await _db.Devices
                .Where(d => d.OrganizationId == organizationId && d.RevokedAt == null)
                .OrderBy(d => d.EnrolledAt)
                .ToListAsync();

            var readable = new HashSet<Guid>();
            foreach (var locationId in devices.Select(d => d.LocationId).Distinct())
            {
                if (await CanReadAsync(locationId))
                    readable.Add(locationId);
            }
            return devices.Where(d => readable.Contains(d.LocationId)).Select(MapToResponse).ToList();
        }

        public async Task<DeviceResponse> MoveAsync(Guid deviceId, MoveDeviceRequest request)
        {
            var organizationId = RequirePasswordSession();
            var device = await RequireDeviceAsync(deviceId, organizationId);
            await RequireUsableLocationAsync(request.LocationId, organizationId);
            var previousLocationId = device.LocationId;
            await _accessGuard.RequireAtLocationsAsync(AccessModule.Locations, AccessLevel.Manage, new[] { previousLocationId, request.LocationId });
            if (request.LocationId == previousLocationId)
                return MapToResponse(device);

            device.LocationId = request.LocationId;
            Stamp(device);
            await _db.SaveChangesAsync();
            await _refreshTokens.RevokeForDeviceAsync(device.Id, RefreshToken.ReasonDeviceChanged);

            await RecordAsync(AuditActions.DeviceLocationChanged, device, previousLocationId.ToString(), device.LocationId.ToString());
            return MapToResponse(device);
        }

        public async Task RevokeAsync(Guid deviceId)
        {
            var organizationId = RequirePasswordSession();
            var device = await RequireDeviceAsync(deviceId, organizationId);
            await _accessGuard.RequireAtLocationAsync(AccessModule.Locations, AccessLevel.Manage, device.LocationId);

            // The row is kept: its revoked time is what stops the token from working.
            device.RevokedAt = _timeProvider.GetUtcNow().UtcDateTime;
            Stamp(device);
            await _db.SaveChangesAsync();
            await _refreshTokens.RevokeForDeviceAsync(device.Id, RefreshToken.ReasonDeviceChanged);

            await RecordAsync(AuditActions.DeviceRevoked, device, device.LocationId.ToString(), null);
        }

        // Missing, revoked and another organization's device answer alike, before any access check.
        private async Task<Device> RequireDeviceAsync(Guid deviceId, Guid organizationId)
        {
            return await _db.Devices.FirstOrDefaultAsync(d => d.Id == deviceId && d.OrganizationId == organizationId && d.RevokedAt == null)
                ?? throw new BusinessException(DeviceErrorCodes.NotFound, _localizer["DeviceNotFound"].Value);
        }

        private void Stamp(Device device)
        {
            device.UpdatedAt = _timeProvider.GetUtcNow().UtcDateTime;
            device.UpdatedByUserId = _currentUser.UserId;
        }

        // A staff member signed in on the tablet (location-bound pass) must not manage tablets.
        private Guid RequirePasswordSession()
        {
            if (_currentUser.LocationId is not null)
                throw new BusinessException(ErrorCodes.AccessDenied, _localizer["AccessDenied"].Value);
            return _tenantContext.OrganizationId
                ?? throw new BusinessException(ErrorCodes.OrganizationRequired, _localizer["OrganizationRequired"].Value);
        }

        // Another organization's location answers like a missing one; a closed one cannot get devices.
        private async Task RequireUsableLocationAsync(Guid locationId, Guid organizationId)
        {
            var location = await _organizationLookup.GetLocationAsync(locationId);
            if (location is null || location.OrganizationId != organizationId)
                throw new BusinessException(ErrorCodes.LocationNotFound, _localizer["LocationNotFound"].Value);

            var open = await _organizationLookup.GetNonClosedLocationIdsAsync(organizationId);
            if (!open.Contains(locationId))
                throw new BusinessException(DeviceErrorCodes.LocationClosed, _localizer["DeviceLocationClosed"].Value);
        }

        private async Task<bool> CanReadAsync(Guid locationId)
        {
            try
            {
                await _accessGuard.RequireAtLocationAsync(AccessModule.Locations, AccessLevel.Read, locationId);
                return true;
            }
            catch (BusinessException ex) when (ex.StatusCode == 403)
            {
                return false;
            }
        }

        private async Task SaveNewDeviceAsync()
        {
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (PrimaryKeyViolation.Matches(ex))
            {
                // Same answer whichever organization owns the ID.
                throw new BusinessException(ErrorCodes.IdAlreadyUsed, _localizer["IdAlreadyUsed"].Value);
            }
        }

        // Never carries the token or its fingerprint.
        private static DeviceResponse MapToResponse(Device device)
            => new() { Id = device.Id, Name = device.Name, LocationId = device.LocationId, EnrolledAt = device.EnrolledAt };

        // The change is already saved; a failed audit write must not undo it or fail the request.
        private async Task RecordAsync(string action, Device device, string? before, string? after)
        {
            try
            {
                await _auditLog.RecordAsync(new AuditEntryDto
                {
                    Action = action,
                    EntityType = nameof(Device),
                    EntityId = device.Id,
                    LocationId = device.LocationId,
                    Before = before,
                    After = after
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to record {Action} of device {DeviceId}.", action, device.Id);
            }
        }
    }
}
