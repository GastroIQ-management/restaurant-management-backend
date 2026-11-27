using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NSubstitute;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Entities.Lockout;
using RestaurantManagement.Modules.Identity.Entities.Sessions;
using RestaurantManagement.Modules.Identity.Entities.Users;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using RestaurantManagement.Shared.Options;
using RestaurantManagement.Shared.Utils.Exceptions;
using Sentry;
using Shouldly;
using Xunit;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Login for an account whose email is not verified yet: only a person who proved the password is told to
    /// verify (403 "auth.email_not_verified"); every other failure keeps the one generic 401.
    /// </summary>
    public class SessionServiceUnverifiedLoginTests
    {
        private const string Email = "marina@cantinadanonna.com.br";
        private const string Password = "Massa@Fresca2026";
        private const string WrongPassword = "Errada@Pizza2026";

        private static SessionService CreateSut(IdentityDbContext context)
        {
            var jwtOptions = Options.Create(new JwtOptions
            {
                Key = "test-signing-key-at-least-32-characters-long",
                Issuer = "RestaurantManagementTests",
                Audience = "RestaurantManagementTests",
                ExpireMinutes = 60,
                SessionInactivityDays = 7,
                SessionAbsoluteDays = 30
            });
            return new SessionService(context, TestSecurityOptions.Create(), jwtOptions, TestLocalizer.Create(), Substitute.For<IHub>(),
                Substitute.For<RestaurantManagement.Shared.Services.Organization.IOrganizationLookup>(), new RefreshTokenService(context, jwtOptions), TestPasswordHasher.Create());
        }

        private static async Task<Guid> SeedAsync(IdentityTestDatabase database, bool isActive = true, DateTime? lockedUntil = null, DateTime? addressLockedUntil = null, int priorFailures = 0)
        {
            using var context = database.CreateContext();
            var user = new User
            {
                Email = Email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password),
                FirstName = "Marina",
                LastName = "Souza",
                IsVerified = false,
                IsActive = isActive,
                LockedUntil = lockedUntil
            };
            context.Users.Add(user);
            for (var i = 0; i < priorFailures; i++)
                context.LoginFailures.Add(new LoginFailure { UserId = user.Id, IpAddress = TestClients.KitchenTablet.IpAddress!, FailedAt = DateTime.UtcNow.AddMinutes(-1), CountsForAddress = true, CountsForAccount = true });
            if (addressLockedUntil != null)
                context.LoginFailures.Add(new LoginFailure { UserId = user.Id, IpAddress = TestClients.KitchenTablet.IpAddress!, FailedAt = DateTime.UtcNow, AddressLockedUntil = addressLockedUntil });
            await context.SaveChangesAsync();
            return user.Id;
        }

        private static Task<SessionResult> LoginAsync(IdentityTestDatabase database, string password)
        {
            var context = database.CreateContext();
            return CreateSut(context).LoginAsync(new LoginRequest { Email = Email, Password = password }, TestClients.KitchenTablet, null);
        }

        // Scenario 1
        [Fact]
        [Trait("Rule", "L43")]
        public async Task LoginAsync_UnverifiedAccountCorrectPassword_Throws403EmailNotVerified()
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            await SeedAsync(database);

            // Act
            var act = () => LoginAsync(database, Password);

            // Assert
            var thrown = await act.ShouldThrowAsync<BusinessException>("an unverified account is refused");
            thrown.StatusCode.ShouldBe(403, "a person who proved the password is told the email still needs verifying");
            thrown.Code.ShouldBe("auth.email_not_verified", "the app needs a stable code to send the owner back to the verify step");
        }

        // Scenario 2
        [Fact]
        [Trait("Rule", "L44")]
        public async Task LoginAsync_UnverifiedAccountCorrectPassword_ChangesNoLoginRecord()
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            var userId = await SeedAsync(database, priorFailures: 2);

            // Act
            var act = () => LoginAsync(database, Password);

            // Assert
            await act.ShouldThrowAsync<BusinessException>("an unverified account is refused");
            using var readContext = database.CreateContext();
            var user = await readContext.Users.SingleAsync(u => u.Id == userId);
            user.LastLoginAt.ShouldBeNull("the sign-in did not succeed, so no last login is recorded");
            user.LockedUntil.ShouldBeNull("a correct password never locks the account");
            (await readContext.Set<LoginFailure>().CountAsync(f => f.CountsForAddress)).ShouldBe(2, "the correct password does not clear the address count");
            (await readContext.Set<LoginFailure>().CountAsync(f => f.CountsForAccount)).ShouldBe(2, "the correct password adds no failure to the account count");
            (await readContext.Set<RefreshToken>().CountAsync()).ShouldBe(0, "no session is stored for an unverified account");
        }

        // Scenario 3
        [Theory]
        [InlineData("WrongPassword")]
        [InlineData("AccountLocked")]
        [InlineData("AddressLocked")]
        [InlineData("Deactivated")]
        [Trait("Rule", "L43")]
        [Trait("Rule", "L5")]
        public async Task LoginAsync_UnverifiedAccountWithoutAProvenPassword_ThrowsGeneric401(string situation)
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            await SeedAsync(
                database,
                isActive: situation != "Deactivated",
                lockedUntil: situation == "AccountLocked" ? DateTime.UtcNow.AddMinutes(10) : null,
                addressLockedUntil: situation == "AddressLocked" ? DateTime.UtcNow.AddMinutes(10) : null);
            var password = situation == "WrongPassword" ? WrongPassword : Password;

            // Act
            var act = () => LoginAsync(database, password);

            // Assert
            var thrown = await act.ShouldThrowAsync<BusinessException>("the login is refused");
            thrown.StatusCode.ShouldBe(401, "only a proven password, active and unlocked account learns the email is unverified");
            thrown.Code.ShouldBe("auth.invalid_credentials", "every other failure keeps the one generic code, so accounts cannot be enumerated");
        }

        // Scenario 4
        [Fact]
        [Trait("Rule", "L43")]
        public async Task LoginAsync_UnverifiedAccountWrongPassword_IsCountedAsAFailure()
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            await SeedAsync(database);

            // Act
            var act = () => LoginAsync(database, WrongPassword);

            // Assert
            await act.ShouldThrowAsync<BusinessException>("the login is refused");
            using var readContext = database.CreateContext();
            (await readContext.Set<LoginFailure>().CountAsync(f => f.CountsForAccount)).ShouldBe(1, "a wrong password on an unverified account counts toward the lockout like any other");
        }

        // Scenario 7
        [Fact]
        [Trait("Rule", "L6")]
        public async Task LoginAsync_UnverifiedAccountCorrectPassword_RunsAsManyDatabaseCommandsAsAWrongPassword()
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            await SeedAsync(database);
            using (var seedContext = database.CreateContext())
            {
                seedContext.Users.Add(new User { Email = "bruno@cantinadanonna.com.br", PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password), FirstName = "Bruno", LastName = "Souza", IsVerified = true });
                await seedContext.SaveChangesAsync();
            }

            var unverifiedCommands = new QueryCommandRecorder();
            var wrongPasswordCommands = new QueryCommandRecorder();
            using var unverifiedContext = database.CreateContext(unverifiedCommands);
            using var wrongPasswordContext = database.CreateContext(wrongPasswordCommands);

            // Act
            var unverifiedAct = () => CreateSut(unverifiedContext).LoginAsync(new LoginRequest { Email = Email, Password = Password }, TestClients.KitchenTablet, null);
            await unverifiedAct.ShouldThrowAsync<BusinessException>("an unverified account is refused");
            var wrongPasswordAct = () => CreateSut(wrongPasswordContext).LoginAsync(new LoginRequest { Email = "bruno@cantinadanonna.com.br", Password = WrongPassword }, TestClients.KitchenTablet, null);
            await wrongPasswordAct.ShouldThrowAsync<BusinessException>("a wrong password is refused");

            // Assert
            unverifiedCommands.Commands.Count.ShouldBe(wrongPasswordCommands.Commands.Count, "the verify answer costs as many database round trips as a wrong password, so response time does not reveal that the password was right");
        }
    }
}
