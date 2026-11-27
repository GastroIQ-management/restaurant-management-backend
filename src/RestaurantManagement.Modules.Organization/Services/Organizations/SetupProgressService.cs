using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using RestaurantManagement.Modules.Organization.Data;
using RestaurantManagement.Modules.Organization.Models;
using RestaurantManagement.Shared;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Data.Tenancy;
using RestaurantManagement.Shared.Services.Setup;
using RestaurantManagement.Shared.Utils.Exceptions;

namespace RestaurantManagement.Modules.Organization.Services.Organizations
{
    public class SetupProgressService : ISetupProgressService
    {
        private readonly OrganizationDbContext _orgDb;
        private readonly IAccessGuard _accessGuard;
        private readonly ITenantContext _tenantContext;
        private readonly IEnumerable<ISetupStepSource> _stepSources;
        private readonly IStringLocalizer<SharedResource> _localizer;

        public SetupProgressService(
            OrganizationDbContext orgDb,
            IAccessGuard accessGuard,
            ITenantContext tenantContext,
            IEnumerable<ISetupStepSource> stepSources,
            IStringLocalizer<SharedResource> localizer)
        {
            _orgDb = orgDb;
            _accessGuard = accessGuard;
            _tenantContext = tenantContext;
            _stepSources = stepSources;
            _localizer = localizer;
        }

        public async Task<SetupProgressResponse> GetSetupProgressAsync(CancellationToken cancellationToken)
        {
            var organizationId = _tenantContext.OrganizationId
                ?? throw new BusinessException(ErrorCodes.OrganizationRequired, _localizer["OrganizationRequired"].Value);

            var organization = await _orgDb.Organizations.FirstOrDefaultAsync(o => o.Id == organizationId, cancellationToken)
                ?? throw new BusinessException(ErrorCodes.OrganizationNotFound, _localizer["OrganizationNotFound"].Value);

            await _accessGuard.RequireOwnerAsync();

            var response = new SetupProgressResponse { OnboardingCompletedAt = organization.OnboardingCompletedAt };
            foreach (var source in _stepSources.OrderBy(s => s.Order))
            {
                var done = await source.IsDoneAsync(organizationId, cancellationToken);
                response.Steps.Add(new SetupStepResponse { Key = source.Key, Done = done });
            }

            return response;
        }
    }
}
