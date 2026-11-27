using RestaurantManagement.Modules.Organization.Models;

namespace RestaurantManagement.Modules.Organization.Services.Organizations
{
    public interface ISetupProgressService
    {
        /// <summary>
        /// The Owner's setup checklist for the token organization: the onboarding completion time and one step per registered source, in order.
        /// </summary>
        Task<SetupProgressResponse> GetSetupProgressAsync(CancellationToken cancellationToken);
    }
}
