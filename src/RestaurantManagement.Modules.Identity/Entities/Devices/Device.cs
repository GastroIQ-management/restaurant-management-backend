using RestaurantManagement.Shared.Data.Entities;

namespace RestaurantManagement.Modules.Identity.Entities.Devices
{
    /// <summary>
    /// A shared tablet enrolled to one location of an organization. The device token is shown once at enrollment
    /// and stored only as a fingerprint. A revoked device is kept with its revoked time and never listed again.
    /// </summary>
    public class Device : TenantEntity
    {
        public const int NameMaxLength = 100;

        public string Name { get; set; } = string.Empty;

        public Guid LocationId { get; set; }

        public string TokenHash { get; set; } = string.Empty;

        public Guid EnrolledByUserId { get; set; }

        public DateTime EnrolledAt { get; set; }

        public DateTime? LastSeenAt { get; set; }

        public DateTime? RevokedAt { get; set; }

        /// <summary>Start of the current window of wrong PINs typed on this tablet.</summary>
        public DateTime? PinFailureWindowStart { get; set; }

        public int PinFailureCount { get; set; }

        /// <summary>PIN sign-in is refused on this tablet until this time.</summary>
        public DateTime? PinLockedUntil { get; set; }
    }
}
