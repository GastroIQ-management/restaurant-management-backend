using NSubstitute;
using NSubstitute.ExceptionExtensions;
using RestaurantManagement.Modules.Identity.Models.Pins;
using RestaurantManagement.Modules.Identity.Services.Members;
using RestaurantManagement.Shared.Utils.Exceptions;
using Shouldly;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;
using static RestaurantManagement.Modules.Identity.Tests.MemberPinTestSupport;
using static RestaurantManagement.Modules.Identity.Tests.PinSessionTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Setting or clearing a PIN ends that member's PIN sessions in the organization (plan 2026-11-26-pin-session-tokens, T2), against
    /// SQLite with the real refresh token service. Maria is the member; Ana the Owner who manages her; Davi a second member of Cantina.
    /// </summary>
    public class MemberPinServiceSessionTests
    {
        private static async Task ChangeAsync(IdentityTestDatabase database, TimeProvider clock, string change)
        {
            var sut = CreateService(database, change == "set-own" ? MariaId : AnaId, CantinaId, refreshTokens: Tokens(database, clock));
            _ = change switch
            {
                "set-own" => await sut.SetOwnAsync(new SetOwnPinRequest { Pin = "4821", CurrentPassword = MariaPassword }),
                "set" => await sut.SetAsync(MariaId, "4821"),
                _ => await sut.ClearAsync(MariaId)
            };
        }

        // Failure first: a refused change ends nothing
        [Fact]
        [Trait("Rule", "T265")]
        public async Task SetOwnAsync_WrongCurrentPassword_RefusesAndLeavesThePinSessionActive()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var session = await IssuePinAsync(database, clock, MariaId, CantinaId, BatelId, BatelTabletId);
            var sut = CreateService(database, MariaId, CantinaId, refreshTokens: Tokens(database, clock));

            // Act
            var act = () => sut.SetOwnAsync(new SetOwnPinRequest { Pin = "4821", CurrentPassword = "Senha@Errada1" });

            // Assert
            await act.ShouldThrowAsync<BusinessException>();
            (await RowOfAsync(database, session.Token)).RevokedAt.ShouldBeNull("a refused PIN change ends no session");
        }

        [Fact]
        [Trait("Rule", "T266")]
        public async Task SetAsync_RulesRefuse_LeavesThePinSessionActive()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var session = await IssuePinAsync(database, clock, MariaId, CantinaId, BatelId, BatelTabletId);
            var rules = Substitute.For<IMemberDelegationRules>();
            rules.RequireAsync(Arg.Any<Guid?>(), Arg.Any<IReadOnlyCollection<LocationGrant>>())
                .Throws(new BusinessException(ErrorCodes.AccessDenied, "denied"));
            var sut = CreateService(database, AnaId, CantinaId, rules: rules, refreshTokens: Tokens(database, clock));

            // Act
            var act = () => sut.SetAsync(MariaId, "4821");

            // Assert
            await act.ShouldThrowAsync<BusinessException>();
            (await RowOfAsync(database, session.Token)).RevokedAt.ShouldBeNull("a refused PIN change ends no session");
        }

        [Theory]
        [InlineData("set-own")]
        [InlineData("set")]
        [InlineData("clear")]
        [Trait("Rule", "T267")]
        public async Task PinChange_OwnSetManagerSetOrManagerClear_RevokesThePinSessionsButNotThePasswordSession(string change)
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var pinOnBatel = await IssuePinAsync(database, clock, MariaId, CantinaId, BatelId, BatelTabletId);
            var pinOnMercado = await IssuePinAsync(database, clock, MariaId, CantinaId, MercadoId, MercadoTabletId);
            var password = await IssuePasswordAsync(database, clock, MariaId, CantinaId);

            // Act
            await ChangeAsync(database, clock, change);

            // Assert
            var row = await RowOfAsync(database, pinOnBatel.Token);
            row.RevokedAt.ShouldNotBeNull("changing or clearing the PIN ends the member's PIN sessions");
            row.RevocationReason.ShouldBe("pin_changed", "the reason is recorded");
            (await RowOfAsync(database, pinOnMercado.Token)).RevokedAt.ShouldNotBeNull("every tablet's session of the member ends");
            (await RowOfAsync(database, password.Token)).RevokedAt.ShouldBeNull("the member's password session stays");
        }

        [Fact]
        [Trait("Rule", "T268")]
        public async Task SetAsync_PinChangedInCantina_LeavesAnotherMembersAndTheSameMembersTrattoriaPinSessionsActive()
        {
            // Arrange
            using var database = await CreatePinSessionDatabaseAsync();
            var clock = new AdjustableTimeProvider(Start);
            var daviInCantina = await IssuePinAsync(database, clock, DaviId, CantinaId, BatelId, BatelTabletId);
            var mariaInTrattoria = await IssuePinAsync(database, clock, MariaId, TrattoriaId, TrattoriaCentroId, Guid.NewGuid());

            // Act
            await ChangeAsync(database, clock, "set");

            // Assert
            (await RowOfAsync(database, daviInCantina.Token)).RevokedAt.ShouldBeNull("another member's PIN session survives");
            (await RowOfAsync(database, mariaInTrattoria.Token)).RevokedAt.ShouldBeNull("the same member's PIN session in another organization survives");
        }
    }
}
