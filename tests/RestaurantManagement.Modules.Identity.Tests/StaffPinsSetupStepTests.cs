using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Identity.Entities.Members;
using RestaurantManagement.Modules.Identity.Services.Pins;
using Shouldly;
using Xunit;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// The "staffPins" setup step is done when the organization has staff (members who are not the Owner) and
    /// every one of them has a PIN. Ana owns Cantina da Nonna, Maria and Rita are staff there, Paolo is staff
    /// at Trattoria do Sol. Identity has no query filter, so the step names the organization itself.
    /// </summary>
    public class StaffPinsSetupStepTests
    {
        private const string PinHash = "4f2a9c7e1b3d5f60718293a4b5c6d7e8f90123456789abcdef0123456789abcd";

        // Cantina: Ana (Owner) and Maria; Rita is added as a second member of Cantina by the tests that need her.
        private static async Task<IdentityTestDatabase> CreateDatabaseAsync() => await MemberAccessTestSupport.CreateDatabaseAsync();

        private static async Task SetPinAsync(IdentityTestDatabase database, Guid userId, Guid organizationId)
        {
            using var context = database.CreateContext();
            var member = await context.Set<OrganizationMember>().SingleAsync(m => m.UserId == userId && m.OrganizationId == organizationId);
            member.PinHash = PinHash;
            await context.SaveChangesAsync();
        }

        private static async Task AddMemberAsync(IdentityTestDatabase database, Guid userId, Guid organizationId)
        {
            using var context = database.CreateContext();
            context.Set<OrganizationMember>().Add(TestMembers.Member(userId, organizationId));
            await context.SaveChangesAsync();
        }

        private static async Task RemoveMemberAsync(IdentityTestDatabase database, Guid userId, Guid organizationId)
        {
            using var context = database.CreateContext();
            context.Set<OrganizationMember>().RemoveRange(context.Set<OrganizationMember>().Where(m => m.UserId == userId && m.OrganizationId == organizationId));
            await context.SaveChangesAsync();
        }

        private static StaffPinsSetupStep CreateSut(IdentityTestDatabase database) => new(database.CreateContext());

        [Fact]
        [Trait("Rule", "T299")]
        public async Task IsDoneAsync_OnlyTheOwnerHasAMembership_ReturnsFalse()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            await RemoveMemberAsync(database, MariaId, CantinaId);
            await SetPinAsync(database, AnaId, CantinaId);
            var sut = CreateSut(database);

            // Act
            var done = await sut.IsDoneAsync(CantinaId, CancellationToken.None);

            // Assert
            done.ShouldBeFalse("with no staff yet the step stays open, whatever the Owner's PIN");
        }

        [Fact]
        [Trait("Rule", "T299")]
        public async Task IsDoneAsync_OneStaffMemberHasNoPin_ReturnsFalse()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            await AddMemberAsync(database, RitaId, CantinaId);
            await SetPinAsync(database, MariaId, CantinaId);
            var sut = CreateSut(database);

            // Act
            var done = await sut.IsDoneAsync(CantinaId, CancellationToken.None);

            // Assert
            done.ShouldBeFalse("one staff member without a PIN keeps the step open");
        }

        [Fact]
        [Trait("Rule", "T299")]
        public async Task IsDoneAsync_EveryStaffMemberHasAPinAndTheOwnerHasNone_ReturnsTrue()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            await AddMemberAsync(database, RitaId, CantinaId);
            await SetPinAsync(database, MariaId, CantinaId);
            await SetPinAsync(database, RitaId, CantinaId);
            var sut = CreateSut(database);

            // Act
            var done = await sut.IsDoneAsync(CantinaId, CancellationToken.None);

            // Assert
            done.ShouldBeTrue("the Owner needs no PIN: all staff with a PIN finishes the step");
        }

        [Fact]
        [Trait("Rule", "T300")]
        public async Task IsDoneAsync_StaffMemberHasAPinOnlyInAnotherOrganization_ReturnsFalse()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            await AddMemberAsync(database, MariaId, TrattoriaId);
            await SetPinAsync(database, MariaId, TrattoriaId);
            var sut = CreateSut(database);

            // Act
            var done = await sut.IsDoneAsync(CantinaId, CancellationToken.None);

            // Assert
            done.ShouldBeFalse("a PIN set in another organization never counts for this one");
        }

        [Fact]
        [Trait("Rule", "T300")]
        public async Task IsDoneAsync_StaffOfAnotherOrganizationHaveNoPins_DoNotBlockTheStep()
        {
            // Arrange
            using var database = await CreateDatabaseAsync();
            await SetPinAsync(database, MariaId, CantinaId);
            var sut = CreateSut(database);

            // Act
            var done = await sut.IsDoneAsync(CantinaId, CancellationToken.None);

            // Assert
            done.ShouldBeTrue("Paolo, staff at Trattoria do Sol with no PIN, never blocks Cantina da Nonna");
        }

        [Fact]
        [Trait("Rule", "T299")]
        public void KeyAndOrder_StaffPinsStep_AreStaffPinsAndFourth()
        {
            // Arrange
            using var database = new IdentityTestDatabase();
            var sut = CreateSut(database);

            // Act
            var (key, order) = (sut.Key, sut.Order);

            // Assert
            key.ShouldBe("staffPins", "the client recognises the step by this key");
            order.ShouldBe(4, "the staff PINs step keeps position 4, so the tables step slots in before it later");
        }
    }
}
