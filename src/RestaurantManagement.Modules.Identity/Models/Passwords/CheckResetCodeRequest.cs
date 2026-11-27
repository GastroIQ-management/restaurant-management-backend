namespace RestaurantManagement.Modules.Identity.Models.Passwords
{
    // Stub: the implementer adds the validation and normalization of ResetPasswordRequest (email and code).
    public class CheckResetCodeRequest
    {
        public string Email { get; set; } = string.Empty;

        public string Code { get; set; } = string.Empty;
    }
}
