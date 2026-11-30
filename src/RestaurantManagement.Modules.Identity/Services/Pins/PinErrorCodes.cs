using RestaurantManagement.Shared.Utils.Exceptions;

namespace RestaurantManagement.Modules.Identity.Services.Pins
{
    /// <summary>Error codes of this feature (the comment on each line is the value and status it answers).</summary>
    [ErrorCodeCatalog]
    public static class PinErrorCodes
    {
        // "auth.invalid_pin", 401
        public static ErrorCode InvalidPin { get; } = new("auth.invalid_pin", 401);

        // "pin.not_allowed_for_owner", 403
        public static ErrorCode NotAllowedForOwner { get; } = new("pin.not_allowed_for_owner", 403);
    }
}
