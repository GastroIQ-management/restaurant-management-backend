using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using RestaurantManagement.Modules.Organization.Entities;
using RestaurantManagement.Shared.Models;

namespace RestaurantManagement.Modules.Organization.Models
{
    public class CreateLocationRequest
    {
        [RequiredId(ErrorMessage = "RequiredAttribute_ValidationError")]
        [JsonConverter(typeof(LenientGuidConverter))]
        public Guid Id { get; set; }

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(100, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(255, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string Address { get; set; } = string.Empty;

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(100, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string City { get; set; } = string.Empty;

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(100, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string State { get; set; } = string.Empty;

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(20, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string PostalCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(100, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string Country { get; set; } = string.Empty;

        private string? _phoneNumber;

        [Phone(ErrorMessage = "PhoneAttribute_ValidationError")]
        [MaxLength(20, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string? PhoneNumber
        {
            get => _phoneNumber;
            set => _phoneNumber = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        [Required(ErrorMessage = "RequiredAttribute_ValidationError"), IanaTimeZone]
        public string? TimeZone { get; set; }

        private string? _streetNumber;

        [MaxLength(20, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string? StreetNumber
        {
            get => _streetNumber;
            set => _streetNumber = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private string? _addressLine2;

        [MaxLength(100, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string? AddressLine2
        {
            get => _addressLine2;
            set => _addressLine2 = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private string? _district;

        [MaxLength(100, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string? District
        {
            get => _district;
            set => _district = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private string? _cnpj;

        [Cnpj]
        public string? Cnpj
        {
            get => _cnpj;
            set => _cnpj = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private string? _legalName;

        [MaxLength(150, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string? LegalName
        {
            get => _legalName;
            set => _legalName = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        [RegularExpression("^(Store|CentralKitchen)$", ErrorMessage = "LocationType_ValidationError")]
        public string? Type { get; set; }

        private string? _code;

        [MaxLength(10, ErrorMessage = "MaxLengthAttribute_ValidationError"), RegularExpression("^[A-Za-z0-9]+$", ErrorMessage = "LettersAndDigits_ValidationError")]
        public string? Code
        {
            get => _code;
            set => _code = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }

    public class EditLocationRequest
    {
        public uint? Version { get; set; }

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(100, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(255, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string Address { get; set; } = string.Empty;

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(100, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string City { get; set; } = string.Empty;

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(100, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string State { get; set; } = string.Empty;

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(20, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string PostalCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(100, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string Country { get; set; } = string.Empty;

        private string? _phoneNumber;

        [Phone(ErrorMessage = "PhoneAttribute_ValidationError")]
        [MaxLength(20, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string? PhoneNumber
        {
            get => _phoneNumber;
            set => _phoneNumber = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        [Required(ErrorMessage = "RequiredAttribute_ValidationError"), IanaTimeZone]
        public string? TimeZone { get; set; }

        private string? _streetNumber;

        [MaxLength(20, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string? StreetNumber
        {
            get => _streetNumber;
            set => _streetNumber = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private string? _addressLine2;

        [MaxLength(100, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string? AddressLine2
        {
            get => _addressLine2;
            set => _addressLine2 = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private string? _district;

        [MaxLength(100, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string? District
        {
            get => _district;
            set => _district = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private string? _cnpj;

        [Cnpj]
        public string? Cnpj
        {
            get => _cnpj;
            set => _cnpj = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private string? _legalName;

        [MaxLength(150, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string? LegalName
        {
            get => _legalName;
            set => _legalName = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        [RegularExpression("^(Store|CentralKitchen)$", ErrorMessage = "LocationType_ValidationError")]
        public string? Type { get; set; }

        private string? _code;

        [MaxLength(10, ErrorMessage = "MaxLengthAttribute_ValidationError"), RegularExpression("^[A-Za-z0-9]+$", ErrorMessage = "LettersAndDigits_ValidationError")]
        public string? Code
        {
            get => _code;
            set => _code = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        public LocationStatus? Status { get; set; }
    }

    public class LocationResponse
    {
        public uint Version { get; set; }
        public Guid Id { get; set; }
        public Guid OrganizationId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;
        public string PostalCode { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public LocationStatus Status { get; set; }

        public string TimeZone { get; set; } = string.Empty;
        public LocationType Type { get; set; }
        public string Code { get; set; } = string.Empty;

        public string? StreetNumber { get; set; }
        public string? AddressLine2 { get; set; }
        public string? District { get; set; }
        public string? Cnpj { get; set; }
        public string? LegalName { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
