using System.ComponentModel.DataAnnotations.Schema;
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

        // STUB (plan 2026-11-26-member-pin, T1): [NotMapped] keeps the database unchanged until the task adds
        // the migration. The implementer removes the attribute and generates the AddMemberPin migration.

        /// <summary>Keyed fingerprint of the 4-digit tablet PIN, salted by this membership; null when no PIN is set.</summary>
        [NotMapped]
        public string? PinHash { get; set; }

        [NotMapped]
        public DateTime? PinSetAt { get; set; }
    }
}
