using NSubstitute;
using RestaurantManagement.Modules.Identity.Models.Pins;
using RestaurantManagement.Shared.Services.AuditLog;
using Shouldly;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;
using static RestaurantManagement.Modules.Identity.Tests.MemberPinTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// A member sets their own tablet PIN (plan 2026-11-26-member-pin, T1), against SQLite. The HTTP answers
    /// (401, 403, 400) are proven in <c>MemberPinEndpointTests</c>.
    /// </summary>
    public class MemberPinOwnServiceTests
    {
        private static SetOwnPinRequest Request(string pin) => new() { Pin = pin, CurrentPassword = MariaPassword };

        [Fact]
        [Trait("Rule", "T195")]
        public async Task SetOwnAsync_ValidPin_StoresAKeyedFingerprintSaltedByTheMembershipAndNeverThePin()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            var sut = CreateService(database, MariaId, CantinaId);
            var before = DateTime.UtcNow.AddMinutes(-1);

            // Act
            var response = await sut.SetOwnAsync(Request("4821"));

            // Assert
            var member = StoredMember(database, MariaId, CantinaId);
            response.UserId.ShouldBe(MariaId);
            response.HasPin.ShouldBeTrue("the answer says the member now has a PIN");
            member.PinHash.ShouldNotBeNullOrEmpty("a fingerprint is stored");
            member.PinHash.ShouldNotBe("4821", "the readable PIN is never stored");
            TestVerificationCodeHasher.Create().IsMatch(member.Id, "4821", member.PinHash!)
                .ShouldBeTrue("the fingerprint is the keyed hash of the PIN, salted by the membership");
            member.PinSetAt.ShouldNotBeNull("the time the PIN was set is stored");
            member.PinSetAt!.Value.ShouldBeGreaterThan(before, "the time is the time of the change");
            response.PinSetAt.ShouldBe(member.PinSetAt, "the answer shows the stored time");
        }

        [Fact]
        [Trait("Rule", "T196")]
        public async Task SetOwnAsync_SamePinInTwoOrganizations_StoresADifferentFingerprintForEachMembership()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            var inCantina = CreateService(database, MariaId, CantinaId);
            var inTrattoria = CreateService(database, MariaId, TrattoriaId);

            // Act
            await inCantina.SetOwnAsync(Request("4821"));
            await inTrattoria.SetOwnAsync(Request("4821"));

            // Assert
            var cantina = StoredMember(database, MariaId, CantinaId);
            var trattoria = StoredMember(database, MariaId, TrattoriaId);
            cantina.PinHash.ShouldNotBeNullOrEmpty("the Cantina membership holds a PIN");
            trattoria.PinHash.ShouldNotBeNullOrEmpty("the Trattoria membership holds a PIN");
            cantina.PinHash.ShouldNotBe(trattoria.PinHash, "a PIN belongs to one membership: the same digits give two different fingerprints");
        }

        [Fact]
        [Trait("Rule", "T204")]
        public async Task SetOwnAsync_ValidPin_RecordsOneAuditEntryNamingTheMemberAndNeverThePin()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            var auditLog = Substitute.For<IAuditLog>();
            var sut = CreateService(database, MariaId, CantinaId, auditLog);

            // Act
            await sut.SetOwnAsync(Request("4821"));

            // Assert
            var calls = auditLog.ReceivedCalls().ToList();
            var entry = (AuditEntryDto)calls.ShouldHaveSingleItem("one PIN change writes exactly one audit entry").GetArguments()[0]!;
            entry.Action.ShouldBe("member.pin_changed", "the entry is a PIN change");
            entry.EntityType.ShouldBe("Member", "the entry names a member");
            entry.EntityId.ShouldBe(MariaId, "the entry names the member whose PIN changed");
            $"{entry.Before}{entry.After}{entry.Reason}".ShouldNotContain("4821", customMessage: "the readable PIN is never written to the audit log");
        }
    }
}
