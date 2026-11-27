using RestaurantManagement.Modules.Identity.Models.Devices;

namespace RestaurantManagement.Modules.Identity.Services.Devices
{
    /// <summary>
    /// Shared tablets of the token organization. Only password sessions manage devices: a location-bound
    /// pass is refused with 403. Never returns a stored token.
    /// </summary>
    public interface IDeviceService
    {
        Task<EnrolledDeviceResponse> EnrollAsync(EnrollDeviceRequest request);

        Task<List<DeviceResponse>> ListAsync();

        Task<DeviceResponse> MoveAsync(Guid deviceId, MoveDeviceRequest request);

        Task RevokeAsync(Guid deviceId);
    }
}
