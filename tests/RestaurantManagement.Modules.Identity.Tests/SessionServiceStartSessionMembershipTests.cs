using System.IdentityModel.Tokens.Jwt;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Entities.Sessions;
using RestaurantManagement.Modules.Identity.Entities.Users;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Services.Organization;
using RestaurantManagement.Shared.Utils.Exceptions;
using Sentry;
using Shouldly;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// A session is started only with no organization or for an organization the person belongs to.
    /// Maria belongs to Cantina da Nonna only (or, on the no-organization case, to none yet); Trattoria do Sol is another organization she never joined.
    /// </summary>
    public class SessionServiceStartSessionMembershipTests
    {
        private static readonly Guid CantinaId = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");
        private static readonly Guid TrattoriaId = Guid.Parse("b2b2b2b2-0000-4000-8000-000000000002");

        private static SessionService CreateSut(IdentityDbContext context)
        {
            var lookup = Substitute.For<IOrganizationLookup>();
            lookup.GetOrganizationsAsync(Arg.Any<IReadOnlyCollection<Guid>>()).Returns(call =>
                new[]
                {
                    new OrganizationSummaryDto { Id = CantinaId, Name = "Cantina da Nonna", IsActive = true },
                    new OrganizationSummaryDto { Id = TrattoriaId, Name = "Trattoria do Sol", IsActive = true }
                }.Where(o => call.Arg<IReadOnlyCollection<Guid>>().Contains(o.Id)).ToList());
            var jwtOptions = TestJwtOptions.Create();
            return new SessionService(context, TestSecurityOptions.Create(), jwtOptions, TestLocalizer.Create(), Substitute.For<IHub>(), lookup, new RefreshTokenService(context, jwtOptions), TestPasswordHasher.Create());
        }

        private static async Task<Guid> SeedMariaAsync(IdentityTestDatabase database, bool memberOfCantina)
        {
            using var context = database.CreateContext();
            var user = new User
            {
                Email = "maria.souza@cantina.com.br",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Feijoada#2026"),
                FirstName = "Maria",
                LastName = "Souza",
                IsVerified = true
            };
            context.Users.Add(user);
            await context.SaveChangesAsync();
            if (memberOfCantina)
                context.OrganizationMembers.Add(TestMembers.Member(user.Id, CantinaId));
            await context.SaveChangesAsync();
            return user.Id;
        }

        [Fact]
        [Trait("Rule", "L47")]
        public async Task StartSessionAsync_OrganizationTheUserNeverJoined_ThrowsInvalidSessionAndStoresNoRefreshToken()
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            var userId = await SeedMariaAsync(database, memberOfCantina: true);
            using var context = database.CreateContext();

            // Act
            var act = () => CreateSut(context).StartSessionAsync(userId, TrattoriaId, TestClients.KitchenTablet);

            // Assert
            var thrown = await Should.ThrowAsync<BusinessException>(act, "a session is never started for an organization the person does not belong to");
            thrown.Code.ShouldBe("session.invalid_or_expired", "the refusal is the generic invalid-session one");
            using var check = database.CreateContext();
            (await check.Set<RefreshToken>().CountAsync()).ShouldBe(0, "a refused session stores no refresh token");
        }

        [Fact]
        [Trait("Rule", "L48")]
        public async Task StartSessionAsync_NoOrganization_StartsASessionWithNoOrganizationClaim()
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            var userId = await SeedMariaAsync(database, memberOfCantina: false);
            using var context = database.CreateContext();

            // Act
            var result = await CreateSut(context).StartSessionAsync(userId, null, TestClients.KitchenTablet);

            // Assert
            new JwtSecurityTokenHandler().ReadJwtToken(result.Auth.Token).Claims
                .Any(c => c.Type == AppClaimTypes.OrganizationId).ShouldBeFalse("a session with no organization has no organization claim, as at login");
            using var check = database.CreateContext();
            var stored = (await check.Set<RefreshToken>().AsNoTracking().ToListAsync()).ShouldHaveSingleItem("one session, one refresh token");
            stored.OrganizationId.ShouldBeNull("the refresh token is tied to no organization");
        }
    }
}
