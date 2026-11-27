using System.IdentityModel.Tokens.Jwt;
using NSubstitute;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Services.Organization;
using RestaurantManagement.Shared.Utils.Exceptions;
using Sentry;
using Shouldly;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;
using static RestaurantManagement.Modules.Identity.Tests.PinSessionTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Starting and renewing a PIN session (plan 2026-11-26-pin-session-tokens, T1) against SQLite. Maria belongs to Cantina da Nonna
    /// and Trattoria do Sol and signs in with her PIN on the tablet enrolled at Batel.
    /// </summary>
    public class SessionServicePinSessionTests
    {
        private static SessionService CreateSut(IdentityDbContext context, TimeProvider clock)
        {
            var jwtOptions = TestJwtOptions.Create();
            var lookup = Substitute.For<IOrganizationLookup>();
            lookup.GetOrganizationsAsync(Arg.Any<IReadOnlyCollection<Guid>>()).Returns(call =>
                new[]
                {
                    new OrganizationSummaryDto { Id = CantinaId, Name = "Cantina da Nonna", IsActive = true },
                    new OrganizationSummaryDto { Id = TrattoriaId, Name = "Trattoria do Sol", IsActive = true }
                }.Where(o => call.Arg<IReadOnlyCollection<Guid>>().Contains(o.Id)).ToList());
            return new SessionService(context, TestSecurityOptions.Create(), jwtOptions, TestLocalizer.Create(), Substitute.For<IHub>(), lookup,
                new RefreshTokenService(context, jwtOptions, TestSecurityOptions.Create(), clock), TestPasswordHasher.Create());
        }

        private static async Task<SessionResult> StartAsync(IdentityTestDatabase database, TimeProvider clock, Guid? userId = null)
        {
            using var context = database.CreateContext();
            return await CreateSut(context, clock).StartPinSessionAsync(userId ?? MariaId, CantinaId, BatelId, BatelTabletId, TestClients.KitchenTablet);
        }

        private static async Task<SessionResult> RefreshAsync(IdentityTestDatabase database, TimeProvider clock, string? token)
        {
            using var context = database.CreateContext();
            return await CreateSut(context, clock).RefreshTokenAsync(token);
        }

        private static string? Claim(string accessToken, string type)
            => new JwtSecurityTokenHandler().ReadJwtToken(accessToken).Claims.SingleOrDefault(c => c.Type == type)?.Value;

        // Failure first
        [Fact]
        [Trait("Rule", "L46")]
        public async Task StartPinSessionAsync_DeactivatedUser_ThrowsInvalidSessionAndStoresNoToken()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            using (var context = database.CreateContext())
            {
                context.Users.Single(u => u.Id == MariaId).IsActive = false;
                await context.SaveChangesAsync();
            }

            // Act
            var act = () => StartAsync(database, new AdjustableTimeProvider(Start));

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.StatusCode.ShouldBe(401, "a deactivated person gets no PIN session");
            exception.Code.ShouldBe("session.invalid_or_expired");
            (await RowsAsync(database)).ShouldBeEmpty("a refused start leaves no token behind");
        }

        [Fact]
        [Trait("Rule", "F28")]
        public async Task RefreshTokenAsync_PinSessionOnARevokedTablet_ThrowsInvalidSessionAndLeavesNoActiveToken()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var started = await StartAsync(database, clock);
            await SetDeviceAsync(database, BatelTabletId, revoked: true);
            clock.Advance(TimeSpan.FromMinutes(5));

            // Act
            var act = () => RefreshAsync(database, clock, started.RefreshToken);

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.StatusCode.ShouldBe(401, "a removed tablet's sessions cannot be renewed");
            exception.Code.ShouldBe("session.invalid_or_expired");
            (await RowsAsync(database)).ShouldAllBe(t => t.RevokedAt != null, "no active token is left behind");
        }

        [Fact]
        [Trait("Rule", "F29")]
        public async Task RefreshTokenAsync_PinSessionOnATabletNowAtAnotherLocation_ThrowsInvalidSession()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var started = await StartAsync(database, clock);
            await SetDeviceAsync(database, BatelTabletId, locationId: MercadoId);
            clock.Advance(TimeSpan.FromMinutes(5));

            // Act
            var act = () => RefreshAsync(database, clock, started.RefreshToken);

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.StatusCode.ShouldBe(401, "a session never follows its tablet to another location");
            (await RowsAsync(database)).ShouldAllBe(t => t.RevokedAt != null, "no active token is left behind");
        }

        [Fact]
        [Trait("Rule", "F30")]
        public async Task RefreshTokenAsync_PinSessionOfAMemberWhoNoLongerHasAPin_ThrowsInvalidSession()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var started = await StartAsync(database, clock);
            await ClearPinAsync(database, MariaId, CantinaId);
            clock.Advance(TimeSpan.FromMinutes(5));

            // Act
            var act = () => RefreshAsync(database, clock, started.RefreshToken);

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.StatusCode.ShouldBe(401, "without a PIN the session cannot continue");
            (await RowsAsync(database)).ShouldAllBe(t => t.RevokedAt != null, "no active token is left behind");
        }

        [Fact]
        [Trait("Rule", "S18")]
        public async Task SelectOrganizationAsync_PinSession_ThrowsInvalidSessionAndKeepsTheSessionAsItWas()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var started = await StartAsync(database, clock);
            using var context = database.CreateContext();

            // Act
            var act = () => CreateSut(context, clock).SelectOrganizationAsync(
                MariaId, new SelectOrganizationRequest { OrganizationId = TrattoriaId }, started.RefreshToken, TestClients.KitchenTablet);

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.StatusCode.ShouldBe(401, "the tablet belongs to one organization, so a PIN session cannot switch");
            exception.Code.ShouldBe("session.invalid_or_expired");
            var rows = await RowsAsync(database);
            rows.ShouldHaveSingleItem("nothing new is issued").RevokedAt.ShouldBeNull("the PIN session stays as it was");
        }

        [Fact]
        [Trait("Rule", "L45")]
        public async Task StartPinSessionAsync_MemberOfTwoOrganizations_TokenCarriesThatOrganizationAndTheTabletsLocation()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();

            // Act
            var result = await StartAsync(database, new AdjustableTimeProvider(Start));

            // Assert
            Claim(result.Auth.Token!, AppClaimTypes.OrganizationId).ShouldBe(CantinaId.ToString(), "the session is for the tablet's organization, not chosen by membership count");
            Claim(result.Auth.Token!, AppClaimTypes.LocationId).ShouldBe(BatelId.ToString(), "the access token is bound to the tablet's location");
            result.Auth.LocationId.ShouldBe(BatelId, "the answer names the location");
            result.RefreshTokenExpiresAt.ShouldBe(Start.UtcDateTime.AddMinutes(30), "the refresh token ends after 30 idle minutes");
        }

        [Fact]
        [Trait("Rule", "F27")]
        public async Task RefreshTokenAsync_PinSession_NewTokensKeepOrganizationAndLocation()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var started = await StartAsync(database, clock);
            clock.Advance(TimeSpan.FromMinutes(10));

            // Act
            var refreshed = await RefreshAsync(database, clock, started.RefreshToken);

            // Assert
            Claim(refreshed.Auth.Token!, AppClaimTypes.OrganizationId).ShouldBe(CantinaId.ToString(), "a refresh keeps the organization");
            Claim(refreshed.Auth.Token!, AppClaimTypes.LocationId).ShouldBe(BatelId.ToString(), "a refresh keeps the location in the access token");
            refreshed.Auth.LocationId.ShouldBe(BatelId, "the answer still names the location");
            var replacement = await RowOfAsync(database, refreshed.RefreshToken);
            replacement.DeviceId.ShouldBe(BatelTabletId, "the new refresh token stays bound to the tablet");
            replacement.LocationId.ShouldBe(BatelId, "the new refresh token stays bound to the location");
        }

        // Guard: password sessions never get a location
        [Fact]
        [Trait("Rule", "F31")]
        public async Task RefreshTokenAsync_PasswordSession_TokenHasNoLocationClaimAndAnswerNoLocation()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var issued = await IssuePasswordAsync(database, clock, MariaId, CantinaId);

            // Act
            var refreshed = await RefreshAsync(database, clock, issued.Token);

            // Assert
            Claim(refreshed.Auth.Token!, AppClaimTypes.LocationId).ShouldBeNull("a password session is not bound to a location");
            refreshed.Auth.LocationId.ShouldBeNull("the answer names no location");
            Claim(refreshed.Auth.Token!, AppClaimTypes.OrganizationId).ShouldBe(CantinaId.ToString(), "the organization is kept as before");
        }
    }
}
