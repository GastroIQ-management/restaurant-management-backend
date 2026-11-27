using RestaurantManagement.Modules.Identity.Models.Devices;
using Shouldly;
using static RestaurantManagement.Modules.Identity.Tests.DeviceTestSupport;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;
using static RestaurantManagement.Modules.Identity.Tests.PinSessionTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Moving or removing a tablet ends the PIN sessions started on it (plan 2026-11-26-pin-session-tokens, T2), against SQLite with the
    /// real refresh token service. Maria and Davi signed in with their PIN on the Batel tablet; Maria also on the Mercado Municipal tablet.
    /// </summary>
    public class DeviceServiceSessionTests
    {
        [Fact]
        [Trait("Rule", "T261")]
        public async Task MoveAsync_TabletWithPinSessions_RevokesEverySessionStartedOnItAndKeepsOtherTablets()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var maria = await IssuePinAsync(database, clock, MariaId, CantinaId, BatelId, BatelTabletId);
            var davi = await IssuePinAsync(database, clock, DaviId, CantinaId, BatelId, BatelTabletId);
            var otherTablet = await IssuePinAsync(database, clock, MariaId, CantinaId, MercadoId, MercadoTabletId);
            var sut = CreateDeviceService(database, refreshTokens: Tokens(database, clock));

            // Act
            await sut.MoveAsync(BatelTabletId, new MoveDeviceRequest { LocationId = MercadoId });

            // Assert
            var row = await RowOfAsync(database, maria.Token);
            row.RevokedAt.ShouldNotBeNull("a session started at the old location ends when its tablet moves");
            row.RevocationReason.ShouldBe("device_changed", "the reason is recorded");
            (await RowOfAsync(database, davi.Token)).RevokedAt.ShouldNotBeNull("every member's session on that tablet ends");
            (await RowOfAsync(database, otherTablet.Token)).RevokedAt.ShouldBeNull("another tablet's session survives");
        }

        [Fact]
        [Trait("Rule", "T262")]
        public async Task MoveAsync_TabletMovedToItsOwnLocation_RevokesNothing()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var maria = await IssuePinAsync(database, clock, MariaId, CantinaId, BatelId, BatelTabletId);
            var sut = CreateDeviceService(database, refreshTokens: Tokens(database, clock));

            // Act
            await sut.MoveAsync(BatelTabletId, new MoveDeviceRequest { LocationId = BatelId });

            // Assert
            (await RowOfAsync(database, maria.Token)).RevokedAt.ShouldBeNull("a move that changes nothing leaves the sessions alone");
        }

        [Fact]
        [Trait("Rule", "T263")]
        public async Task RevokeAsync_TabletWithPinSessions_RevokesEverySessionStartedOnItAndKeepsOtherTablets()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var maria = await IssuePinAsync(database, clock, MariaId, CantinaId, BatelId, BatelTabletId);
            var otherTablet = await IssuePinAsync(database, clock, MariaId, CantinaId, MercadoId, MercadoTabletId);
            var sut = CreateDeviceService(database, refreshTokens: Tokens(database, clock));

            // Act
            await sut.RevokeAsync(BatelTabletId);

            // Assert
            var row = await RowOfAsync(database, maria.Token);
            row.RevokedAt.ShouldNotBeNull("a lost tablet's sessions end at once");
            row.RevocationReason.ShouldBe("device_changed", "the reason is recorded");
            (await RowOfAsync(database, otherTablet.Token)).RevokedAt.ShouldBeNull("another tablet's session survives");
        }

        [Fact]
        [Trait("Rule", "T264")]
        public async Task RevokeAsync_UnknownTablet_RefusesAndRevokesNoSession()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var maria = await IssuePinAsync(database, clock, MariaId, CantinaId, BatelId, BatelTabletId);
            var sut = CreateDeviceService(database, refreshTokens: Tokens(database, clock));

            // Act
            var act = () => sut.RevokeAsync(Guid.NewGuid());

            // Assert
            await act.ShouldThrowAsync<RestaurantManagement.Shared.Utils.Exceptions.BusinessException>();
            (await RowOfAsync(database, maria.Token)).RevokedAt.ShouldBeNull("a refused removal ends no session");
        }
    }
}
