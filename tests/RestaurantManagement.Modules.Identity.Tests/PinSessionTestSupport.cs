using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Identity.Entities.Devices;
using RestaurantManagement.Modules.Identity.Entities.Members;
using RestaurantManagement.Modules.Identity.Entities.Sessions;
using RestaurantManagement.Modules.Identity.Entities.Users;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Shared setup of the PIN session tests (plan 2026-11-26-pin-session-tokens), on top of
    /// <see cref="MemberPinTestSupport.CreateDatabaseAsync"/>: Maria belongs to Cantina da Nonna and Trattoria do Sol,
    /// Davi is a second member of Cantina, and two tablets are enrolled in Cantina (one at Batel, one at Mercado Municipal).
    /// The clock starts at <see cref="Start"/>.
    /// </summary>
    public static class PinSessionTestSupport
    {
        public static readonly DateTimeOffset Start = new(2026, 11, 26, 18, 0, 0, TimeSpan.Zero);
        public static readonly Guid DaviId = Guid.Parse("55555555-eeee-4eee-8eee-00000000000e");
        public static readonly Guid BatelTabletId = Guid.Parse("66666666-ffff-4fff-8fff-000000000001");
        public static readonly Guid MercadoTabletId = Guid.Parse("66666666-ffff-4fff-8fff-000000000002");

        private const string StoredPin = "stored-pin-fingerprint";

        /// <summary>The PIN database plus Davi (member of Cantina) with a PIN, Maria with a PIN in both organizations, and the two tablets.</summary>
        public static async Task<IdentityTestDatabase> CreatePinSessionDatabaseAsync()
        {
            var database = await MemberPinTestSupport.CreateDatabaseAsync();
            using var context = database.CreateContext();
            context.Users.Add(new User
            {
                Id = DaviId,
                Email = "davi@cantinadanonna.com.br",
                PasswordHash = "hash",
                FirstName = "Davi",
                LastName = "Lima",
                IsVerified = true
            });
            context.Set<OrganizationMember>().Add(TestMembers.Member(DaviId, CantinaId));
            await context.SaveChangesAsync();
            foreach (var member in context.Set<OrganizationMember>().Where(m => m.UserId == MariaId || m.UserId == DaviId).ToList())
            {
                member.PinHash = StoredPin;
                member.PinSetAt = Start.UtcDateTime;
            }

            var now = Start.UtcDateTime;
            context.Set<Device>().AddRange(
                Tablet(BatelTabletId, BatelId, now), Tablet(MercadoTabletId, MercadoId, now));
            await context.SaveChangesAsync();
            return database;
        }

        private static Device Tablet(Guid id, Guid locationId, DateTime now) => new()
        {
            Id = id,
            OrganizationId = CantinaId,
            Name = "Tablet do salão",
            LocationId = locationId,
            TokenHash = $"fingerprint-{id}",
            EnrolledByUserId = AnaId,
            EnrolledAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };

        public static RefreshTokenService Tokens(IdentityTestDatabase database, TimeProvider clock)
            => new(database.CreateContext(), TestJwtOptions.Create(), TestSecurityOptions.Create(), clock);

        public static async Task<IssuedRefreshToken> IssuePinAsync(
            IdentityTestDatabase database, TimeProvider clock, Guid userId, Guid organizationId, Guid locationId, Guid deviceId)
            => await Tokens(database, clock).IssuePinSessionAsync(userId, organizationId, locationId, deviceId, TestClients.KitchenTablet.DeviceDescription, TestClients.KitchenTablet.IpAddress);

        public static async Task<IssuedRefreshToken> IssuePasswordAsync(
            IdentityTestDatabase database, TimeProvider clock, Guid userId, Guid organizationId)
            => await Tokens(database, clock).IssueAsync(userId, organizationId, TestClients.ManagerLaptop.DeviceDescription, TestClients.ManagerLaptop.IpAddress);

        /// <summary>Stores a PIN session row as if it had been issued earlier, and returns its raw token.</summary>
        public static async Task<string> SeedPinRowAsync(
            IdentityTestDatabase database, Guid userId, Guid organizationId, Guid locationId, Guid deviceId,
            DateTime sessionStartedAt, DateTime expiresAt)
        {
            var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
            using var context = database.CreateContext();
            context.RefreshTokens.Add(new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                OrganizationId = organizationId,
                LocationId = locationId,
                DeviceId = deviceId,
                FamilyId = Guid.NewGuid(),
                TokenHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken))),
                CreatedAt = sessionStartedAt,
                SessionStartedAt = sessionStartedAt,
                ExpiresAt = expiresAt
            });
            await context.SaveChangesAsync();
            return rawToken;
        }

        public static async Task<RefreshToken> RowOfAsync(IdentityTestDatabase database, string rawToken)
        {
            var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
            using var context = database.CreateContext();
            return await context.RefreshTokens.AsNoTracking().SingleAsync(t => t.TokenHash == hash);
        }

        public static async Task<List<RefreshToken>> RowsAsync(IdentityTestDatabase database)
        {
            using var context = database.CreateContext();
            return await context.RefreshTokens.AsNoTracking().ToListAsync();
        }

        public static async Task SetDeviceAsync(IdentityTestDatabase database, Guid deviceId, Guid? locationId = null, bool revoked = false)
        {
            using var context = database.CreateContext();
            var device = await context.Set<Device>().SingleAsync(d => d.Id == deviceId);
            device.LocationId = locationId ?? device.LocationId;
            device.RevokedAt = revoked ? Start.UtcDateTime : null;
            await context.SaveChangesAsync();
        }

        public static async Task ClearPinAsync(IdentityTestDatabase database, Guid userId, Guid organizationId)
        {
            using var context = database.CreateContext();
            var member = await context.Set<OrganizationMember>().SingleAsync(m => m.UserId == userId && m.OrganizationId == organizationId);
            member.PinHash = null;
            member.PinSetAt = null;
            await context.SaveChangesAsync();
        }
    }
}
