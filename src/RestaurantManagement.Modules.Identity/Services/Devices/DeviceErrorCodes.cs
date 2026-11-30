using RestaurantManagement.Shared.Utils.Exceptions;

namespace RestaurantManagement.Modules.Identity.Services.Devices
{
    /// <summary>Error codes of this feature (the comment on each line is the value and status it answers).</summary>
    [ErrorCodeCatalog]
    public static class DeviceErrorCodes
    {
        // "device.invalid", 401
        public static ErrorCode Invalid { get; } = new("device.invalid", 401);

        // "device.location_closed", 400
        public static ErrorCode LocationClosed { get; } = new("device.location_closed", 400);

        // "device.not_found", 404
        public static ErrorCode NotFound { get; } = new("device.not_found", 404);
    }
}
