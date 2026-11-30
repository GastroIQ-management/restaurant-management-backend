using RestaurantManagement.Modules.Identity.Models.Passwords;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using RestaurantManagement.Shared.Models;

namespace RestaurantManagement.Modules.Identity.Models.Invitations
{
    /// <summary>Role names and changed cells for one location; Levels maps a module name to a level name (None, Read, Manage).</summary>
    public class InvitationLocationRequest
    {
        public Guid LocationId { get; set; }

        [MaxLength(20, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public List<string> RoleNames { get; set; } = new();

        [MaxLength(20, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public Dictionary<string, string> Levels { get; set; } = new();
    }

    public class CreateInvitationRequest
    {
        [RequiredId(ErrorMessage = "RequiredAttribute_ValidationError")]
        [JsonConverter(typeof(LenientGuidConverter))]
        public Guid Id { get; set; }

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [EmailAddress(ErrorMessage = "EmailAddressAttribute_ValidationError")]
        [MaxLength(320, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string Email { get; set; } = string.Empty;

        [MaxLength(50, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public List<InvitationLocationRequest> Locations { get; set; } = new();
    }

    /// <summary>Never carries the token.</summary>
    public class InvitationResponse
    {
        public Guid Id { get; set; }

        public string Email { get; set; } = string.Empty;

        public DateTime ExpiresAt { get; set; }
    }

    public class InvitationPreviewRequest
    {
        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(200, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string Token { get; set; } = string.Empty;
    }

    /// <summary>Names only: no ID and never the token.</summary>
    public class InvitationPreviewLocation
    {
        public string Name { get; set; } = string.Empty;

        public List<string> Roles { get; set; } = new();
    }

    public class InvitationPreviewResponse
    {
        public string OrganizationName { get; set; } = string.Empty;

        public string InviterName { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public DateTime ExpiresAt { get; set; }

        public List<InvitationPreviewLocation> Locations { get; set; } = new();
    }

    public class AcceptInvitationRequest
    {
        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(200, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string Token { get; set; } = string.Empty;
    }

    /// <summary>Who joined and where, so the caller can start that person's session.</summary>
    public record AcceptedInvitation(Guid UserId, Guid OrganizationId);

    public class AcceptInvitationWithAccountRequest
    {
        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(200, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string Token { get; set; } = string.Empty;

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(100, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(100, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string LastName { get; set; } = string.Empty;

        private string? _phoneNumber;

        [Phone(ErrorMessage = "PhoneAttribute_ValidationError")]
        [MaxLength(20, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string? PhoneNumber
        {
            get => _phoneNumber;
            set => _phoneNumber = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [PasswordRules]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(20, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string TermsVersion { get; set; } = string.Empty;

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(20, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string PrivacyPolicyVersion { get; set; } = string.Empty;
    }
}
