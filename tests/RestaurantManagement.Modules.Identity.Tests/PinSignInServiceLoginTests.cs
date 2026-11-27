using NSubstitute;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using RestaurantManagement.Shared.Utils.Exceptions;
using Shouldly;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;
using static RestaurantManagement.Modules.Identity.Tests.PinSignInTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Signing in with a PIN on a tablet (plan 2026-11-26-pin-sign-in, T2) against SQLite, with a substituted session service. The counting
    /// and locking rules are in <see cref="PinSignInServiceLockoutTests"/>. The world is described in <see cref="PinSignInTestSupport"/>.
    /// </summary>
    public class PinSignInServiceLoginTests
    {
        // Failure first
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("token-de-um-tablet-que-nunca-existiu")]
        [InlineData(RevokedTabletToken)]
        [Trait("Rule", "T274")]
        public async Task LoginAsync_MissingUnknownOrRevokedDeviceToken_ThrowsDeviceInvalidAndStartsNoSession(string? deviceToken)
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var sessions = SessionsStub();
            var sut = CreateService(database, new AdjustableTimeProvider(Start), sessions);

            // Act
            var act = () => sut.LoginAsync(deviceToken, Login(DaviId, RightPin), TestClients.KitchenTablet);

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.StatusCode.ShouldBe(401, "a tablet that is not enrolled signs nobody in");
            exception.Code.ShouldBe("device.invalid", "a missing, unknown or revoked token is one refusal");
            await sessions.DidNotReceiveWithAnyArgs().StartPinSessionAsync(default, default, default, default, default!);
        }

        [Theory]
        [InlineData(UnknownIdText, RightPin)]
        [InlineData(LiaIdText, RightPin)]
        [InlineData(DaviIdText, WrongPin)]
        [InlineData(LeoIdText, RightPin)]
        [InlineData(IgorIdText, RightPin)]
        [InlineData(VeraIdText, RightPin)]
        [Trait("Rule", "T281")]
        public async Task LoginAsync_UnknownNoPinWrongPinOtherLocationDeactivatedOrUnverified_ThrowsTheSameInvalidPinAndStartsNoSession(string userId, string pin)
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var sessions = SessionsStub();
            var sut = CreateService(database, new AdjustableTimeProvider(Start), sessions);

            // Act
            var act = () => sut.LoginAsync(BatelTabletToken, Login(Guid.Parse(userId), pin), TestClients.KitchenTablet);

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.StatusCode.ShouldBe(401, "every PIN refusal is a 401");
            exception.Code.ShouldBe("auth.invalid_pin", "an unknown member, a missing PIN, a wrong PIN or a person who may not sign in here look the same");
            await sessions.DidNotReceiveWithAnyArgs().StartPinSessionAsync(default, default, default, default, default!);
        }

        [Fact]
        [Trait("Rule", "T281")]
        public async Task LoginAsync_OwnerWithAStoredPinAndTheRightPin_ThrowsInvalidPin()
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var sessions = SessionsStub();
            var sut = CreateService(database, new AdjustableTimeProvider(Start), sessions);

            // Act
            var act = () => sut.LoginAsync(BatelTabletToken, Login(AnaId, RightPin), TestClients.KitchenTablet);

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.Code.ShouldBe("auth.invalid_pin", "the Owner never signs in with a PIN");
            await sessions.DidNotReceiveWithAnyArgs().StartPinSessionAsync(default, default, default, default, default!);
        }

        // Happy path
        [Fact]
        [Trait("Rule", "T280")]
        public async Task LoginAsync_RightPin_StartsAPinSessionForTheTabletsOrganizationLocationAndDevice()
        {
            // Arrange
            using var database = await CreatePinSignInDatabaseAsync();
            var sessions = SessionsStub();
            var expected = new SessionResult { Auth = new AuthResponse { FirstName = "Davi" }, RefreshToken = "ZGF2aS1waW4tcmVmcmVzaC10b2tlbi0wMDAx" };
            sessions.StartPinSessionAsync(DaviId, CantinaId, BatelId, BatelTabletId, TestClients.KitchenTablet).Returns(expected);
            var sut = CreateService(database, new AdjustableTimeProvider(Start), sessions);

            // Act
            var result = await sut.LoginAsync(BatelTabletToken, Login(DaviId, RightPin), TestClients.KitchenTablet);

            // Assert
            result.ShouldBeSameAs(expected, "the answer is the session started for the member on this tablet, in its organization and location");
        }
    }
}
