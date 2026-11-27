using Microsoft.Extensions.Localization;
using RestaurantManagement.Modules.Organization.Data;
using RestaurantManagement.Modules.Organization.Models;
using RestaurantManagement.Shared;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Data.Tenancy;
using RestaurantManagement.Shared.Services.Setup;

namespace RestaurantManagement.Modules.Organization.Services.Organizations
{
    public class SetupProgressService : ISetupProgressService
    {
        public SetupProgressService(
            OrganizationDbContext orgDb,
            IAccessGuard accessGuard,
            ITenantContext tenantContext,
            IEnumerable<ISetupStepSource> stepSources,
            IStringLocalizer<SharedResource> localizer)
        {
        }

        public Task<SetupProgressResponse> GetSetupProgressAsync(CancellationToken cancellationToken)
            => throw new NotImplementedException();
    }
}
