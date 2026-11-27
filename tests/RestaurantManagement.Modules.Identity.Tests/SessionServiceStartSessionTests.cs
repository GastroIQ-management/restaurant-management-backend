using System.IdentityModel.Tokens.Jwt;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Entities.Members;
using RestaurantManagement.Modules.Identity.Entities.Sessions;
using RestaurantManagement.Modules.Identity.Entities.Users;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Services.Organization;
using Sentry;
using Shouldly;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Starting a session for a person who just joined (no password check): Bruno belongs to Cantina da Nonna and
    /// Trattoria do Sol and holds a phone number.
    /// </summary>
    public class SessionServiceStartSessionTests
    {
        private const string BrunoEmail = "bruno@exemplo.com.br";
        private const string BrunoPhone = "+55 41 99876-5432";

        private static readonly Guid CantinaId = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");
        private static readonly Guid TrattoriaId = Guid.Parse("b2b2b2b2-0000-4000-8000-000000000002");

        private static IOrganizationLookup Lookup()
        {
            var lookup = Substitute.For<IOrganizationLookup>();
            lookup.GetOrganizationsAsync(Arg.Any<IReadOnlyCollection<Guid>>()).Returns(call =>
                new[]
                {
                    new OrganizationSummaryDto { Id = CantinaId, Name = "Cantina da Nonna", IsActive = true },
                    new OrganizationSummaryDto { Id = TrattoriaId, Name = "Trattoria do Sol", IsActive = true }
                }.Where(o => call.Arg<IReadOnlyCollection<Guid>>().Contains(o.Id)).ToList());
            return lookup;
        }

        private static SessionService CreateSut(IdentityDbContext context)
        {
            var jwtOptions = TestJwtOptions.Create();
            return new SessionService(context, TestSecurityOptions.Create(), jwtOptions, TestLocalizer.Create(), Substitute.For<IHub>(), Lookup(), new RefreshTokenService(context, jwtOptions), TestPasswordHasher.Create());
        }

        private static async Task<Guid> SeedBrunoInBothOrganizationsAsync(IdentityTestDatabase database)
        {
            using var context = database.CreateContext();
            var user = new User
            {
                Email = BrunoEmail,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Senha@Segura9"),
                FirstName = "Bruno",
                LastName = "Souza",
                PhoneNumber = BrunoPhone,
                IsVerified = true
            };
            context.Users.Add(user);
            await context.SaveChangesAsync();
            context.Set<OrganizationMember>().Add(TestMembers.Member(user.Id, CantinaId));
            context.Set<OrganizationMember>().Add(TestMembers.Member(user.Id, TrattoriaId));
            await context.SaveChangesAsync();
            return user.Id;
        }

        private static async Task<SessionResult> StartAsync(IdentityTestDatabase database, Guid userId, Guid organizationId)
        {
            using var context = database.CreateContext();
            return await CreateSut(context).StartSessionAsync(userId, organizationId, TestClients.KitchenTablet);
        }

        [Fact]
        [Trait("Rule", "L41")]
        public async Task StartSessionAsync_UserInTwoOrganizations_TokenCarriesTheOrganizationPassedIn()
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            var userId = await SeedBrunoInBothOrganizationsAsync(database);

            // Act
            var result = await StartAsync(database, userId, TrattoriaId);

            // Assert
            var claim = new JwtSecurityTokenHandler().ReadJwtToken(result.Auth.Token).Claims
                .SingleOrDefault(c => c.Type == AppClaimTypes.OrganizationId)?.Value;
            claim.ShouldBe(TrattoriaId.ToString(), "the session is for the organization given, not chosen by how many memberships the person has");
        }

        [Fact]
        [Trait("Rule", "L41")]
        public async Task StartSessionAsync_ValidUser_StoresOneRefreshTokenForThatOrganizationAndDevice()
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            var userId = await SeedBrunoInBothOrganizationsAsync(database);

            // Act
            var result = await StartAsync(database, userId, CantinaId);

            // Assert
            using var context = database.CreateContext();
            var stored = await context.Set<RefreshToken>().AsNoTracking().ToListAsync();
            var token = stored.ShouldHaveSingleItem("one session, one refresh token");
            token.OrganizationId.ShouldBe(CantinaId, "the refresh token is tied to the organization the session started in");
            token.UserId.ShouldBe(userId);
            token.DeviceDescription.ShouldBe(TestClients.KitchenTablet.DeviceDescription, "the device is recorded as at login");
            result.RefreshToken.ShouldNotBeNullOrEmpty("the caller receives the refresh token to hand to the browser or app");
        }

        [Fact]
        [Trait("Rule", "L42")]
        public async Task StartSessionAsync_ValidUser_ReturnsTheLoginShapeWithChoicesAndNoPhoneNumber()
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            var userId = await SeedBrunoInBothOrganizationsAsync(database);

            // Act
            var result = await StartAsync(database, userId, CantinaId);

            // Assert
            result.Auth.Email.ShouldBe(BrunoEmail);
            result.Auth.FirstName.ShouldBe("Bruno");
            result.Auth.PhoneNumber.ShouldBeNull("a session answer never returns the phone number, as at login");
            result.Auth.Organizations.ShouldNotBeNull("the organizations the person can choose from are listed, as at login");
            result.Auth.Organizations!.Select(o => o.Id).ShouldBe(new[] { CantinaId, TrattoriaId }, ignoreOrder: true);
            result.RefreshTokenExpiresAt.ShouldBeGreaterThan(DateTime.UtcNow, "the refresh token expiry is returned for native apps");
        }
    }
}
