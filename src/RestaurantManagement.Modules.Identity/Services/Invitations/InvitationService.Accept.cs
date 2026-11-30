using RestaurantManagement.Modules.Identity.Services.Members;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Entities.Invitations;
using RestaurantManagement.Modules.Identity.Entities.Members;
using RestaurantManagement.Modules.Identity.Entities.Users;
using RestaurantManagement.Modules.Identity.Models.Invitations;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Shared.Data.Idempotency;
using RestaurantManagement.Shared.Utils.Exceptions;

namespace RestaurantManagement.Modules.Identity.Services.Invitations
{
    // Accepting an invitation: the token carries no organization, so the invitation is found by its
    // fingerprint alone (Identity has no query filter) and the rows are written under its tenant scope.
    public partial class InvitationService
    {
        public async Task AcceptAsync(AcceptInvitationRequest request)
        {
            var invitation = await FindOpenAsync(request.Token);
            var userId = _currentUser.UserId ?? throw new BusinessException(ErrorCodes.AccessDenied, _localizer["AccessDenied"].Value);
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId)
                ?? throw new BusinessException(ErrorCodes.AccessDenied, _localizer["AccessDenied"].Value);
            if (!string.Equals(user.Email, invitation.Email, StringComparison.OrdinalIgnoreCase))
                throw new BusinessException(InvitationErrorCodes.ForAnotherAccount, _localizer["InvitationForAnotherAccount"].Value);

            await JoinAsync(invitation, user.Id, newUser: null, consents: null);
        }

        public async Task<AcceptedInvitation> AcceptWithNewAccountAsync(AcceptInvitationWithAccountRequest request, ClientInfo client)
        {
            var invitation = await FindOpenAsync(request.Token);
            if (await _db.Users.AnyAsync(u => u.Email.ToLower() == invitation.Email))
                throw new BusinessException(InvitationErrorCodes.AccountExists, _localizer["InvitationAccountExistsSignIn"].Value);

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var user = new User
            {
                Id = Guid.NewGuid(),
                Email = invitation.Email,
                PasswordHash = _passwordHasher.Hash(request.Password),
                FirstName = request.FirstName.Trim(),
                LastName = request.LastName.Trim(),
                PhoneNumber = request.PhoneNumber,
                IsActive = true,
                IsVerified = true,
                CreatedAt = now,
                UpdatedAt = now
            };
            try
            {
                var consents = UserConsent.ForNewAccount(user.Id, request.TermsVersion, request.PrivacyPolicyVersion, now, client.IpAddress);
                await JoinAsync(invitation, user.Id, user, consents);
                return new AcceptedInvitation(user.Id, invitation.OrganizationId);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { ConstraintName: IdentityDbContext.UniqueEmailIndexName })
            {
                throw new BusinessException(InvitationErrorCodes.AccountExists, _localizer["InvitationAccountExistsSignIn"].Value);
            }
        }

        // Unknown, expired, used, replaced and cancelled links all give the same answer.
        private async Task<OrganizationInvitation> FindOpenAsync(string token)
        {
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var hash = InvitationTokens.Hash(token ?? string.Empty);
            return await _db.OrganizationInvitations.AsNoTracking().FirstOrDefaultAsync(i => i.TokenHash == hash
                    && i.UsedAt == null && i.CancelledAt == null && i.ReplacedAt == null && i.ExpiresAt > now)
                ?? throw new BusinessException(InvitationErrorCodes.LinkInvalid, _localizer["InvitationLinkInvalid"].Value);
        }

        private async Task JoinAsync(OrganizationInvitation invitation, Guid userId, User? newUser, IEnumerable<UserConsent>? consents)
        {
            using var scope = _tenantScope.Begin(invitation.OrganizationId);
            await using var transaction = await JoinableTransaction.BeginOrJoinAsync(_db);
            if (await _db.OrganizationMembers.AnyAsync(m => m.UserId == userId && m.OrganizationId == invitation.OrganizationId))
                throw new BusinessException(MemberErrorCodes.AlreadyMember, _localizer["AlreadyMemberOfOrganization"].Value);

            // One conditional update claims the link, so two requests at once join once.
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var claimed = await _db.OrganizationInvitations.Where(i => i.Id == invitation.Id
                    && i.UsedAt == null && i.CancelledAt == null && i.ReplacedAt == null && i.ExpiresAt > now)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.UsedAt, now).SetProperty(i => i.UpdatedAt, now));
            if (claimed != 1)
                throw new BusinessException(InvitationErrorCodes.LinkInvalid, _localizer["InvitationLinkInvalid"].Value);

            if (newUser is not null)
                _db.Users.Add(newUser);
            if (consents is not null)
                _db.UserConsents.AddRange(consents);
            await AddMembershipAsync(invitation, userId, now);
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        private async Task AddMembershipAsync(OrganizationInvitation invitation, Guid userId, DateTime now)
        {
            _db.OrganizationMembers.Add(new OrganizationMember
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                OrganizationId = invitation.OrganizationId,
                IsOwner = false,
                CreatedAt = now,
                UpdatedAt = now
            });
            var levels = await _db.OrganizationInvitationLevels.Where(l => l.InvitationId == invitation.Id).ToListAsync();
            var roles = await _db.OrganizationInvitationRoles.Where(r => r.InvitationId == invitation.Id).ToListAsync();
            _db.MemberLocationLevels.AddRange(levels.Select(l => new MemberLocationLevel
            {
                Id = Guid.NewGuid(),
                OrganizationId = invitation.OrganizationId,
                UserId = userId,
                LocationId = l.LocationId,
                Module = l.Module,
                Level = l.Level,
                CreatedAt = now,
                UpdatedAt = now
            }));
            _db.MemberLocationRoles.AddRange(roles.Select(r => new MemberLocationRole
            {
                Id = Guid.NewGuid(),
                OrganizationId = invitation.OrganizationId,
                UserId = userId,
                LocationId = r.LocationId,
                RoleId = r.RoleId,
                CreatedAt = now,
                UpdatedAt = now
            }));
        }
    }
}
