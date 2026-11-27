using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Models.Pins;
using RestaurantManagement.Modules.Identity.Services.Members;
using RestaurantManagement.Modules.Identity.Services.Passwords;
using RestaurantManagement.Modules.Identity.Services.Registration;
using RestaurantManagement.Shared;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Data.Tenancy;
using RestaurantManagement.Shared.Services.AuditLog;

namespace RestaurantManagement.Modules.Identity.Services.Pins
{
    /// <summary>STUB: every method throws until the task is implemented.</summary>
    public class MemberPinService : IMemberPinService
    {
        public MemberPinService(
            IdentityDbContext db,
            ITenantContext tenantContext,
            ICurrentUser currentUser,
            IPasswordHasher passwordHasher,
            IVerificationCodeHasher codeHasher,
            IMemberDelegationRules rules,
            IAuditLog auditLog,
            IStringLocalizer<SharedResource> localizer,
            ILogger<MemberPinService> logger)
        {
        }

        public Task<MemberPinResponse> SetOwnAsync(SetOwnPinRequest request) => throw new NotImplementedException();

        public Task<MemberPinResponse> SetAsync(Guid userId, string pin) => throw new NotImplementedException();

        public Task<MemberPinResponse> ClearAsync(Guid userId) => throw new NotImplementedException();
    }
}
