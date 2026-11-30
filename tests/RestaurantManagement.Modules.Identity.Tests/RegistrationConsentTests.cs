using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NSubstitute;
using RestaurantManagement.Modules.Identity.Entities.Users;
using RestaurantManagement.Modules.Identity.Models.Registration;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Modules.Identity.Services.Registration;
using RestaurantManagement.Shared.Services.Email;
using RestaurantManagement.Shared.Utils.Exceptions;
using Shouldly;
using Xunit;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>Registering stores the proof that the person accepted the Terms of use and the Privacy policy.</summary>
    public class RegistrationConsentTests
    {
        private static RegisterRequest Request(string email = "ana@cantinadanonna.com.br") => new()
        {
            Email = email,
            Password = "Massa@Fresca2026",
            FirstName = "Ana",
            LastName = "Souza",
            TermsVersion = "2026-11-01",
            PrivacyPolicyVersion = "2026-09-15"
        };

        private static RegistrationService NewService(IdentityTestDatabase database)
        {
            var context = database.CreateContext();
            return new RegistrationService(context, TestSecurityOptions.Create(), TestLocalizer.Create(), Substitute.For<IEmailService>(),
                Substitute.For<ILogger<RegistrationService>>(), TestVerificationCodeHasher.Create(), TestPasswordHasher.Create());
        }

        // Failure first
        [Fact]
        [Trait("Rule", "R19")]
        public async Task RegisterAsync_EmailAlreadyRegistered_StoresNoConsentRow()
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            await NewService(database).RegisterAsync(Request(), new ClientInfo { IpAddress = "203.0.113.20" });
            var sut = NewService(database);

            // Act
            var act = () => sut.RegisterAsync(Request(), new ClientInfo { IpAddress = "203.0.113.99" });

            // Assert
            await Should.ThrowAsync<BusinessException>(act);
            using var context = database.CreateContext();
            (await context.UserConsents.CountAsync()).ShouldBe(2, "the refused duplicate adds no consent row: only the first registration's two rows exist");
        }

        [Fact]
        [Trait("Rule", "R18")]
        public async Task RegisterAsync_ValidRequest_StoresOneConsentRowPerDocumentWithVersionAddressAndServerTime()
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            var sut = NewService(database);
            var before = DateTime.UtcNow;

            // Act
            await sut.RegisterAsync(Request(), new ClientInfo { IpAddress = "203.0.113.20" });

            // Assert
            using var context = database.CreateContext();
            var user = await context.Users.SingleAsync(u => u.Email == "ana@cantinadanonna.com.br");
            var rows = await context.UserConsents.Where(c => c.UserId == user.Id).ToListAsync();
            rows.Count.ShouldBe(2, "every new account has one consent row for the terms and one for the privacy policy");
            rows.Single(c => c.Document == "terms").Version.ShouldBe("2026-11-01", "the terms row holds the version the person saw");
            rows.Single(c => c.Document == "privacy_policy").Version.ShouldBe("2026-09-15", "the privacy policy row holds the version the person saw");
            rows.ShouldAllBe(c => c.IpAddress == "203.0.113.20", "the address of the request is kept as proof");
            rows.ShouldAllBe(c => c.AcceptedAt >= before && c.AcceptedAt <= DateTime.UtcNow, "the time is the server's, taken when registering");
        }

        [Fact]
        [Trait("Rule", "R18")]
        public async Task RegisterAsync_RequestWithoutAnAddress_StoresTheConsentRowsWithNoAddress()
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            var sut = NewService(database);

            // Act
            await sut.RegisterAsync(Request(), new ClientInfo());

            // Assert
            using var context = database.CreateContext();
            var rows = await context.UserConsents.ToListAsync();
            rows.Count.ShouldBe(2, "consent is stored even when the address is unknown");
            rows.ShouldAllBe(c => c.IpAddress == null, "an unknown address is stored as none, never a made-up value");
        }
    }
}
