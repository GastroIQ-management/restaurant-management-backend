using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Identity.Entities.Devices;
using RestaurantManagement.Shared.Utils.Exceptions;
using Shouldly;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;
using static RestaurantManagement.Modules.Identity.Tests.PinSignInTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Who may sign in on a tablet (plan 2026-11-26-pin-sign-in, T1) against SQLite. The world is described in <see cref="PinSignInTestSupport"/>.
    /// </summary>
    public class PinSignInServiceListTests
    {
        // Failure first
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("token-de-um-tablet-que-nunca-existiu")]
        [InlineData(RevokedTabletToken)]
        [Trait("Rule", "T274")]
        public async Task ListMembersAsync_MissingUnknownOrRevokedDeviceToken_ThrowsDeviceInvalid(string? deviceToken)
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var sut = CreateService(database, new AdjustableTimeProvider(Start));

            // Act
            var act = () => sut.ListMembersAsync(deviceToken);

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.StatusCode.ShouldBe(401, "a tablet that is not enrolled lists nobody");
            exception.Code.ShouldBe("device.invalid", "a missing, unknown or revoked token is one refusal");
        }

        [Fact]
        [Trait("Rule", "T276")]
        public async Task ListMembersAsync_OwnerNoPinOtherLocationDeactivatedOrUnverified_AreNotListed()
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var sut = CreateService(database, new AdjustableTimeProvider(Start));

            // Act
            var response = await sut.ListMembersAsync(BatelTabletToken);

            // Assert
            response.Members.Select(m => m.UserId).ShouldNotContain(AnaId, "the Owner never signs in with a PIN, even with a stored one");
            response.Members.Select(m => m.UserId).ShouldNotContain(Guid.Parse(LiaIdText), "a member with no PIN cannot sign in");
            response.Members.Select(m => m.UserId).ShouldNotContain(Guid.Parse(LeoIdText), "a member with no level at this tablet's location is not listed");
            response.Members.Select(m => m.UserId).ShouldNotContain(Guid.Parse(IgorIdText), "a deactivated person is not listed");
            response.Members.Select(m => m.UserId).ShouldNotContain(Guid.Parse(VeraIdText), "a person who never verified the email is not listed");
            response.Members.Count.ShouldBe(6, "the six qualifying members are still listed");
        }

        [Fact]
        [Trait("Rule", "T277")]
        public async Task ListMembersAsync_MemberOfTwoOrganizations_AnotherOrganizationsMembersAreNeverListed()
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var sut = CreateService(database, new AdjustableTimeProvider(Start));

            // Act
            var cantina = await sut.ListMembersAsync(BatelTabletToken);
            var trattoria = await CreateService(database, new AdjustableTimeProvider(Start)).ListMembersAsync(CentroTabletToken);

            // Assert
            cantina.Members.Count(m => m.UserId == MariaId).ShouldBe(1, "a person of two organizations is listed once, on each organization's own tablet");
            cantina.Members.Select(m => m.UserId).ShouldNotContain(PaoloId, "a member of Trattoria is never listed on Cantina's tablet");
            trattoria.Members.Select(m => m.UserId).Order().ToList().ShouldBe(new[] { MariaId, PaoloId }.Order().ToList(), "Trattoria's tablet lists only Trattoria's members");
        }

        // Happy path
        [Fact]
        [Trait("Rule", "T275")]
        public async Task ListMembersAsync_TabletAtBatel_ListsQualifyingMembersSortedByFirstNameAndLastInitial()
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var sut = CreateService(database, new AdjustableTimeProvider(Start));

            // Act
            var response = await sut.ListMembersAsync(BatelTabletToken);

            // Assert
            response.LocationId.ShouldBe(BatelId, "the answer names the tablet's location");
            response.LocationName.ShouldBe("Batel", "the answer names the tablet's location");
            response.Members.Select(m => m.DisplayName).ShouldBe(
                new[] { "Bia R.", "Caio N.", "Davi L.", "Kaue D.", "Maria S.", "Nina P." },
                "each member shows first name and last-name initial only, sorted by name");
            response.Members.Single(m => m.DisplayName == "Davi L.").UserId.ShouldBe(DaviId, "the ID needed to sign in comes with the name");
        }

        [Fact]
        [Trait("Rule", "T278")]
        public async Task ListMembersAsync_ActiveTablet_RecordsItsLastSeenTimeAsNow()
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start.AddHours(3));
            var sut = CreateService(database, clock);

            // Act
            await sut.ListMembersAsync(BatelTabletToken);

            // Assert
            using var context = database.CreateContext();
            var tablet = await context.Set<Device>().AsNoTracking().SingleAsync(d => d.Id == BatelTabletId);
            tablet.LastSeenAt.ShouldBe(Start.AddHours(3).UtcDateTime, "the tablet's last seen time is updated each time it lists its members");
        }
    }
}
