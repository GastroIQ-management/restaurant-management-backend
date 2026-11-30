using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Shared.Options;

namespace RestaurantManagement.Modules.Identity.Services.Pins
{
    /// <summary>
    /// Reserves each PIN attempt before the PIN is checked, with one conditional UPDATE per row: it changes nothing while a
    /// lock is active or the count is already full, and reports whether a row changed. Parallel wrong PINs therefore get at
    /// most the limit of checks. A wrong PIN then locks the row once its count is full; a right PIN gives the tablet's slot
    /// back. Every write is scoped by ID and organization.
    /// </summary>
    public class PinFailureWriter
    {
        private readonly IdentityDbContext _db;
        private readonly SecurityOptions _options;

        public PinFailureWriter(IdentityDbContext db, SecurityOptions options)
        {
            _db = db;
            _options = options;
        }

        public async Task<bool> ReserveDeviceAttemptAsync(Guid deviceId, Guid organizationId, DateTime now)
        {
            var max = _options.DeviceMaxFailedPinAttempts;
            var windowStartLimit = now.AddMinutes(-_options.DeviceFailedPinWindowMinutes);

            // A window that began at or before the limit has ended: this attempt opens a new one with a count of 1.
            var changed = await _db.Devices
                .Where(d => d.Id == deviceId && d.OrganizationId == organizationId
                    && (d.PinLockedUntil == null || d.PinLockedUntil <= now)
                    && (d.PinFailureWindowStart == null || d.PinFailureWindowStart <= windowStartLimit || d.PinFailureCount < max))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(d => d.PinFailureWindowStart, d =>
                        (d.PinFailureWindowStart == null || d.PinFailureWindowStart <= windowStartLimit) ? now : d.PinFailureWindowStart)
                    .SetProperty(d => d.PinFailureCount, d =>
                        (d.PinFailureWindowStart == null || d.PinFailureWindowStart <= windowStartLimit) ? 1 : d.PinFailureCount + 1));
            return changed > 0;
        }

        public async Task<bool> ReserveMemberAttemptAsync(Guid memberId, Guid organizationId, DateTime now)
        {
            var max = _options.PinMaxFailedAttempts;
            var changed = await _db.OrganizationMembers
                .Where(m => m.Id == memberId && m.OrganizationId == organizationId
                    && (m.PinLockedUntil == null || m.PinLockedUntil <= now) && m.FailedPinCount < max)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.FailedPinCount, m => m.FailedPinCount + 1));
            return changed > 0;
        }

        public Task ReleaseMemberAttemptAsync(Guid memberId, Guid organizationId)
            => _db.OrganizationMembers.Where(m => m.Id == memberId && m.OrganizationId == organizationId && m.FailedPinCount > 0)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.FailedPinCount, m => m.FailedPinCount - 1));

        public Task ReleaseDeviceAttemptAsync(Guid deviceId, Guid organizationId)
            => _db.Devices.Where(d => d.Id == deviceId && d.OrganizationId == organizationId && d.PinFailureCount > 0)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.PinFailureCount, d => d.PinFailureCount - 1));

        public Task LockDeviceIfFullAsync(Guid deviceId, Guid organizationId, DateTime now)
        {
            var lockUntil = now.AddMinutes(_options.PinLockoutMinutes);
            var max = _options.DeviceMaxFailedPinAttempts;
            return _db.Devices.Where(d => d.Id == deviceId && d.OrganizationId == organizationId && d.PinFailureCount >= max)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(d => d.PinLockedUntil, lockUntil)
                    .SetProperty(d => d.PinFailureCount, 0)
                    .SetProperty(d => d.PinFailureWindowStart, (DateTime?)null));
        }

        public Task LockMemberIfFullAsync(Guid memberId, Guid organizationId, DateTime now)
        {
            var lockUntil = now.AddMinutes(_options.PinLockoutMinutes);
            var max = _options.PinMaxFailedAttempts;
            return _db.OrganizationMembers.Where(m => m.Id == memberId && m.OrganizationId == organizationId && m.FailedPinCount >= max)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(m => m.PinLockedUntil, lockUntil)
                    .SetProperty(m => m.FailedPinCount, 0));
        }
    }
}
