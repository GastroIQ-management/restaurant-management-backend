using RestaurantManagement.Modules.Identity.Entities.Sessions;
using Shouldly;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;
using static RestaurantManagement.Modules.Identity.Tests.PinSessionTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// The limits and revocation of PIN sessions (plan 2026-11-26-pin-session-tokens, T1 and T2) against SQLite with a clock the
    /// test moves. A PIN session ends after 30 minutes without use and 12 hours after sign-in; Maria signs in on the tablet at Batel.
    /// </summary>
    public class RefreshTokenServicePinSessionTests
    {
        // Failure first: limits of a PIN session
        [Fact]
        [Trait("Rule", "F22")]
        public async Task RotateAsync_PinSessionIdleFor31Minutes_ReturnsNullWithoutRevokingIt()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var issued = await IssuePinAsync(database, clock, MariaId, CantinaId, BatelId, BatelTabletId);
            clock.Advance(TimeSpan.FromMinutes(31));

            // Act
            var replacement = await Tokens(database, clock).RotateAsync(issued.Token);

            // Assert
            replacement.ShouldBeNull("a PIN session unused for 31 minutes is over");
            (await RowOfAsync(database, issued.Token)).RevokedAt.ShouldBeNull("an idle token just expires, nothing is revoked");
        }

        [Fact]
        [Trait("Rule", "F23")]
        public async Task RotateAsync_PinSessionStarted12HoursAndOneMinuteAgoWithUnexpiredToken_ReturnsNullWithoutRevokingIt()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            // The clock is the real time so a rule-free implementation (which reads real time) cannot pass by treating the row as expired.
            var now = DateTime.UtcNow;
            var clock = new AdjustableTimeProvider(new DateTimeOffset(now, TimeSpan.Zero));
            var started = now.AddHours(-12).AddMinutes(-1);
            var raw = await SeedPinRowAsync(database, MariaId, CantinaId, BatelId, BatelTabletId, started, now.AddMinutes(10));

            // Act
            var replacement = await Tokens(database, clock).RotateAsync(raw);

            // Assert
            replacement.ShouldBeNull("a PIN session ends 12 hours after sign-in, however recently it was used");
            (await RowOfAsync(database, raw)).RevokedAt.ShouldBeNull("nothing is revoked");
        }

        [Fact]
        [Trait("Rule", "F21")]
        public async Task IssuePinSessionAsync_NewSignIn_StoresDeviceAndLocationAndEndsIn30Minutes()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);

            // Act
            var issued = await IssuePinAsync(database, clock, MariaId, CantinaId, BatelId, BatelTabletId);

            // Assert
            var row = await RowOfAsync(database, issued.Token);
            row.OrganizationId.ShouldBe(CantinaId);
            row.LocationId.ShouldBe(BatelId, "the session remembers the location of the tablet");
            row.DeviceId.ShouldBe(BatelTabletId, "the session remembers the tablet it started on");
            row.SessionStartedAt.ShouldBe(Start.UtcDateTime, "the sign-in time is stored");
            row.ExpiresAt.ShouldBe(Start.UtcDateTime.AddMinutes(30), "a PIN session ends 30 minutes after its last use");
            issued.LocationId.ShouldBe(BatelId, "the caller learns the location");
            issued.DeviceId.ShouldBe(BatelTabletId, "the caller learns the device");
        }

        [Fact]
        [Trait("Rule", "F24")]
        public async Task RotateAsync_PinSessionIdleFor29Minutes_KeepsLocationAndDeviceAndRenewsFor30Minutes()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var issued = await IssuePinAsync(database, clock, MariaId, CantinaId, BatelId, BatelTabletId);
            clock.Advance(TimeSpan.FromMinutes(29));

            // Act
            var replacement = await Tokens(database, clock).RotateAsync(issued.Token);

            // Assert
            replacement.ShouldNotBeNull("29 idle minutes is still inside the limit");
            var row = await RowOfAsync(database, replacement!.Token);
            row.LocationId.ShouldBe(BatelId, "a refresh keeps the location");
            row.DeviceId.ShouldBe(BatelTabletId, "a refresh keeps the device");
            row.FamilyId.ShouldBe(issued.FamilyId, "the replacement stays in the same family");
            row.SessionStartedAt.ShouldBe(Start.UtcDateTime, "a refresh never moves the sign-in time");
            row.ExpiresAt.ShouldBe(clock.GetUtcNow().UtcDateTime.AddMinutes(30), "the idle limit restarts at each use");
        }

        [Fact]
        [Trait("Rule", "F25")]
        public async Task RotateAsync_PinSessionStarted11Hours59MinutesAgo_ReplacementEndsAtTwelveHoursAfterSignIn()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var started = Start.UtcDateTime.AddHours(-11).AddMinutes(-59);
            var raw = await SeedPinRowAsync(database, MariaId, CantinaId, BatelId, BatelTabletId, started, Start.UtcDateTime.AddMinutes(10));

            // Act
            var replacement = await Tokens(database, clock).RotateAsync(raw);

            // Assert
            replacement.ShouldNotBeNull("11 hours 59 minutes after sign-in is still inside the limit");
            replacement!.ExpiresAt.ShouldBe(started.AddHours(12), "the replacement never outlives 12 hours after sign-in, even with 30 idle minutes left");
        }

        // Guard: password sessions keep their own, longer limits
        [Fact]
        [Trait("Rule", "F26")]
        public async Task RotateAsync_PasswordSessionIdleFor31Minutes_StillRotatesAndKeepsNoLocation()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var issued = await IssuePasswordAsync(database, clock, MariaId, CantinaId);
            clock.Advance(TimeSpan.FromMinutes(31));

            // Act
            var replacement = await Tokens(database, clock).RotateAsync(issued.Token);

            // Assert
            replacement.ShouldNotBeNull("the 30-minute limit belongs to PIN sessions only");
            replacement!.LocationId.ShouldBeNull("a password session has no location");
        }

        // Revocation (T2)
        [Fact]
        [Trait("Rule", "T258")]
        public async Task RevokeForDeviceAsync_TwoTabletsAndAPasswordSession_RevokesOnlyThatTabletsActiveTokens()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var onBatel = await IssuePinAsync(database, clock, MariaId, CantinaId, BatelId, BatelTabletId);
            var alsoOnBatel = await IssuePinAsync(database, clock, DaviId, CantinaId, BatelId, BatelTabletId);
            var onMercado = await IssuePinAsync(database, clock, MariaId, CantinaId, MercadoId, MercadoTabletId);
            var password = await IssuePasswordAsync(database, clock, MariaId, CantinaId);

            // Act
            var revoked = await Tokens(database, clock).RevokeForDeviceAsync(BatelTabletId, RefreshToken.ReasonDeviceChanged);

            // Assert
            revoked.ShouldBe(2, "both members' sessions on that tablet end");
            var first = await RowOfAsync(database, onBatel.Token);
            first.RevokedAt.ShouldNotBeNull("the member's session on that tablet is revoked");
            first.RevocationReason.ShouldBe("device_changed", "the reason is recorded");
            (await RowOfAsync(database, alsoOnBatel.Token)).RevokedAt.ShouldNotBeNull("every member's session on that tablet is revoked");
            (await RowOfAsync(database, onMercado.Token)).RevokedAt.ShouldBeNull("another tablet's session survives");
            (await RowOfAsync(database, password.Token)).RevokedAt.ShouldBeNull("a password session survives");
        }

        [Fact]
        [Trait("Rule", "T259")]
        public async Task RevokePinSessionsAsync_MemberWithPinAndPasswordSessions_RevokesOnlyThePinSessionsWithReason()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var pinOnBatel = await IssuePinAsync(database, clock, MariaId, CantinaId, BatelId, BatelTabletId);
            var pinOnMercado = await IssuePinAsync(database, clock, MariaId, CantinaId, MercadoId, MercadoTabletId);
            var password = await IssuePasswordAsync(database, clock, MariaId, CantinaId);

            // Act
            var revoked = await Tokens(database, clock).RevokePinSessionsAsync(MariaId, CantinaId, RefreshToken.ReasonPinChanged);

            // Assert
            revoked.ShouldBe(2, "both PIN sessions of the member end");
            var row = await RowOfAsync(database, pinOnBatel.Token);
            row.RevokedAt.ShouldNotBeNull("a PIN session ends when the PIN changes");
            row.RevocationReason.ShouldBe("pin_changed", "the reason is recorded");
            (await RowOfAsync(database, pinOnMercado.Token)).RevokedAt.ShouldNotBeNull("every tablet's session of the member ends");
            (await RowOfAsync(database, password.Token)).RevokedAt.ShouldBeNull("the member's password session stays");
        }

        [Fact]
        [Trait("Rule", "T260")]
        public async Task RevokePinSessionsAsync_OtherMemberAndOtherOrganization_LeavesTheirPinSessionsActive()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var mariaInCantina = await IssuePinAsync(database, clock, MariaId, CantinaId, BatelId, BatelTabletId);
            var daviInCantina = await IssuePinAsync(database, clock, DaviId, CantinaId, BatelId, BatelTabletId);
            var mariaInTrattoria = await IssuePinAsync(database, clock, MariaId, TrattoriaId, TrattoriaCentroId, Guid.NewGuid());

            // Act
            await Tokens(database, clock).RevokePinSessionsAsync(MariaId, CantinaId, RefreshToken.ReasonPinChanged);

            // Assert
            (await RowOfAsync(database, mariaInCantina.Token)).RevokedAt.ShouldNotBeNull("the member's PIN session in that organization ends");
            (await RowOfAsync(database, daviInCantina.Token)).RevokedAt.ShouldBeNull("another member's PIN session survives");
            (await RowOfAsync(database, mariaInTrattoria.Token)).RevokedAt.ShouldBeNull("the same member's PIN session in another organization survives");
        }
    }
}
