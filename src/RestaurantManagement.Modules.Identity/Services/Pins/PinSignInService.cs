using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Entities.Devices;
using RestaurantManagement.Modules.Identity.Entities.Members;
using RestaurantManagement.Modules.Identity.Models.Pins;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Modules.Identity.Services.Devices;
using RestaurantManagement.Modules.Identity.Services.Invitations;
using RestaurantManagement.Modules.Identity.Services.Registration;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using RestaurantManagement.Shared;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Data.Tenancy;
using RestaurantManagement.Shared.Options;
using RestaurantManagement.Shared.Services.Organization;
using RestaurantManagement.Shared.Utils.Exceptions;

namespace RestaurantManagement.Modules.Identity.Services.Pins
{
    public class PinSignInService : IPinSignInService
    {
        private readonly IdentityDbContext _db;
        private readonly IVerificationCodeHasher _codeHasher;
        private readonly ISessionService _sessions;
        private readonly IOrganizationLookup _organizations;
        private readonly PinFailureWriter _failures;
        private readonly TimeProvider _clock;
        private readonly IStringLocalizer<SharedResource> _localizer;
        private readonly ITenantScope _tenantScope;

        public PinSignInService(
            IdentityDbContext db,
            IVerificationCodeHasher codeHasher,
            ISessionService sessions,
            IOrganizationLookup organizations,
            IOptions<SecurityOptions> security,
            TimeProvider clock,
            IStringLocalizer<SharedResource> localizer,
            ITenantScope? tenantScope = null)
        {
            _db = db;
            _codeHasher = codeHasher;
            _sessions = sessions;
            _organizations = organizations;
            _failures = new PinFailureWriter(db, security.Value);
            _clock = clock;
            _localizer = localizer;
            _tenantScope = tenantScope ?? new TenantScope();
        }

        public async Task<PinSignInMembersResponse> ListMembersAsync(string? deviceToken)
        {
            var device = await RequireDeviceAsync(deviceToken);
            var seenAt = Now();
            await _db.Devices.Where(d => d.Id == device.Id && d.OrganizationId == device.OrganizationId)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.LastSeenAt, seenAt));

            // Identity has no query filter, so every query below is scoped to the device's organization here.
            var people = await (from member in EligibleMembers(device)
                                join user in _db.Users on member.UserId equals user.Id
                                select new { user.Id, user.FirstName, user.LastName })
                .ToListAsync();
            // The caller has no token, so the device's organization is the scope the location lookup filters by.
            using var scope = _tenantScope.Begin(device.OrganizationId);
            var location = await _organizations.GetLocationAsync(device.LocationId);

            return new PinSignInMembersResponse
            {
                LocationId = device.LocationId,
                LocationName = location?.Name ?? string.Empty,
                Members = people
                    .Select(p => new PinSignInMember { UserId = p.Id, DisplayName = DisplayName(p.FirstName, p.LastName) })
                    .OrderBy(m => m.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                    .ToList()
            };
        }

        public async Task<SessionResult> LoginAsync(string? deviceToken, PinLoginRequest request, ClientInfo client)
        {
            var device = await RequireDeviceAsync(deviceToken);
            var now = Now();
            var member = await EligibleMembers(device).AsNoTracking().FirstOrDefaultAsync(m => m.UserId == request.UserId);

            // A locked attempt is refused without being counted, and looks like a wrong PIN.
            if (PinLockRules.IsLocked(device, now) || (member != null && PinLockRules.IsLocked(member, now)))
                throw InvalidPin();

            await ReserveAttemptAsync(device, member, now);

            if (member == null || !IsRightPin(member, request.Pin))
            {
                await LockWhenFullAsync(device, member, now);
                throw InvalidPin();
            }

            await _failures.ReleaseDeviceAttemptAsync(device.Id, device.OrganizationId);
            PinLockRules.RecordSuccess(member);
            await SaveMemberAsync(member);
            return await _sessions.StartPinSessionAsync(request.UserId, device.OrganizationId, device.LocationId, device.Id, client);
        }

        // Members who may sign in at the device's location: a PIN, not the Owner, a level there, an active verified user.
        private IQueryable<OrganizationMember> EligibleMembers(Device device)
        {
            var organizationId = device.OrganizationId;
            var locationId = device.LocationId;
            return _db.OrganizationMembers.Where(member =>
                member.OrganizationId == organizationId
                && member.PinHash != null
                && !member.IsOwner
                && _db.Users.Any(u => u.Id == member.UserId && u.IsActive && u.IsVerified)
                && _db.MemberLocationLevels.Any(l =>
                    l.OrganizationId == organizationId && l.UserId == member.UserId
                    && l.LocationId == locationId && l.Level != AccessLevel.None));
        }

        private bool IsRightPin(OrganizationMember member, string pin)
            => string.Equals(member.PinHash, _codeHasher.ComputeHash(member.Id, pin), StringComparison.Ordinal);

        // Reserved before the PIN is checked, so a burst of parallel wrong PINs gets at most the limit of checks. The member goes
        // first: a refused member attempt then never takes one of the tablet's slots. A refusal answers like a wrong PIN.
        private async Task ReserveAttemptAsync(Device device, OrganizationMember? member, DateTime now)
        {
            if (member != null && !await _failures.ReserveMemberAttemptAsync(member.Id, member.OrganizationId, now))
                throw InvalidPin();
            if (!await _failures.ReserveDeviceAttemptAsync(device.Id, device.OrganizationId, now))
            {
                if (member != null)
                    await _failures.ReleaseMemberAttemptAsync(member.Id, member.OrganizationId);
                throw InvalidPin();
            }
        }

        private async Task LockWhenFullAsync(Device device, OrganizationMember? member, DateTime now)
        {
            await _failures.LockDeviceIfFullAsync(device.Id, device.OrganizationId, now);
            if (member != null)
                await _failures.LockMemberIfFullAsync(member.Id, member.OrganizationId, now);
        }

        // Written directly: the caller has no token, so there is no organization for the tracked-save checks, and the
        // device already fixed the organization of every row touched here.
        private Task<int> SaveMemberAsync(OrganizationMember member)
            => _db.OrganizationMembers.Where(m => m.Id == member.Id && m.OrganizationId == member.OrganizationId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(m => m.FailedPinCount, member.FailedPinCount)
                    .SetProperty(m => m.PinLockedUntil, member.PinLockedUntil));

        private async Task<Device> RequireDeviceAsync(string? deviceToken)
        {
            if (!string.IsNullOrWhiteSpace(deviceToken))
            {
                var fingerprint = InvitationTokens.Hash(deviceToken);
                var device = await _db.Devices.AsNoTracking().FirstOrDefaultAsync(d => d.TokenHash == fingerprint && d.RevokedAt == null);
                if (device != null)
                    return device;
            }

            throw new BusinessException(DeviceErrorCodes.Invalid, _localizer["DeviceInvalid"].Value);
        }

        private BusinessException InvalidPin() => new(PinErrorCodes.InvalidPin, _localizer["InvalidPin"].Value);

        // First name and the initial of the last name only: enough to pick a name on a shared screen.
        private static string DisplayName(string firstName, string lastName)
        {
            var first = firstName.Trim();
            var last = lastName.Trim();
            return last.Length == 0 ? first : $"{first} {char.ToUpperInvariant(last[0])}.";
        }

        private DateTime Now() => _clock.GetUtcNow().UtcDateTime;
    }
}
