using NSubstitute;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Shared.Utils.Exceptions;
using Shouldly;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;
using static RestaurantManagement.Modules.Identity.Tests.PinSignInTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// The wrong-PIN counts and locks of PIN sign-in (plan 2026-11-26-pin-sign-in, T2): 5 wrong PINs lock a member for 15 minutes on every
    /// tablet; 20 wrong PINs within 60 minutes lock one tablet for 15 minutes. Against SQLite with a clock a test moves; the clock starts at
    /// <see cref="PinSignInTestSupport.Start"/>. The world is described in <see cref="PinSignInTestSupport"/>.
    /// </summary>
    public class PinSignInServiceLockoutTests
    {
        private static async Task<SessionResult> RightPinAsync(Services.Pins.PinSignInService sut, string deviceToken, Guid userId)
            => await sut.LoginAsync(deviceToken, Login(userId, RightPin), TestClients.KitchenTablet);

        // Failure first
        [Fact]
        [Trait("Rule", "T282")]
        public async Task LoginAsync_FifthWrongPin_LocksTheMemberSoTheRightPinIsRefused()
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var sessions = SessionsStub();
            var sut = CreateService(database, new AdjustableTimeProvider(Start), sessions);
            await WrongPinsAsync(sut, BatelTabletToken, DaviId, 5);

            // Act
            var act = () => RightPinAsync(sut, BatelTabletToken, DaviId);

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.Code.ShouldBe("auth.invalid_pin", "the fifth wrong PIN locks the member's PIN sign-in for 15 minutes, and a locked member looks like a wrong PIN");
            await sessions.DidNotReceiveWithAnyArgs().StartPinSessionAsync(default, default, default, default, default!);
        }

        [Fact]
        [Trait("Rule", "T286")]
        public async Task LoginAsync_TwentyWrongPinsAcrossMembersOnOneTablet_RefusesEvenARightPinOfAnotherMember()
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var sessions = SessionsStub();
            var sut = CreateService(database, new AdjustableTimeProvider(Start), sessions);
            foreach (var userId in FiveMembers)
                await WrongPinsAsync(sut, BatelTabletToken, userId, 4);

            // Act
            var act = () => RightPinAsync(sut, BatelTabletToken, MariaId);

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.Code.ShouldBe("auth.invalid_pin", "twenty wrong PINs on one tablet lock the tablet for 15 minutes, so trying every member stops");
            await sessions.DidNotReceiveWithAnyArgs().StartPinSessionAsync(default, default, default, default, default!);
        }

        [Fact]
        [Trait("Rule", "T287")]
        public async Task LoginAsync_TabletLockedByTwentyWrongPins_AnotherTabletStillSignsInAnyMember()
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var sessions = SessionsStub();
            var sut = CreateService(database, new AdjustableTimeProvider(Start), sessions);
            foreach (var userId in FiveMembers)
                await WrongPinsAsync(sut, BatelTabletToken, userId, 4);

            // Act
            await RightPinAsync(sut, SecondBatelTabletToken, MariaId);

            // Assert
            await sessions.Received(1).StartPinSessionAsync(MariaId, CantinaId, BatelId, SecondBatelTabletId, Arg.Any<ClientInfo>());
        }

        [Fact]
        [Trait("Rule", "T288")]
        public async Task LoginAsync_MemberLockedOnOneTablet_IsRefusedOnEveryOtherTabletToo()
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var sessions = SessionsStub();
            var sut = CreateService(database, new AdjustableTimeProvider(Start), sessions);
            await WrongPinsAsync(sut, BatelTabletToken, DaviId, 5);

            // Act
            var act = () => RightPinAsync(sut, SecondBatelTabletToken, DaviId);

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.Code.ShouldBe("auth.invalid_pin", "a member's lock follows the member to every tablet");
            await sessions.DidNotReceiveWithAnyArgs().StartPinSessionAsync(default, default, default, default, default!);
        }

        // Edge cases
        [Fact]
        [Trait("Rule", "T295")]
        public async Task LoginAsync_TabletLockExpiredAfterFifteenMinutes_SignsIn()
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var sessions = SessionsStub();
            var clock = new AdjustableTimeProvider(Start);
            var sut = CreateService(database, clock, sessions);
            foreach (var userId in FiveMembers)
                await WrongPinsAsync(sut, BatelTabletToken, userId, 4);
            clock.Advance(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1));

            // Act
            await RightPinAsync(sut, BatelTabletToken, MariaId);

            // Assert
            await sessions.Received(1).StartPinSessionAsync(MariaId, CantinaId, BatelId, BatelTabletId, Arg.Any<ClientInfo>());
        }

        [Fact]
        [Trait("Rule", "T283")]
        public async Task LoginAsync_FourWrongPinsThenTheRightOneTwice_SignsInBothTimesBecauseASuccessResetsTheCount()
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var sessions = SessionsStub();
            var sut = CreateService(database, new AdjustableTimeProvider(Start), sessions);
            await WrongPinsAsync(sut, BatelTabletToken, DaviId, 4);
            await RightPinAsync(sut, BatelTabletToken, DaviId);
            await WrongPinsAsync(sut, BatelTabletToken, DaviId, 4);

            // Act
            await RightPinAsync(sut, BatelTabletToken, DaviId);

            // Assert
            await sessions.Received(2).StartPinSessionAsync(DaviId, CantinaId, BatelId, BatelTabletId, Arg.Any<ClientInfo>());
        }

        [Fact]
        [Trait("Rule", "T284")]
        public async Task LoginAsync_MemberLockExpiredAfterFifteenMinutes_SignsIn()
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var sessions = SessionsStub();
            var clock = new AdjustableTimeProvider(Start);
            var sut = CreateService(database, clock, sessions);
            await WrongPinsAsync(sut, BatelTabletToken, DaviId, 5);
            clock.Advance(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1));

            // Act
            await RightPinAsync(sut, BatelTabletToken, DaviId);

            // Assert
            await sessions.Received(1).StartPinSessionAsync(DaviId, CantinaId, BatelId, BatelTabletId, Arg.Any<ClientInfo>());
        }

        [Fact]
        [Trait("Rule", "T285")]
        public async Task LoginAsync_WrongPinDuringTheLock_IsNotCountedSoTheLockStillEndsAfterFifteenMinutes()
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var sessions = SessionsStub();
            var clock = new AdjustableTimeProvider(Start);
            var sut = CreateService(database, clock, sessions);
            await WrongPinsAsync(sut, BatelTabletToken, DaviId, 5);
            clock.Advance(TimeSpan.FromMinutes(10));
            await WrongPinsAsync(sut, BatelTabletToken, DaviId, 1);
            clock.Advance(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1));

            // Act
            await RightPinAsync(sut, BatelTabletToken, DaviId);

            // Assert
            await sessions.Received(1).StartPinSessionAsync(DaviId, CantinaId, BatelId, BatelTabletId, Arg.Any<ClientInfo>());
        }

        [Fact]
        [Trait("Rule", "T289")]
        public async Task LoginAsync_TenWrongPinsThenTenMoreAfterSixtyOneMinutes_DoesNotLockTheTablet()
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var sessions = SessionsStub();
            var clock = new AdjustableTimeProvider(Start);
            var sut = CreateService(database, clock, sessions);
            foreach (var userId in FiveMembers)
                await WrongPinsAsync(sut, BatelTabletToken, userId, 2);
            clock.Advance(TimeSpan.FromMinutes(61));
            foreach (var userId in FiveMembers)
                await WrongPinsAsync(sut, BatelTabletToken, userId, 2);

            // Act
            await RightPinAsync(sut, BatelTabletToken, MariaId);

            // Assert
            await sessions.Received(1).StartPinSessionAsync(MariaId, CantinaId, BatelId, BatelTabletId, Arg.Any<ClientInfo>());
        }
    }
}
