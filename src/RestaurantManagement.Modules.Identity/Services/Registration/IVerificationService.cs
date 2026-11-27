using RestaurantManagement.Modules.Identity.Models.Common;
using RestaurantManagement.Modules.Identity.Models.Registration;

namespace RestaurantManagement.Modules.Identity.Services.Registration
{
    public interface IVerificationService
    {
        /// <summary>Verifies the email with the code and returns the ID of the verified user, so the caller can start a session.</summary>
        Task<Guid> VerifyEmailAsync(VerifyEmailRequest request);
        Task<MessageResponse> ResendVerificationCodeAsync(ResendVerificationRequest request);
    }
}
