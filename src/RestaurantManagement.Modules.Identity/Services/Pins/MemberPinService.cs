using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Entities.Members;
using RestaurantManagement.Modules.Identity.Models.Pins;
using RestaurantManagement.Modules.Identity.Services.Members;
using RestaurantManagement.Modules.Identity.Services.Passwords;
using RestaurantManagement.Modules.Identity.Services.Registration;
using RestaurantManagement.Shared;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Data.Tenancy;
using RestaurantManagement.Shared.Services.AuditLog;
using RestaurantManagement.Shared.Utils.Exceptions;

namespace RestaurantManagement.Modules.Identity.Services.Pins
{
    public class MemberPinService : IMemberPinService
    {
        private readonly IdentityDbContext _db;
        private readonly ITenantContext _tenantContext;
        private readonly ICurrentUser _currentUser;
        private readonly IPasswordHasher _passwordHasher;
        private readonly IVerificationCodeHasher _codeHasher;
        private readonly IAuditLog _auditLog;
        private readonly IStringLocalizer<SharedResource> _localizer;
        private readonly ILogger<MemberPinService> _logger;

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
            _db = db;
            _tenantContext = tenantContext;
            _currentUser = currentUser;
            _passwordHasher = passwordHasher;
            _codeHasher = codeHasher;
            _auditLog = auditLog;
            _localizer = localizer;
            _logger = logger;
        }

        public async Task<MemberPinResponse> SetOwnAsync(SetOwnPinRequest request)
        {
            var organizationId = RequireOrganizationId();
            var userId = _currentUser.UserId
                ?? throw new BusinessException(ErrorCodes.Unauthorized, _localizer["UnauthorizedMessage"].Value);
            var member = await RequireMemberAsync(userId, organizationId);
            if (member.IsOwner)
                throw new BusinessException(PinErrorCodes.NotAllowedForOwner, _localizer["PinNotAllowedForOwner"].Value);

            await RequirePasswordAsync(userId, request.CurrentPassword);
            return await StoreAsync(member, request.Pin);
        }

        public Task<MemberPinResponse> SetAsync(Guid userId, string pin) => throw new NotImplementedException();

        public Task<MemberPinResponse> ClearAsync(Guid userId) => throw new NotImplementedException();

        private Guid RequireOrganizationId()
        {
            return _tenantContext.OrganizationId
                ?? throw new BusinessException(ErrorCodes.OrganizationRequired, _localizer["OrganizationRequired"].Value);
        }

        private async Task<OrganizationMember> RequireMemberAsync(Guid userId, Guid organizationId)
        {
            return await _db.OrganizationMembers.FirstOrDefaultAsync(m => m.UserId == userId && m.OrganizationId == organizationId)
                ?? throw new BusinessException(MemberErrorCodes.NotFound, _localizer["UserNotMemberOfOrganization"].Value);
        }

        private async Task RequirePasswordAsync(Guid userId, string password)
        {
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null || !user.IsActive || !user.IsVerified || !_passwordHasher.Verify(password, user.PasswordHash))
                throw new BusinessException(ErrorCodes.Unauthorized, _localizer["UnauthorizedMessage"].Value);
        }

        // A null PIN clears it. The salt is the membership, so the same digits differ between organizations.
        private async Task<MemberPinResponse> StoreAsync(OrganizationMember member, string? pin)
        {
            var now = DateTime.UtcNow;
            member.PinHash = pin is null ? null : _codeHasher.ComputeHash(member.Id, pin);
            member.PinSetAt = pin is null ? null : now;
            member.UpdatedAt = now;
            await _db.SaveChangesAsync();
            await RecordChangeAsync(member.UserId, pin is null ? "cleared" : "set");
            return new MemberPinResponse { UserId = member.UserId, HasPin = member.PinHash is not null, PinSetAt = member.PinSetAt };
        }

        // The change is already saved; a failed audit write must not undo it or fail the request.
        private async Task RecordChangeAsync(Guid userId, string change)
        {
            try
            {
                await _auditLog.RecordAsync(new AuditEntryDto
                {
                    Action = AuditActions.MemberPinChanged,
                    EntityType = "Member",
                    EntityId = userId,
                    After = change
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to record the PIN change of member {UserId}.", userId);
            }
        }
    }
}
