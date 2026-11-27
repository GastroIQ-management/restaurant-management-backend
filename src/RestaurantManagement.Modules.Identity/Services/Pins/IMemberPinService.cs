using RestaurantManagement.Modules.Identity.Models.Pins;

namespace RestaurantManagement.Modules.Identity.Services.Pins
{
    /// <summary>
    /// The tablet PIN of a membership in the token organization. A member sets their own (current password
    /// required); a manager sets or clears another member's under the delegation rules. Never returns or logs the PIN.
    /// </summary>
    public interface IMemberPinService
    {
        Task<MemberPinResponse> SetOwnAsync(SetOwnPinRequest request);

        Task<MemberPinResponse> SetAsync(Guid userId, string pin);

        Task<MemberPinResponse> ClearAsync(Guid userId);
    }
}
