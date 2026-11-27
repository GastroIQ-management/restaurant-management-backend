using RestaurantManagement.Modules.Identity.Entities.Devices;
using RestaurantManagement.Modules.Identity.Entities.Members;
using RestaurantManagement.Shared.Options;

namespace RestaurantManagement.Modules.Identity.Services.Pins
{
    /// <summary>
    /// The counts and locks of PIN sign-in: wrong PINs lock a member on every tablet, and wrong PINs typed on one tablet
    /// (across members, within a window) lock that tablet. A lock only changes stored fields; the caller saves them.
    /// </summary>
    public class PinLockRules
    {
        private readonly SecurityOptions _options;

        public PinLockRules(SecurityOptions options) => _options = options;

        public static bool IsLocked(Device device, DateTime now) => device.PinLockedUntil > now;

        public static bool IsLocked(OrganizationMember member, DateTime now) => member.PinLockedUntil > now;

        public void RecordFailure(Device device, DateTime now)
        {
            var windowEnd = device.PinFailureWindowStart?.AddMinutes(_options.DeviceFailedPinWindowMinutes);
            if (windowEnd is null || windowEnd <= now)
            {
                device.PinFailureWindowStart = now;
                device.PinFailureCount = 0;
            }

            device.PinFailureCount++;
            if (device.PinFailureCount < _options.DeviceMaxFailedPinAttempts)
                return;

            device.PinLockedUntil = now.AddMinutes(_options.PinLockoutMinutes);
            device.PinFailureWindowStart = null;
            device.PinFailureCount = 0;
        }

        public void RecordFailure(OrganizationMember member, DateTime now)
        {
            member.FailedPinCount++;
            if (member.FailedPinCount < _options.PinMaxFailedAttempts)
                return;

            member.PinLockedUntil = now.AddMinutes(_options.PinLockoutMinutes);
            member.FailedPinCount = 0;
        }

        public static void RecordSuccess(OrganizationMember member)
        {
            member.FailedPinCount = 0;
            member.PinLockedUntil = null;
        }
    }
}
