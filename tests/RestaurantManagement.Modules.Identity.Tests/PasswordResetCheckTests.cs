using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NSubstitute;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Entities.Passwords;
using RestaurantManagement.Modules.Identity.Entities.Users;
using RestaurantManagement.Modules.Identity.Models.Passwords;
using RestaurantManagement.Modules.Identity.Services.Passwords;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using RestaurantManagement.Shared.Services.AuditLog;
using RestaurantManagement.Shared.Utils.Exceptions;
using Shouldly;
using Xunit;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Checking a password-reset code before the new password is typed (plan T1). A check never uses the code,
    /// every wrong check counts toward the same reset lock as a wrong reset, and every refusal looks like the reset's.
    /// Maria owns the account and has asked for a code.
    /// </summary>
    public class PasswordResetCheckTests
    {
        private const string MariaEmail = "maria@cantinadanonna.com.br";
        private const string OldPassword = "Massa@Fresca2026";
        private const string NewPassword = "Nhoque@Batata2027";
        private const string NeverIssuedCode = "000000";

        private static readonly Guid MariaId = Guid.Parse("11111111-aaaa-4aaa-8aaa-00000000000a");

        private static async Task<IdentityTestDatabase> CreateDatabaseAsync()
        {
            var database = new IdentityTestDatabase();
            using var context = database.CreateContext();
            context.Users.Add(new User
            {
                Id = MariaId,
                Email = MariaEmail,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(OldPassword),
                FirstName = "Maria",
                LastName = "Souza",
                IsVerified = true
            });
            await context.SaveChangesAsync();
            return database;
        }

        private static PasswordResetService CreateSut(IdentityDbContext context, int maxAttempts)
            => new(
                context,
                TestSecurityOptions.Create(resendCooldownSeconds: 0, maxVerificationAttempts: maxAttempts),
                TestLocalizer.Create(),
                Substitute.For<ILogger<PasswordResetService>>(),
                TestVerificationCodeHasher.Create(),
                new RefreshTokenService(context, TestJwtOptions.Create()),
                Substitute.For<IPasswordAuditRecorder>(),
                TestPasswordHasher.Create());

        /// <summary>Gives Maria a new code the way the reset processor does (earlier unused codes stop working).</summary>
        private static async Task<string> RequestCodeAsync(IdentityTestDatabase database, int expiresInMinutes = 10)
        {
            using var context = database.CreateContext();
            foreach (var earlier in await context.PasswordResetCodes.Where(c => c.UserId == MariaId && !c.IsUsed).ToListAsync())
                earlier.IsUsed = true;
            var code = System.Security.Cryptography.RandomNumberGenerator.GetInt32(100_000, 1_000_000).ToString();
            context.PasswordResetCodes.Add(new PasswordResetCode
            {
                UserId = MariaId,
                CodeHash = TestVerificationCodeHasher.Create().ComputeHash(MariaId, code),
                ExpiresAt = DateTime.UtcNow.AddMinutes(expiresInMinutes)
            });
            await context.SaveChangesAsync();
            return code;
        }

        private static async Task CheckAsync(IdentityTestDatabase database, string email, string code, int maxAttempts = 5, params Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor[] interceptors)
        {
            using var context = database.CreateContext(interceptors);
            await CreateSut(context, maxAttempts).CheckResetCodeAsync(new CheckResetCodeRequest { Email = email, Code = code });
        }

        private static async Task ResetAsync(IdentityTestDatabase database, string code, int maxAttempts = 5)
        {
            using var context = database.CreateContext();
            await CreateSut(context, maxAttempts)
                .ResetPasswordAsync(new ResetPasswordRequest { Email = MariaEmail, Code = code, NewPassword = NewPassword });
        }

        private static async Task<User> ReadMariaAsync(IdentityTestDatabase database)
        {
            using var context = database.CreateContext();
            return await context.Users.SingleAsync(u => u.Id == MariaId);
        }

        // Scenario 1
        [Fact]
        [Trait("Rule", "P30")]
        public async Task CheckResetCodeAsync_ValidCode_ReturnsMessageAndLeavesTheCodeUnused()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            var code = await RequestCodeAsync(database);
            using var context = database.CreateContext();

            // Act
            var response = await CreateSut(context, 5).CheckResetCodeAsync(new CheckResetCodeRequest { Email = MariaEmail, Code = code });

            // Assert
            response.Message.ShouldBe("ResetCodeValid", "a correct code is answered with the translated 'code is valid' message");
            using var reader = database.CreateContext();
            (await reader.PasswordResetCodes.SingleAsync()).IsUsed.ShouldBeFalse("a check never uses up the code");
            var maria = await ReadMariaAsync(database);
            BCrypt.Net.BCrypt.Verify(OldPassword, maria.PasswordHash).ShouldBeTrue("a check never changes the password");
            maria.PasswordResetFailedAttempts.ShouldBe(0, "a correct check adds no failure");
        }

        // Scenario 2
        [Fact]
        [Trait("Rule", "P30")]
        public async Task CheckResetCodeAsync_ValidCode_TheFollowingResetWithItStillWorks()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            var code = await RequestCodeAsync(database);
            await CheckAsync(database, MariaEmail, code);

            // Act
            await ResetAsync(database, code);

            // Assert
            BCrypt.Net.BCrypt.Verify(NewPassword, (await ReadMariaAsync(database)).PasswordHash).ShouldBeTrue("the code that passed the check still resets the password");
        }

        // Scenario 3
        [Fact]
        [Trait("Rule", "P31")]
        public async Task CheckResetCodeAsync_CorrectCheckAfterWrongOnes_KeepsTheFailureCount()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            var code = await RequestCodeAsync(database);
            await Should.ThrowAsync<BusinessException>(() => CheckAsync(database, MariaEmail, "111111"));
            await Should.ThrowAsync<BusinessException>(() => CheckAsync(database, MariaEmail, "222222"));

            // Act
            await CheckAsync(database, MariaEmail, code);

            // Assert
            (await ReadMariaAsync(database)).PasswordResetFailedAttempts
                .ShouldBe(2, "a correct check neither clears nor adds to the failures, so check-then-guess cannot reset the lock");
        }

        // Scenario 4
        [Fact]
        [Trait("Rule", "P32")]
        public async Task CheckResetCodeAsync_WrongCode_RejectedWithTheResetsRejectionAndCountsOneFailure()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            await RequestCodeAsync(database);
            var resetRejection = await Should.ThrowAsync<BusinessException>(() => ResetAsync(database, NeverIssuedCode));

            // Act
            var rejection = await Should.ThrowAsync<BusinessException>(() => CheckAsync(database, MariaEmail, NeverIssuedCode));

            // Assert
            rejection.StatusCode.ShouldBe(401, "a wrong code is refused with a 401");
            rejection.StatusCode.ShouldBe(resetRejection.StatusCode, "the check refuses with the same status as a failed reset");
            rejection.Message.ShouldBe(resetRejection.Message, "the check refuses with the same message as a failed reset");
            (await ReadMariaAsync(database)).PasswordResetFailedAttempts.ShouldBe(2, "each wrong check counts one failure, like a wrong reset (one reset plus this check)");
        }

        // Scenario 5
        [Fact]
        [Trait("Rule", "P32")]
        public async Task CheckResetCodeAsync_UnknownEmail_SameRejectionAsWrongCode()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            var code = await RequestCodeAsync(database);
            var wrongCode = await Should.ThrowAsync<BusinessException>(() => CheckAsync(database, MariaEmail, NeverIssuedCode));

            // Act
            var unknownEmail = await Should.ThrowAsync<BusinessException>(() => CheckAsync(database, "ninguem@cantinadanonna.com.br", code));

            // Assert
            unknownEmail.StatusCode.ShouldBe(wrongCode.StatusCode, "an unknown email gets the same status as a wrong code, so nobody can tell which emails exist");
            unknownEmail.Message.ShouldBe(wrongCode.Message, "an unknown email gets the same message as a wrong code");
        }

        // Scenario 6
        [Theory]
        [InlineData("expired")]
        [InlineData("used")]
        [InlineData("replaced")]
        [Trait("Rule", "P32")]
        public async Task CheckResetCodeAsync_ExpiredUsedOrReplacedCode_RejectedAndCountsOneFailure(string state)
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            var code = await RequestCodeAsync(database, expiresInMinutes: state == "expired" ? -1 : 10);
            if (state == "used")
                await ResetAsync(database, code);
            if (state == "replaced")
                await RequestCodeAsync(database);

            // Act
            var rejection = await Should.ThrowAsync<BusinessException>(() => CheckAsync(database, MariaEmail, code));

            // Assert
            rejection.StatusCode.ShouldBe(401, "an expired, used or replaced code is refused with the same 401 as a wrong code");
            (await ReadMariaAsync(database)).PasswordResetFailedAttempts.ShouldBe(1, "a refused code counts as one wrong try toward the reset lock");
        }

        // Scenario 7
        [Fact]
        [Trait("Rule", "P33")]
        public async Task CheckResetCodeAsync_DeactivatedAccount_RejectedAndCountsNothing()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            var code = await RequestCodeAsync(database);
            using (var context = database.CreateContext())
                await context.Users.ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false));

            // Act
            var rejection = await Should.ThrowAsync<BusinessException>(() => CheckAsync(database, MariaEmail, code));

            // Assert
            rejection.StatusCode.ShouldBe(401, "a deactivated account's code check is refused like a wrong code");
            (await ReadMariaAsync(database)).PasswordResetFailedAttempts.ShouldBe(0, "a refused deactivated account is not counted, as in the reset");
        }

        // Scenario 8
        [Fact]
        [Trait("Rule", "P33")]
        public async Task CheckResetCodeAsync_ResetLockedAccount_CorrectCodeRejectedAndNothingChanges()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            var code = await RequestCodeAsync(database);
            var lockedUntil = DateTime.UtcNow.AddMinutes(10);
            using (var context = database.CreateContext())
                await context.Users.ExecuteUpdateAsync(s => s.SetProperty(u => u.PasswordResetLockedUntil, lockedUntil));

            // Act
            var rejection = await Should.ThrowAsync<BusinessException>(() => CheckAsync(database, MariaEmail, code));

            // Assert
            rejection.StatusCode.ShouldBe(401, "while the reset is locked even the correct code is refused");
            (await ReadMariaAsync(database)).PasswordResetFailedAttempts.ShouldBe(0, "a check against a locked account adds no failure");
        }

        // Scenario 9
        [Fact]
        [Trait("Rule", "P34")]
        public async Task CheckResetCodeAsync_ThreeWrongChecksThenTwoWrongResets_LocksTheResetAndCancelsOpenCodes()
        {
            // Arrange: the limit is five wrong tries in total
            using var database = await CreateDatabaseAsync();
            var code = await RequestCodeAsync(database);
            foreach (var wrong in new[] { "111111", "222222", "333333" })
                await Should.ThrowAsync<BusinessException>(() => CheckAsync(database, MariaEmail, wrong));
            await Should.ThrowAsync<BusinessException>(() => ResetAsync(database, "444444"));

            // Act
            await Should.ThrowAsync<BusinessException>(() => ResetAsync(database, "555555"));

            // Assert
            var maria = await ReadMariaAsync(database);
            maria.PasswordResetLockedUntil.ShouldNotBeNull("the fifth wrong try across checks and resets locks the reset for 15 minutes");
            maria.PasswordResetFailedAttempts.ShouldBe(0, "the counter starts again after a lock");
            using var reader = database.CreateContext();
            (await reader.PasswordResetCodes.SingleAsync()).IsUsed.ShouldBeTrue("a lock cancels the open codes");
            await Should.ThrowAsync<BusinessException>(() => CheckAsync(database, MariaEmail, code));
        }

        // Scenario 10
        [Fact]
        [Trait("Rule", "P34")]
        public async Task CheckResetCodeAsync_WrongChecksReachTheLimit_LocksTheResetAndCorrectCodeIsRejected()
        {
            // Arrange: the limit is three wrong tries
            using var database = await CreateDatabaseAsync();
            var code = await RequestCodeAsync(database);
            foreach (var wrong in new[] { "111111", "222222", "333333" })
                await Should.ThrowAsync<BusinessException>(() => CheckAsync(database, MariaEmail, wrong, maxAttempts: 3));

            // Act
            var rejection = await Should.ThrowAsync<BusinessException>(() => CheckAsync(database, MariaEmail, code, maxAttempts: 3));

            // Assert
            rejection.StatusCode.ShouldBe(401, "after the limit of wrong checks even the correct code is refused");
            (await ReadMariaAsync(database)).PasswordResetLockedUntil.ShouldNotBeNull("wrong checks alone lock the reset at the limit");
        }

        // Scenario 11
        [Fact]
        [Trait("Rule", "P35")]
        public async Task CheckResetCodeAsync_UnknownAndKnownEmailWithWrongCode_RunTheSameReads()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            await RequestCodeAsync(database);
            var knownCommands = new QueryCommandRecorder();
            var unknownCommands = new QueryCommandRecorder();
            await Should.ThrowAsync<BusinessException>(() => CheckAsync(database, MariaEmail, NeverIssuedCode, 5, knownCommands));

            // Act
            await Should.ThrowAsync<BusinessException>(() => CheckAsync(database, "ninguem@cantinadanonna.com.br", NeverIssuedCode, 5, unknownCommands));

            // Assert
            var knownReads = knownCommands.Commands.Where(c => c.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)).Count();
            var unknownReads = unknownCommands.Commands.Where(c => c.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)).Count();
            unknownReads.ShouldBe(knownReads, "an unknown email must look up the code like a real one, so response times cannot tell them apart");
            unknownReads.ShouldBeGreaterThan(1, "the unknown email still looks up the account and the code");
        }
    }
}
