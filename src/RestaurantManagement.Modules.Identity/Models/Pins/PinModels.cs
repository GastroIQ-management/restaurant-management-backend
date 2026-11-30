using System.ComponentModel.DataAnnotations;

namespace RestaurantManagement.Modules.Identity.Models.Pins
{
    // The user comes only from the token, so this model never carries a user ID.
    public class SetOwnPinRequest
    {
        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [PinRules]
        public string Pin { get; set; } = string.Empty;

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        public string CurrentPassword { get; set; } = string.Empty;
    }

    // The target member comes from the route.
    public class SetMemberPinRequest
    {
        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [PinRules]
        public string Pin { get; set; } = string.Empty;
    }

    public class MemberPinResponse
    {
        public Guid UserId { get; set; }

        public bool HasPin { get; set; }

        public DateTime? PinSetAt { get; set; }
    }

    // The tablet's list of who may sign in (plan 2026-11-26-pin-sign-in, T1).
    public class PinSignInMembersResponse
    {
        public Guid LocationId { get; set; }

        public string LocationName { get; set; } = string.Empty;

        public List<PinSignInMember> Members { get; set; } = new();
    }

    // First name and last-name initial only ("Ana S."), with the ID needed to sign in.
    public class PinSignInMember
    {
        public Guid UserId { get; set; }

        public string DisplayName { get; set; } = string.Empty;
    }

    // The sign-in body. The device comes from the X-Device-Token header, never from the body.
    public class PinLoginRequest
    {
        [NotEmptyGuid]
        public Guid UserId { get; set; }

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(PinRulesAttribute.Length, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string Pin { get; set; } = string.Empty;
    }
}
