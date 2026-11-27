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
}
