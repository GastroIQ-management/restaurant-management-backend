using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using RestaurantManagement.Modules.Organization.Data;
using RestaurantManagement.Modules.Organization.Models;
using RestaurantManagement.Shared;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Data.Tenancy;
using RestaurantManagement.Shared.Services.AuditLog;

namespace RestaurantManagement.Modules.Organization.Services.Organizations
{
    public class OnboardingService : IOnboardingService
    {
        public OnboardingService(
            OrganizationDbContext orgDb,
            IAccessGuard accessGuard,
            ITenantContext tenantContext,
            IStringLocalizer<SharedResource> localizer,
            ILogger<OnboardingService> logger,
            IAuditLog auditLog,
            TimeProvider timeProvider)
        {
        }

        public Task<OrganizationResponse> CompleteOnboardingAsync(Guid userId) => throw new NotImplementedException();
    }
}
