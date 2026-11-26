using System.ComponentModel.DataAnnotations.Schema;
using RestaurantManagement.Shared.Data.Changes;
using RestaurantManagement.Shared.Data.Entities;
using RestaurantManagement.Shared.Data.Versioning;
using RestaurantManagement.Modules.Organization.Entities;

namespace RestaurantManagement.Modules.Organization.Entities
{
    public class Location : TenantEntity, IVersionedEntity, IChangeTracked
    {
        public long ChangeStamp { get; set; }

        public uint Version { get; set; }

        public string Name { get; set; } = null!;
        public string Address { get; set; } = null!;
        public string City { get; set; } = null!;
        public string State { get; set; } = null!;
        public string PostalCode { get; set; } = null!;
        public string Country { get; set; } = null!;
        public string? PhoneNumber { get; set; }
        public LocationStatus Status { get; set; } = LocationStatus.Active;

        public string TimeZone { get; set; } = null!;
        public LocationType Type { get; set; }
        public string Code { get; set; } = null!;

        // Stub: NotMapped until the migration adds the columns; the implementer removes the attribute
        [NotMapped] public string? StreetNumber { get; set; }
        [NotMapped] public string? AddressLine2 { get; set; }
        [NotMapped] public string? District { get; set; }
        [NotMapped] public string? Cnpj { get; set; }
        [NotMapped] public string? LegalName { get; set; }


        // Navigation
        public Organization Organization { get; set; } = null!;
    }
}