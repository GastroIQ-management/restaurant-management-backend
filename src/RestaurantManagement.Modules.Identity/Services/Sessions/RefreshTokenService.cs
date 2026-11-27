using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Entities.Sessions;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Shared.Options;

namespace RestaurantManagement.Modules.Identity.Services.Sessions
{
    public class RefreshTokenService : IRefreshTokenService
    {
        private readonly IdentityDbContext _db;
        private readonly JwtOptions _jwtOptions;

        private readonly SecurityOptions _securityOptions;
        private readonly TimeProvider _timeProvider;

        public RefreshTokenService(
            IdentityDbContext db, IOptions<JwtOptions> jwtOptions,
            IOptions<SecurityOptions>? securityOptions = null, TimeProvider? timeProvider = null)
        {
            _db = db;
            _jwtOptions = jwtOptions.Value;
            _securityOptions = securityOptions?.Value ?? new SecurityOptions();
            _timeProvider = timeProvider ?? TimeProvider.System;
        }

        public async Task<IssuedRefreshToken> IssuePinSessionAsync(
            Guid userId, Guid organizationId, Guid locationId, Guid deviceId, string? deviceDescription, string? ipAddress)
        {
            var now = Now();
            var (row, issued) = BuildRow(new RowSpec(
                userId, organizationId, Guid.NewGuid(), deviceDescription, ipAddress, now, locationId, deviceId));
            _db.RefreshTokens.Add(row);
            await _db.SaveChangesAsync();
            return issued;
        }

        public Task<int> RevokeForDeviceAsync(Guid deviceId, string reason = RefreshToken.ReasonDeviceChanged)
            => RevokeWhereAsync(t => t.DeviceId == deviceId, reason);

        public Task<int> RevokePinSessionsAsync(Guid userId, Guid organizationId, string reason = RefreshToken.ReasonPinChanged)
            => RevokeWhereAsync(t => t.UserId == userId && t.OrganizationId == organizationId && t.DeviceId != null, reason);

        public async Task<bool> IsPinSessionAsync(string rawToken)
        {
            var existing = await FindAsync(rawToken);
            return existing?.DeviceId != null;
        }

        public async Task<IssuedRefreshToken> IssueAsync(Guid userId, Guid? organizationId, string? deviceDescription, string? ipAddress)
        {
            var (row, issued) = BuildRow(new RowSpec(
                userId, organizationId, Guid.NewGuid(), deviceDescription, ipAddress, Now()));
            _db.RefreshTokens.Add(row);
            await _db.SaveChangesAsync();
            return issued;
        }

        public async Task<IssuedRefreshToken?> RotateAsync(string rawToken, Guid? organizationId = null, Guid? expectedUserId = null)
        {
            var existing = await FindAsync(rawToken);
            var now = Now();
            if (existing == null || existing.ExpiresAt <= now
                || now >= AbsoluteEnd(existing.SessionStartedAt, existing.DeviceId.HasValue))
            {
                return null;
            }

            if (expectedUserId.HasValue && existing.UserId != expectedUserId.Value)
            {
                return null;
            }

            if (existing.RevokedAt != null)
            {
                await RevokeFamilyAsync(existing.FamilyId);
                return null;
            }

            return await ReplaceAsync(existing, organizationId, now);
        }

        public async Task<bool> RevokeAsync(string rawToken)
        {
            var existing = await FindAsync(rawToken);
            if (existing == null)
            {
                return false;
            }

            if (existing.RevokedAt != null)
            {
                await RevokeFamilyAsync(existing.FamilyId);
                return false;
            }

            var now = Now();
            var changed = await _db.RefreshTokens
                .Where(t => t.Id == existing.Id && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(t => t.RevokedAt, now)
                    .SetProperty(t => t.RevocationReason, RefreshToken.ReasonLogout));
            if (changed == 0)
            {
                await RevokeFamilyAsync(existing.FamilyId);
                return false;
            }

            return true;
        }

        public Task<int> RevokeAllForUserAsync(Guid userId, string reason = RefreshToken.ReasonLogoutEverywhere)
            => RevokeWhereAsync(t => t.UserId == userId, reason);

        private Task<int> RevokeWhereAsync(Expression<Func<RefreshToken, bool>> filter, string reason)
        {
            var now = Now();
            return _db.RefreshTokens
                .Where(filter)
                .Where(t => t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(t => t.RevokedAt, now)
                    .SetProperty(t => t.RevocationReason, reason));
        }

        private DateTime Now() => _timeProvider.GetUtcNow().UtcDateTime;

        // A PIN session (one with a device) lives hours; a password session lives days.
        private DateTime AbsoluteEnd(DateTime sessionStartedAt, bool isPinSession)
            => isPinSession
                ? sessionStartedAt.AddHours(_securityOptions.PinSessionAbsoluteHours)
                : sessionStartedAt.AddDays(_jwtOptions.SessionAbsoluteDays);

        private async Task<IssuedRefreshToken?> ReplaceAsync(RefreshToken existing, Guid? organizationId, DateTime now)
        {
            var (row, issued) = BuildRow(new RowSpec(
                existing.UserId, organizationId ?? existing.OrganizationId, existing.FamilyId,
                existing.DeviceDescription, existing.IpAddress, existing.SessionStartedAt,
                existing.LocationId, existing.DeviceId));

            await using var transaction = await _db.Database.BeginTransactionAsync();
            var changed = await _db.RefreshTokens
                .Where(t => t.Id == existing.Id && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(t => t.RevokedAt, now)
                    .SetProperty(t => t.RevocationReason, RefreshToken.ReasonRotated)
                    .SetProperty(t => t.ReplacedByTokenId, row.Id));
            if (changed == 0)
            {
                await transaction.RollbackAsync();
                await RevokeFamilyAsync(existing.FamilyId);
                return null;
            }

            _db.RefreshTokens.Add(row);
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
            return issued;
        }

        private async Task<RefreshToken?> FindAsync(string rawToken)
        {
            if (string.IsNullOrEmpty(rawToken))
            {
                return null;
            }

            var hash = Fingerprint(rawToken);
            return await _db.RefreshTokens.AsNoTracking().FirstOrDefaultAsync(t => t.TokenHash == hash);
        }

        private Task<int> RevokeFamilyAsync(Guid familyId)
        {
            var now = Now();
            return _db.RefreshTokens
                .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(t => t.RevokedAt, now)
                    .SetProperty(t => t.RevocationReason, RefreshToken.ReasonReuseDetected));
        }

        private sealed record RowSpec(
            Guid UserId, Guid? OrganizationId, Guid FamilyId, string? DeviceDescription, string? IpAddress,
            DateTime SessionStartedAt, Guid? LocationId = null, Guid? DeviceId = null);

        private (RefreshToken Row, IssuedRefreshToken Issued) BuildRow(RowSpec spec)
        {
            var (userId, organizationId, familyId, deviceDescription, ipAddress, sessionStartedAt, locationId, deviceId) = spec;
            var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
            var now = Now();
            var isPinSession = deviceId.HasValue;
            var inactivityEnd = isPinSession
                ? now.AddMinutes(_securityOptions.PinSessionInactivityMinutes)
                : now.AddDays(_jwtOptions.SessionInactivityDays);
            var absoluteEnd = AbsoluteEnd(sessionStartedAt, isPinSession);
            var expiresAt = inactivityEnd < absoluteEnd ? inactivityEnd : absoluteEnd;
            var row = new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                OrganizationId = organizationId,
                LocationId = locationId,
                DeviceId = deviceId,
                FamilyId = familyId,
                TokenHash = Fingerprint(rawToken),
                CreatedAt = now,
                SessionStartedAt = sessionStartedAt,
                ExpiresAt = expiresAt,
                DeviceDescription = Truncate(deviceDescription, RefreshToken.DeviceDescriptionMaxLength),
                IpAddress = Truncate(ipAddress, RefreshToken.IpAddressMaxLength)
            };
            var issued = new IssuedRefreshToken
            {
                Token = rawToken,
                ExpiresAt = expiresAt,
                UserId = userId,
                OrganizationId = organizationId,
                FamilyId = familyId,
                LocationId = locationId,
                DeviceId = deviceId
            };
            return (row, issued);
        }

        private static string Fingerprint(string rawToken)
            => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

        private static string? Truncate(string? value, int maxLength)
            => value is { Length: > 0 } && value.Length > maxLength ? value[..maxLength] : value;
    }
}
