using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using RestaurantManagement.Modules.Organization.Data;
using RestaurantManagement.Modules.Organization.Models;
using RestaurantManagement.Shared;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Data.Tenancy;
using RestaurantManagement.Shared.Services.AuditLog;
using RestaurantManagement.Shared.Utils.Exceptions;

namespace RestaurantManagement.Modules.Organization.Services.Organizations
{
    public class OnboardingService : IOnboardingService
    {
        private readonly OrganizationDbContext _orgDb;
        private readonly IAccessGuard _accessGuard;
        private readonly ITenantContext _tenantContext;
        private readonly IStringLocalizer<SharedResource> _localizer;
        private readonly ILogger<OnboardingService> _logger;
        private readonly IAuditLog _auditLog;
        private readonly TimeProvider _timeProvider;

        public OnboardingService(
            OrganizationDbContext orgDb,
            IAccessGuard accessGuard,
            ITenantContext tenantContext,
            IStringLocalizer<SharedResource> localizer,
            ILogger<OnboardingService> logger,
            IAuditLog auditLog,
            TimeProvider timeProvider)
        {
            _orgDb = orgDb;
            _accessGuard = accessGuard;
            _tenantContext = tenantContext;
            _localizer = localizer;
            _logger = logger;
            _auditLog = auditLog;
            _timeProvider = timeProvider;
        }

        public async Task<OrganizationResponse> CompleteOnboardingAsync(Guid userId)
        {
            var organizationId = _tenantContext.OrganizationId
                ?? throw new BusinessException(ErrorCodes.OrganizationRequired, _localizer["OrganizationRequired"].Value);

            var organization = await _orgDb.Organizations.Include(o => o.Settings).FirstOrDefaultAsync(o => o.Id == organizationId)
                ?? throw new BusinessException(ErrorCodes.OrganizationNotFound, _localizer["OrganizationNotFound"].Value);

            await _accessGuard.RequireOwnerAsync();

            if (organization.OnboardingCompletedAt is null)
            {
                var now = _timeProvider.GetUtcNow().UtcDateTime;
                organization.OnboardingCompletedAt = now;
                organization.UpdatedAt = now;
                await _orgDb.SaveChangesAsync();
                await RecordCompletionAsync(organization.Id, now);
            }

            return OrganizationMapper.ToResponse(organization, organization.Settings);
        }

        // The completion is already saved; a failed audit write must not undo it or fail the request.
        private async Task RecordCompletionAsync(Guid organizationId, DateTime completedAt)
        {
            try
            {
                await _auditLog.RecordAsync(new AuditEntryDto
                {
                    Action = AuditActions.OrganizationOnboardingCompleted,
                    EntityType = "Organization",
                    EntityId = organizationId,
                    Before = null,
                    After = JsonSerializer.Serialize(new { onboardingCompletedAt = completedAt })
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to record the onboarding completion for organization {OrganizationId}.", organizationId);
            }
        }
    }
}
