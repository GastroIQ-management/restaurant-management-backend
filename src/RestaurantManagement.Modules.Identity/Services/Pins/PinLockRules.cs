using RestaurantManagement.Modules.Identity.Entities.Devices;
using RestaurantManagement.Modules.Identity.Entities.Members;
using RestaurantManagement.Shared.Options;

namespace RestaurantManagement.Modules.Identity.Services.Pins
{
    /// <summary>
    /// The counts and locks of PIN sign-in: wrong PINs lock a member on every tablet, and wrong PINs typed on one tablet
    /// (across members, within a window) lock that tablet. Counting a failure is done in SQL by PinFailureWriter.
    /// </summary>
    public class PinLockRules
    {
        public static bool IsLocked(Device device, DateTime now) => device.PinLockedUntil > now;

        public static bool IsLocked(OrganizationMember member, DateTime now) => member.PinLockedUntil > now;

        public static void RecordSuccess(OrganizationMember member)
        {
            member.FailedPinCount = 0;
            member.PinLockedUntil = null;
        }
    }
}
