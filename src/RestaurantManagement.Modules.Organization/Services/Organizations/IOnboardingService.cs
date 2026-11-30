using RestaurantManagement.Modules.Organization.Models;

namespace RestaurantManagement.Modules.Organization.Services.Organizations
{
    public interface IOnboardingService
    {
        /// <summary>
        /// Records that the Owner finished onboarding for the token organization. Completing again keeps the first time.
        /// </summary>
        Task<OrganizationResponse> CompleteOnboardingAsync(Guid userId);
    }
}
