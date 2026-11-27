using Microsoft.Extensions.Logging;
using NSubstitute;
using RestaurantManagement.Modules.Identity.Entities.Members;
using RestaurantManagement.Modules.Identity.Services.Members;
using RestaurantManagement.Modules.Identity.Services.Pins;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Data.Tenancy;
using RestaurantManagement.Shared.Services.AuditLog;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Shared setup for the member PIN tests, on top of <see cref="MemberAccessTestSupport"/>: Maria is a member of
    /// Cantina da Nonna (password <see cref="MariaPassword"/>, works at Batel and Mercado Municipal) and also of
    /// Trattoria do Sol; Ana is the Owner of Cantina.
    /// </summary>
    public static class MemberPinTestSupport
    {
        public const string MariaPassword = "Massa@Fresca2026";

        public static async Task<IdentityTestDatabase> CreateDatabaseAsync()
        {
            var database = await MemberAccessTestSupport.CreateDatabaseAsync("Admin", "Waiter");
            using var context = database.CreateContext();
            var maria = context.Users.Single(u => u.Id == MariaId);
            maria.PasswordHash = TestPasswordHasher.Create().Hash(MariaPassword);
            context.Set<OrganizationMember>().Add(TestMembers.Member(MariaId, TrattoriaId));
            var now = new DateTime(2026, 10, 20, 18, 30, 0, DateTimeKind.Utc);
            foreach (var locationId in new[] { BatelId, MercadoId })
                context.Set<MemberLocationLevel>().Add(new MemberLocationLevel
                {
                    Id = Guid.NewGuid(),
                    OrganizationId = CantinaId,
                    UserId = MariaId,
                    LocationId = locationId,
                    Module = AccessModule.Orders,
                    Level = AccessLevel.Manage,
                    CreatedAt = now,
                    UpdatedAt = now
                });
            await context.SaveChangesAsync();
            return database;
        }

        public static MemberPinService CreateService(
            IdentityTestDatabase database, Guid callerId, Guid organizationId, IAuditLog? auditLog = null, IMemberDelegationRules? rules = null,
            IRefreshTokenService? refreshTokens = null)
        {
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.UserId.Returns(callerId);
            currentUser.OrganizationId.Returns(organizationId);
            return new MemberPinService(database.CreateContext(), Tenant(organizationId), currentUser, TestPasswordHasher.Create(),
                TestVerificationCodeHasher.Create(), rules ?? Substitute.For<IMemberDelegationRules>(), auditLog ?? Substitute.For<IAuditLog>(),
                TestLocalizer.Create(), refreshTokens ?? Substitute.For<IRefreshTokenService>(), Substitute.For<ILogger<MemberPinService>>());
        }

        /// <summary>The membership as stored, read through a fresh context.</summary>
        public static OrganizationMember StoredMember(IdentityTestDatabase database, Guid userId, Guid organizationId)
        {
            using var context = database.CreateContext();
            return context.Set<OrganizationMember>().Single(m => m.UserId == userId && m.OrganizationId == organizationId);
        }
    }
}
