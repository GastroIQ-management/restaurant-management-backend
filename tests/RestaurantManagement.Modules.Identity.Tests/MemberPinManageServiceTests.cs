using NSubstitute;
using NSubstitute.ExceptionExtensions;
using RestaurantManagement.Modules.Identity.Services.Members;
using RestaurantManagement.Shared.Services.AuditLog;
using RestaurantManagement.Shared.Utils.Exceptions;
using Shouldly;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;
using static RestaurantManagement.Modules.Identity.Tests.MemberPinTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// A manager sets a staff member's PIN (plan 2026-11-26-member-pin, T2), against SQLite with the delegation
    /// rules replaced. Who is refused, with the real rules, is proven in <c>MemberPinManageEndpointTests</c>.
    /// Ana is the caller; Maria works at Batel and Mercado Municipal.
    /// </summary>
    public class MemberPinManageServiceTests
    {
        [Fact]
        [Trait("Rule", "T206")]
        public async Task SetAsync_MemberWorksAtTwoLocations_AsksTheRulesAboutBothAndStoresTheFingerprint()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            var rules = Substitute.For<IMemberDelegationRules>();
            var sut = CreateService(database, AnaId, CantinaId, rules: rules);

            // Act
            var response = await sut.SetAsync(MariaId, "4821");

            // Assert
            await rules.Received(1).RequireAsync(MariaId,
                Arg.Is<IReadOnlyCollection<LocationGrant>>(grants =>
                    grants.Count == 2 && grants.Any(g => g.LocationId == BatelId) && grants.Any(g => g.LocationId == MercadoId)));
            var member = StoredMember(database, MariaId, CantinaId);
            response.HasPin.ShouldBeTrue("the answer says the member now has a PIN");
            TestVerificationCodeHasher.Create().IsMatch(member.Id, "4821", member.PinHash ?? string.Empty)
                .ShouldBeTrue("the manager's PIN is stored as the same keyed fingerprint as a self-set one");
        }

        [Fact]
        [Trait("Rule", "T207")]
        public async Task SetAsync_RulesRefuse_StoresNothingAndWritesNoAuditEntry()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            var rules = Substitute.For<IMemberDelegationRules>();
            rules.RequireAsync(Arg.Any<Guid?>(), Arg.Any<IReadOnlyCollection<LocationGrant>>())
                .Throws(new BusinessException(ErrorCodes.AccessDenied, "denied"));
            var auditLog = Substitute.For<IAuditLog>();
            var sut = CreateService(database, AnaId, CantinaId, auditLog, rules);

            // Act
            var act = () => sut.SetAsync(MariaId, "4821");

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.StatusCode.ShouldBe(403, "the refusal of the delegation rules is passed on");
            StoredMember(database, MariaId, CantinaId).PinHash.ShouldBeNull("a refused change stores no PIN");
            auditLog.ReceivedCalls().ShouldBeEmpty("a refused change writes no audit entry");
        }
    }
}
