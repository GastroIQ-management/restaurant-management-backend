using RestaurantManagement.Modules.Identity.Models.Common;
using RestaurantManagement.Modules.Identity.Models.Passwords;

namespace RestaurantManagement.Modules.Identity.Services.Passwords
{
    public interface IPasswordResetService
    {
        /// <summary>Sends a reset code to an eligible account; always returns the same acknowledgement (task T6).</summary>
        Task<MessageResponse> RequestResetCodeAsync(ForgotPasswordRequest request);

        /// <summary>Replaces the password with a valid code and ends every session of the user (task T7).</summary>
        Task<MessageResponse> ResetPasswordAsync(ResetPasswordRequest request);

        /// <summary>Tells whether the code would reset the password, without using it; a wrong code counts toward the reset lock.</summary>
        Task<MessageResponse> CheckResetCodeAsync(CheckResetCodeRequest request);
    }
}
