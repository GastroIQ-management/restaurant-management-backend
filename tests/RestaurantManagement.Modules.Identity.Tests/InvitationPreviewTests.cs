using NSubstitute;
using NSubstitute.ClearExtensions;
using RestaurantManagement.Modules.Identity.Entities.Invitations;
using RestaurantManagement.Modules.Identity.Models.Invitations;
using RestaurantManagement.Shared.Utils.Exceptions;
using Shouldly;
using static RestaurantManagement.Modules.Identity.Tests.InvitationHarness;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Previewing an invitation to Cantina da Nonna. Ana Souza (Owner) invites Rita (rita@exemplo.com.br) on
    /// 2026-10-20 12:00 UTC; the link lasts 7 days.
    /// </summary>
    public class InvitationPreviewTests
    {
        private const string RitaEmail = "rita@exemplo.com.br";

        public enum LinkState { Expired, AlreadyUsed, Replaced, Cancelled, Unknown }

        [Fact]
        [Trait("Rule", "T175")]
        public async Task PreviewAsync_OpenInvitationForTwoLocations_ShowsOrganizationInviterEmailExpiryAndRolesSortedByLocationName()
        {
            // Arrange
            using var harness = await InvitationHarness.CreateAsync();
            await harness.As(AnaId).CreateAsync(
                Invite(RitaEmail, (MercadoId, new[] { "Cashier", "Waiter" }), (BatelId, new[] { "Waiter" })), "en");
            var token = harness.LatestTokenSentTo(RitaEmail);

            // Act
            var preview = await harness.Anonymous().PreviewAsync(new InvitationPreviewRequest { Token = token });

            // Assert
            preview.OrganizationName.ShouldBe("Cantina da Nonna", "the screen names the organization that invites");
            preview.InviterName.ShouldBe("Ana Souza", "the screen names who invites");
            preview.Email.ShouldBe(RitaEmail, "the screen shows the invited address");
            preview.ExpiresAt.ShouldBe(Start.UtcDateTime.AddDays(7), "the link lasts 7 days");
            preview.Locations.Select(l => l.Name).ShouldBe(new[] { "Batel", "Mercado Municipal" }, "locations are sorted by name");
            preview.Locations[0].Roles.ShouldBe(new[] { "Waiter" });
            preview.Locations[1].Roles.ShouldBe(new[] { "Cashier", "Waiter" }, ignoreOrder: true, "each location lists its role names");
        }

        [Fact]
        [Trait("Rule", "T175")]
        public async Task PreviewAsync_LocationGrantedOnlyLevels_ListsTheLocationWithNoRoles()
        {
            // Arrange
            using var harness = await InvitationHarness.CreateAsync();
            var request = new CreateInvitationRequest
            {
                Id = Guid.NewGuid(),
                Email = RitaEmail,
                Locations = new List<InvitationLocationRequest>
                {
                    new() { LocationId = BatelId, Levels = new Dictionary<string, string> { ["Menus"] = "Read" } }
                }
            };
            await harness.As(AnaId).CreateAsync(request, "en");
            var token = harness.LatestTokenSentTo(RitaEmail);

            // Act
            var preview = await harness.Anonymous().PreviewAsync(new InvitationPreviewRequest { Token = token });

            // Assert
            var location = preview.Locations.ShouldHaveSingleItem("the location is still part of the invitation");
            location.Name.ShouldBe("Batel");
            location.Roles.ShouldBeEmpty("a location granted only levels has no role names");
        }

        [Theory]
        [InlineData(LinkState.Expired)]
        [InlineData(LinkState.AlreadyUsed)]
        [InlineData(LinkState.Replaced)]
        [InlineData(LinkState.Cancelled)]
        [InlineData(LinkState.Unknown)]
        [Trait("Rule", "T176")]
        public async Task PreviewAsync_LinkExpiredUsedReplacedCancelledOrUnknown_RefusesWithTheSameGeneric400(LinkState state)
        {
            // Arrange
            using var harness = await InvitationHarness.CreateAsync();
            await harness.As(AnaId).CreateAsync(Invite(RitaEmail, (BatelId, new[] { "Waiter" })), "en");
            var token = harness.LatestTokenSentTo(RitaEmail);
            await MakeLinkUnusableAsync(harness, state, token);
            var tokenToShow = state == LinkState.Unknown ? "token-que-nunca-foi-emitido" : token;

            // Act
            var exception = await Should.ThrowAsync<BusinessException>(
                () => harness.Anonymous().PreviewAsync(new InvitationPreviewRequest { Token = tokenToShow }));

            // Assert
            exception.StatusCode.ShouldBe(400, "an expired, used, replaced, cancelled or unknown link is refused");
            exception.Message.ShouldBe("InvitationLinkInvalid", "every case gives the same message as accepting, so the reason is not revealed");
        }

        [Fact]
        [Trait("Rule", "T180")]
        public async Task PreviewAsync_OpenInvitation_ChangesNothingAuditsNothingAndTheLinkStillWorks()
        {
            // Arrange
            using var harness = await InvitationHarness.CreateAsync();
            await harness.As(AnaId).CreateAsync(Invite(RitaEmail, (BatelId, new[] { "Waiter" })), "en");
            var token = harness.LatestTokenSentTo(RitaEmail);
            harness.Audit.ClearReceivedCalls();
            harness.Email.ClearReceivedCalls();

            // Act
            await harness.Anonymous().PreviewAsync(new InvitationPreviewRequest { Token = token });
            await harness.Anonymous().PreviewAsync(new InvitationPreviewRequest { Token = token });

            // Assert
            using (var context = harness.Database.CreateContext())
            {
                var stored = context.Set<OrganizationInvitation>().Single();
                stored.UsedAt.ShouldBeNull("looking at an invitation does not use it");
                stored.CancelledAt.ShouldBeNull();
                stored.ReplacedAt.ShouldBeNull();
            }
            harness.Audit.ReceivedCalls().ShouldBeEmpty("a preview writes no audit entry");
            harness.SentEmails().ShouldBeEmpty("a preview sends no email");
            await harness.As(RitaId).AcceptAsync(new AcceptInvitationRequest { Token = token });
            harness.IsMemberOfCantina(RitaId).ShouldBeTrue("the invitation is still open after being previewed");
        }

        private static async Task MakeLinkUnusableAsync(InvitationHarness harness, LinkState state, string token)
        {
            switch (state)
            {
                case LinkState.Expired:
                    harness.Clock.Advance(TimeSpan.FromDays(7) + TimeSpan.FromSeconds(1));
                    break;
                case LinkState.AlreadyUsed:
                    await harness.As(RitaId).AcceptAsync(new AcceptInvitationRequest { Token = token });
                    break;
                case LinkState.Replaced:
                    await harness.As(AnaId).CreateAsync(Invite(RitaEmail, (BatelId, new[] { "Cashier" })), "en");
                    break;
                case LinkState.Cancelled:
                    using (var context = harness.Database.CreateContext())
                    {
                        var id = context.Set<OrganizationInvitation>().Single().Id;
                        await harness.As(AnaId).CancelAsync(id);
                    }
                    break;
            }
        }
    }
}
