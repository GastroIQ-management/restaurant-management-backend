using RestaurantManagement.Modules.Identity.Models.Pins;
using RestaurantManagement.Modules.Identity.Models.Sessions;

namespace RestaurantManagement.Modules.Identity.Services.Pins
{
    /// <summary>
    /// Sign-in on an enrolled tablet. Both calls are public: the device token (the readable token, as sent in the
    /// <c>X-Device-Token</c> header) identifies the device, and so the organization and the location.
    /// </summary>
    public interface IPinSignInService
    {
        /// <summary>Who may sign in on this device; a missing, unknown or revoked token is refused with 401 <c>device.invalid</c>.</summary>
        Task<PinSignInMembersResponse> ListMembersAsync(string? deviceToken);

        /// <summary>Checks the PIN, counts failures and locks, and starts a PIN session; every PIN refusal is one 401 <c>auth.invalid_pin</c>.</summary>
        Task<SessionResult> LoginAsync(string? deviceToken, PinLoginRequest request, ClientInfo client);
    }
}
