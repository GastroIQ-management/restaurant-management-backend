using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Shared.Options;

namespace RestaurantManagement.Modules.Identity.Services.Pins
{
    /// <summary>
    /// Counts wrong PINs with one UPDATE per row: the count grows from the stored value and the lock is set in the same
    /// statement, so wrong PINs sent in parallel are all counted. Every write is scoped by ID and organization.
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

        public Task RecordDeviceFailureAsync(Guid deviceId, Guid organizationId, DateTime now)
        {
            var max = _options.DeviceMaxFailedPinAttempts;
            var windowStartLimit = now.AddMinutes(-_options.DeviceFailedPinWindowMinutes);
            var lockUntil = now.AddMinutes(_options.PinLockoutMinutes);

            // A window that began at or before the limit has ended: this failure opens a new one with a count of 1.
            return _db.Devices.Where(d => d.Id == deviceId && d.OrganizationId == organizationId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(d => d.PinFailureWindowStart, d =>
                        ((d.PinFailureWindowStart == null || d.PinFailureWindowStart <= windowStartLimit) ? 1 : d.PinFailureCount + 1) >= max
                            ? null
                            : (d.PinFailureWindowStart == null || d.PinFailureWindowStart <= windowStartLimit) ? now : d.PinFailureWindowStart)
                    .SetProperty(d => d.PinLockedUntil, d =>
                        ((d.PinFailureWindowStart == null || d.PinFailureWindowStart <= windowStartLimit) ? 1 : d.PinFailureCount + 1) >= max
                            ? lockUntil
                            : d.PinLockedUntil)
                    .SetProperty(d => d.PinFailureCount, d =>
                        ((d.PinFailureWindowStart == null || d.PinFailureWindowStart <= windowStartLimit) ? 1 : d.PinFailureCount + 1) >= max
                            ? 0
                            : (d.PinFailureWindowStart == null || d.PinFailureWindowStart <= windowStartLimit) ? 1 : d.PinFailureCount + 1));
        }

        public Task RecordMemberFailureAsync(Guid memberId, Guid organizationId, DateTime now)
        {
            var max = _options.PinMaxFailedAttempts;
            var lockUntil = now.AddMinutes(_options.PinLockoutMinutes);

            return _db.OrganizationMembers.Where(m => m.Id == memberId && m.OrganizationId == organizationId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(m => m.PinLockedUntil, m => m.FailedPinCount + 1 >= max ? lockUntil : m.PinLockedUntil)
                    .SetProperty(m => m.FailedPinCount, m => m.FailedPinCount + 1 >= max ? 0 : m.FailedPinCount + 1));
        }
    }
}
