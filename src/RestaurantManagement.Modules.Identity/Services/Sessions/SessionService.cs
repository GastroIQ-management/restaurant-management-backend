using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Sentry;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Entities.Users;
using RestaurantManagement.Modules.Identity.Services.Lockout;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Shared;
using RestaurantManagement.Shared.Options;
using RestaurantManagement.Shared.Services.Organization;
using RestaurantManagement.Shared.Utils.Exceptions;
using RestaurantManagement.Modules.Identity.Services.Passwords;

namespace RestaurantManagement.Modules.Identity.Services.Sessions
{
    public class SessionService : ISessionService
    {
        // A valid bcrypt hash (at the production work factor) for a password nobody knows.
        // Verifying against it when no user row exists keeps login's response time and code
        // path the same whether or not the email is registered.
        private const string DummyPasswordHash = "$2a$12$z5AP5prcIZEKwcL7mduukuQ20TNSkKv4d3UTPLfXQSYByQbNKlPUG";

        private const string OrganizationRequiredKey = "OrganizationRequired";
        private const string NotMemberKey = "UserNotMemberOfOrganization";
        private const string InvalidSessionKey = "InvalidOrExpiredToken";

        private readonly IdentityDbContext _db;
        private readonly SecurityOptions _securityOptions;
        private readonly IStringLocalizer<SharedResource> _localizer;
        private readonly IHub _hub;
        private readonly OrganizationMembership _organizations;
        private readonly LoginLockout _lockout;
        private readonly IRefreshTokenService _refreshTokens;
        private readonly AccessTokenFactory _accessTokens;
        private readonly IPasswordHasher _passwordHasher;

        public SessionService(
            IdentityDbContext db,
            IOptions<SecurityOptions> securityOptions,
            IOptions<JwtOptions> jwtOptions,
            IStringLocalizer<SharedResource> localizer,
            IHub hub,
            IOrganizationLookup organizationLookup,
            IRefreshTokenService refreshTokenService,
            IPasswordHasher passwordHasher)
        {
            _db = db;
            _securityOptions = securityOptions.Value;
            _localizer = localizer;
            _hub = hub;
            _organizations = new OrganizationMembership(db, organizationLookup);
            _lockout = new LoginLockout(db, _securityOptions);
            _refreshTokens = refreshTokenService;
            _accessTokens = new AccessTokenFactory(jwtOptions.Value);
            _passwordHasher = passwordHasher;
        }

        public async Task LogoutAsync(string? refreshToken)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
                return;

            // Unknown or already revoked tokens are not an error: logout answers the same either way.
            await _refreshTokens.RevokeAsync(refreshToken);
        }

        public async Task LogoutAllAsync(Guid userId)
            => await _refreshTokens.RevokeAllForUserAsync(userId);

        public async Task<SessionResult> LoginAsync(LoginRequest request, ClientInfo client, string? previousRefreshToken)
        {
            var email = request.Email.Trim().ToLowerInvariant();
            var user = await _db.Users
                .FirstOrDefaultAsync(u => u.Email == email);

            // 🔑 Always verify a password, even when no user row exists, so an unregistered
            // email does equivalent work to a wrong password for a real account.
            var passwordHash = user?.PasswordHash ?? DummyPasswordHash;
            var isPasswordValid = _passwordHasher.Verify(request.Password, passwordHash);

            // A locked account or address is not told it is locked, and attempts while locked are not counted.
            var isLocked = user != null && await _lockout.IsLockedAsync(user, client.IpAddress);

            if (user != null && !isLocked && !isPasswordValid)
                await RecordFailedAttemptAsync(user, client.IpAddress);

            // 🔑 Unknown emails and locked accounts run the same database commands as a wrong password,
            // so response time doesn't reveal which emails have an account.
            if (user == null || isLocked)
                await SimulateFailedAttemptAsync(user == null, client.IpAddress);

            // Unknown email, wrong password, locked and deactivated accounts all collapse into the
            // same response so none of them can be told apart from the outside.
            if (user == null || isLocked || !isPasswordValid || !user.IsActive)
                throw new BusinessException(SessionErrorCodes.InvalidCredentials, _localizer["InvalidEmailOrPassword"].Value);

            // Only someone who proved the password learns the account is unverified. Nothing is stored or
            // cleared; the simulated failure keeps the database work equal to a wrong password.
            if (!user.IsVerified)
            {
                await SimulateFailedAttemptAsync(false, client.IpAddress);
                throw new BusinessException(SessionErrorCodes.EmailNotVerified, _localizer["EmailNotVerified"].Value);
            }

            // A correct password restarts this address's count; the account's count ages out of its window.
            await _lockout.ClearAddressAsync(user, client.IpAddress);

            // The lock has expired (a live one refused the login above), so the stale end time goes.
            user.LockedUntil = null;
            user.LastLoginAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            // The browser's earlier session ends only once the new login is accepted.
            if (!string.IsNullOrWhiteSpace(previousRefreshToken))
                await _refreshTokens.RevokeAsync(previousRefreshToken);

            // Issued only after every check passed, so a refused login leaves no token behind.
            return await BuildSessionAsync(user, null, client);
        }

        public async Task<SessionResult> StartSessionAsync(Guid userId, Guid? organizationId, ClientInfo client)
        {
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null || !user.IsActive || !user.IsVerified)
                throw InvalidSession();

            // Same generic refusal as any invalid session, so it never reveals whether the organization exists.
            if (organizationId.HasValue && !await _organizations.IsMemberOfAsync(user.Id, organizationId.Value))
                throw InvalidSession();

            // The organization is set explicitly, so the token never depends on how many memberships exist.
            return await BuildSessionAsync(user, organizationId, client);
        }

        public async Task<SessionResult> StartPinSessionAsync(
            Guid userId, Guid organizationId, Guid locationId, Guid deviceId, ClientInfo client)
        {
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null || !user.IsActive || !user.IsVerified)
                throw InvalidSession();

            var issued = await _refreshTokens.IssuePinSessionAsync(
                userId, organizationId, locationId, deviceId, client.DeviceDescription, client.IpAddress);
            return await BuildResultAsync(user, issued, organizationId, locationId);
        }

        private async Task<SessionResult> BuildSessionAsync(User user, Guid? organizationId, ClientInfo client)
        {
            var issued = await _refreshTokens.IssueAsync(user.Id, organizationId, client.DeviceDescription, client.IpAddress);
            return await BuildResultAsync(user, issued, organizationId, null);
        }

        private async Task<SessionResult> BuildResultAsync(
            User user, IssuedRefreshToken issued, Guid? organizationId, Guid? locationId)
        {
            var memberOrganizationIds = await _organizations.GetOrganizationIdsAsync(user.Id);
            var organizations = await _organizations.GetActiveChoicesAsync(memberOrganizationIds);

            var auth = SessionResults.BuildAuth(user, _accessTokens.Create(user, memberOrganizationIds, organizationId, locationId));
            auth.PhoneNumber = null;
            auth.Organizations = organizations;
            auth.LocationId = locationId;

            return SessionResults.Build(auth, issued);
        }

        public async Task<SessionResult> RefreshTokenAsync(string? refreshToken)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
                throw InvalidSession();

            var rotated = await _refreshTokens.RotateAsync(refreshToken);
            if (rotated == null)
                throw InvalidSession();

            var user = await _db.Users
                .FirstOrDefaultAsync(u => u.Id == rotated.UserId);

            // Same gates as login, so a refresh token can't outlive deactivation, unverified or locked state.
            var isLocked = user != null && user.LockedUntil.HasValue && user.LockedUntil > DateTime.UtcNow;
            var membershipLost = user != null && rotated.OrganizationId.HasValue && !await _organizations.IsMemberOfAsync(user!.Id, rotated.OrganizationId.Value);
            var pinSessionLost = user != null && rotated.DeviceId.HasValue && !await IsPinSessionStillValidAsync(rotated);
            if (user == null || !user.IsActive || !user.IsVerified || isLocked || membershipLost || pinSessionLost)
            {
                // The replacement was already issued; revoke it so no active token is left behind.
                await _refreshTokens.RevokeAsync(rotated.Token);
                throw InvalidSession();
            }

            var memberOrganizationIds = await _organizations.GetOrganizationIdsAsync(user.Id);
            var auth = SessionResults.BuildAuth(user, _accessTokens.Create(user, memberOrganizationIds, rotated.OrganizationId, rotated.LocationId));
            auth.LocationId = rotated.LocationId;
            return SessionResults.Build(auth, rotated);
        }

        // A PIN session ends with its device (revoked or moved) or with the member's PIN.
        private async Task<bool> IsPinSessionStillValidAsync(IssuedRefreshToken token)
        {
            var deviceOk = await _db.Devices.AnyAsync(d =>
                d.Id == token.DeviceId && d.OrganizationId == token.OrganizationId && d.RevokedAt == null && d.LocationId == token.LocationId);
            return deviceOk && await _db.OrganizationMembers.AnyAsync(m =>
                m.UserId == token.UserId && m.OrganizationId == token.OrganizationId && m.PinHash != null);
        }

        public async Task<SessionResult> SelectOrganizationAsync(
            Guid userId, SelectOrganizationRequest request, string? refreshToken, ClientInfo client)
        {
            if (request.OrganizationId == Guid.Empty)
                throw new BusinessException(SessionErrorCodes.SelectOrganizationRequired, _localizer[OrganizationRequiredKey].Value);

            // The device belongs to one organization, so a PIN session cannot switch; nothing is rotated or revoked.
            if (!string.IsNullOrWhiteSpace(refreshToken) && await _refreshTokens.IsPinSessionAsync(refreshToken))
                throw InvalidSession();

            var user = await _db.Users
                .FirstOrDefaultAsync(u => u.Id == userId);

            var isLocked = user != null && user.LockedUntil.HasValue && user.LockedUntil > DateTime.UtcNow;
            if (user == null || !user.IsActive || !user.IsVerified || isLocked)
                throw InvalidSession();

            // Same rejection for non-member, unknown and inactive organizations so none can be told apart.
            if (!await _organizations.CanSelectAsync(user, request.OrganizationId))
                throw new BusinessException(SessionErrorCodes.NotAMember, _localizer[NotMemberKey].Value);

            user.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            // Only the caller's own active cookie may be rotated; starting a new session here would restart the 30 days.
            var issued = string.IsNullOrWhiteSpace(refreshToken)
                ? null
                : await _refreshTokens.RotateAsync(refreshToken, request.OrganizationId, userId);
            if (issued == null)
                throw InvalidSession();

            var memberOrganizationIds = await _organizations.GetOrganizationIdsAsync(user.Id);
            return SessionResults.Build(SessionResults.BuildAuth(user, _accessTokens.Create(user, memberOrganizationIds, request.OrganizationId)), issued);
        }

        private BusinessException InvalidSession()
            => new(SessionErrorCodes.InvalidOrExpiredSession, _localizer[InvalidSessionKey].Value);

        private async Task SimulateFailedAttemptAsync(bool isUnknownEmail, string? ipAddress)
        {
            if (isUnknownEmail)
                await _lockout.SimulateLockCheckAsync(ipAddress);

            await _lockout.SimulateFailureAsync(ipAddress);
        }

        private async Task RecordFailedAttemptAsync(User user, string? ipAddress)
        {
            if (await _lockout.RecordFailureAsync(user, ipAddress) != LockOutcome.None)
                ReportLockout(user);
        }

        // The user ID, never the email, so personal data stays out of Sentry.
        private void ReportLockout(User user)
        {
            _hub.CaptureEvent(new SentryEvent
            {
                Level = SentryLevel.Info,
                Message = new SentryMessage { Formatted = $"{_localizer["AccountLocked"].Value}: {user.Id}" }
            });
        }
    }
}
