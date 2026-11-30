using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Identity.Models.Invitations;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Shared.Utils.Exceptions;
using Shouldly;
using static RestaurantManagement.Modules.Identity.Tests.InvitationHarness;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Accepting an invitation to Cantina da Nonna with a new account stores the same consent proof as registering.
    /// Ana (Owner) invites Bruno (no account) and Rita (has an account) as Waiters at Batel.
    /// </summary>
    public class InvitationAcceptConsentTests
    {
        private const string BrunoEmail = "bruno@exemplo.com.br";

        private static AcceptInvitationWithAccountRequest Acceptance(string token) => new()
        {
            Token = token,
            FirstName = "Bruno",
            LastName = "Souza",
            Password = "Senha@Segura9",
            TermsVersion = "2026-11-01",
            PrivacyPolicyVersion = "2026-09-15"
        };

        private static async Task<string> InviteAsync(InvitationHarness harness, string email)
        {
            await harness.As(AnaId).CreateAsync(Invite(email, (BatelId, new[] { "Waiter" })), "en");
            return harness.LatestTokenSentTo(email);
        }

        // Failure first
        [Fact]
        [Trait("Rule", "T191")]
        public async Task AcceptWithNewAccountAsync_InvitedEmailAlreadyHasAnAccount_StoresNoConsentRow()
        {
            // Arrange
            using var harness = await InvitationHarness.CreateAsync();
            var token = await InviteAsync(harness, "rita@exemplo.com.br");

            // Act
            await Should.ThrowAsync<BusinessException>(() => harness.Anonymous().AcceptWithNewAccountAsync(Acceptance(token), new ClientInfo { IpAddress = "203.0.113.20" }));

            // Assert
            using var context = harness.Database.CreateContext();
            (await context.UserConsents.CountAsync()).ShouldBe(0, "a refused accept leaves no consent proof behind");
        }

        [Fact]
        [Trait("Rule", "T191")]
        public async Task AcceptWithNewAccountAsync_LinkAlreadyUsed_StoresNoSecondPairOfConsentRows()
        {
            // Arrange
            using var harness = await InvitationHarness.CreateAsync();
            var token = await InviteAsync(harness, BrunoEmail);
            await harness.Anonymous().AcceptWithNewAccountAsync(Acceptance(token), new ClientInfo { IpAddress = "203.0.113.20" });

            // Act
            await Should.ThrowAsync<BusinessException>(() => harness.Anonymous().AcceptWithNewAccountAsync(Acceptance(token), new ClientInfo { IpAddress = "203.0.113.99" }));

            // Assert
            using var context = harness.Database.CreateContext();
            (await context.UserConsents.CountAsync()).ShouldBe(2, "the second use of the link is refused and adds no consent row");
        }

        [Fact]
        [Trait("Rule", "T190")]
        public async Task AcceptWithNewAccountAsync_ValidLink_StoresOneConsentRowPerDocumentForTheNewUser()
        {
            // Arrange
            using var harness = await InvitationHarness.CreateAsync();
            var token = await InviteAsync(harness, BrunoEmail);

            // Act
            var accepted = await harness.Anonymous().AcceptWithNewAccountAsync(Acceptance(token), new ClientInfo { IpAddress = "203.0.113.20" });

            // Assert
            using var context = harness.Database.CreateContext();
            var rows = await context.UserConsents.ToListAsync();
            rows.Count.ShouldBe(2, "an invited person gives the same two consents as at registration");
            rows.ShouldAllBe(c => c.UserId == accepted.UserId, "the rows belong to the new user");
            rows.Single(c => c.Document == "terms").Version.ShouldBe("2026-11-01", "the terms row holds the version the person saw");
            rows.Single(c => c.Document == "privacy_policy").Version.ShouldBe("2026-09-15", "the privacy policy row holds the version the person saw");
            rows.ShouldAllBe(c => c.IpAddress == "203.0.113.20", "the address of the request is kept as proof");
            rows.ShouldAllBe(c => c.AcceptedAt == harness.Clock.GetUtcNow().UtcDateTime, "the time is the server's, taken when joining");
        }
    }
}
