using RestaurantManagement.Shared.Data.Entities;

namespace RestaurantManagement.Modules.Identity.Entities.Members
{
    /// <summary>
    /// A user's membership of an organization (one row per user and organization). The Owner is a
    /// flag here, not a role.
    /// </summary>
    public class OrganizationMember : TenantEntity
    {
        public Guid UserId { get; set; }

        public bool IsOwner { get; set; }

        /// <summary>Keyed fingerprint of the 4-digit tablet PIN, salted by this membership; null when no PIN is set.</summary>
        public string? PinHash { get; set; }

        public DateTime? PinSetAt { get; set; }

        /// <summary>Wrong PINs since the last right one or the last lock.</summary>
        public int FailedPinCount { get; set; }

        /// <summary>PIN sign-in is refused on every tablet until this time.</summary>
        public DateTime? PinLockedUntil { get; set; }
    }
}
