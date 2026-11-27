using Microsoft.Extensions.Logging;
using NSubstitute;
using RestaurantManagement.Modules.Identity.Entities.Members;
using RestaurantManagement.Modules.Identity.Services.Members;
using RestaurantManagement.Modules.Identity.Services.Pins;
using RestaurantManagement.Modules.Identity.Services.Roles;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Services.AuditLog;
using RestaurantManagement.Shared.Services.Organization;
using RestaurantManagement.Shared.Utils.Exceptions;
using Shouldly;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Identity's own access rules on a pass bound to one location (a tablet session), at Cantina da Nonna
    /// (Batel and Mercado Municipal). Ana is the Owner; Maria is the caller and holds the stored levels each test
    /// gives her at both locations. The pass is bound to Batel.
    /// </summary>
    public class MemberRulesLocationBoundTests
    {
        private static readonly string[] AllRoles = { "Admin", "Manager", "Cashier", "Waiter", "Kitchen" };

        private static async Task HoldAtBothLocationsAsync(IdentityTestDatabase database, Guid userId, params (AccessModule Module, AccessLevel Level)[] levels)
        {
            using var context = database.CreateContext();
            var now = new DateTime(2026, 10, 20, 18, 30, 0, DateTimeKind.Utc);
            foreach (var locationId in new[] { BatelId, MercadoId })
                foreach (var (module, level) in levels)
                    context.Set<MemberLocationLevel>().Add(new MemberLocationLevel
                    {
                        Id = Guid.NewGuid(),
                        OrganizationId = CantinaId,
                        UserId = userId,
                        LocationId = locationId,
                        Module = module,
                        Level = level,
                        CreatedAt = now,
                        UpdatedAt = now
                    });
            await context.SaveChangesAsync();
        }

        private static ICurrentUser BoundToBatel(Guid callerId)
        {
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.UserId.Returns(callerId);
            currentUser.OrganizationId.Returns(CantinaId);
            currentUser.LocationId.Returns(BatelId);
            return currentUser;
        }

        private static MemberDelegationRules DelegationRules(IdentityTestDatabase database, Guid callerId)
            => new(database.CreateContext(), Tenant(CantinaId), BoundToBatel(callerId), TestLocalizer.Create());

        private static RoleManagementRules RoleRules(IdentityTestDatabase database, Guid callerId, params Guid[] nonClosedLocations)
        {
            var lookup = Substitute.For<IOrganizationLookup>();
            lookup.GetNonClosedLocationIdsAsync(CantinaId).Returns(nonClosedLocations.ToList());
            return new RoleManagementRules(database.CreateContext(), Tenant(CantinaId), BoundToBatel(callerId), lookup, TestLocalizer.Create());
        }

        private static LocationGrant MenusReadAt(Guid locationId)
            => new(locationId, new Dictionary<AccessModule, AccessLevel> { [AccessModule.Menus] = AccessLevel.Read });

        private static readonly IReadOnlyDictionary<AccessModule, AccessLevel> NoLevels = new Dictionary<AccessModule, AccessLevel>();

        private static readonly IReadOnlyDictionary<AccessModule, AccessLevel> MenusRead =
            new Dictionary<AccessModule, AccessLevel> { [AccessModule.Menus] = AccessLevel.Read };

        [Fact]
        [Trait("Rule", "T219")]
        public async Task RequireAsync_PassBoundToBatelManagerGrantsAtBatel_Passes()
        {
            // Arrange
            using var database = await CreateDatabaseAsync(AllRoles);
            await HoldAtBothLocationsAsync(database, MariaId, (AccessModule.Members, AccessLevel.Manage), (AccessModule.Menus, AccessLevel.Manage));
            var sut = DelegationRules(database, MariaId);

            // Act
            var act = () => sut.RequireAsync(null, new[] { MenusReadAt(BatelId) });

            // Assert
            await Should.NotThrowAsync(act, "a bound pass keeps the caller's Members Manage at the bound location");
        }

        [Fact]
        [Trait("Rule", "T220")]
        public async Task RequireAsync_PassBoundToBatelManagerGrantsAtMercado_Refuses403()
        {
            // Arrange
            using var database = await CreateDatabaseAsync(AllRoles);
            await HoldAtBothLocationsAsync(database, MariaId, (AccessModule.Members, AccessLevel.Manage), (AccessModule.Menus, AccessLevel.Manage));
            var sut = DelegationRules(database, MariaId);

            // Act
            var act = () => sut.RequireAsync(null, new[] { MenusReadAt(MercadoId) });

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.Code.ShouldBe("access.denied", "levels held at another location do not count on a bound pass, so a grant there is refused");
        }

        [Fact]
        [Trait("Rule", "T221")]
        public async Task RequireAsync_OwnerWithPassBoundToBatelGrantsAtBatel_Refuses403()
        {
            // Arrange
            using var database = await CreateDatabaseAsync(AllRoles);
            var sut = DelegationRules(database, AnaId);

            // Act
            var act = () => sut.RequireAsync(null, new[] { MenusReadAt(BatelId) });

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.Code.ShouldBe("access.denied", "a bound pass never counts as the Owner, and the Owner holds no stored cell");
        }

        [Fact]
        [Trait("Rule", "T222")]
        public async Task RequireAsync_PassBoundToBatelManagerProposesRoleLevelsWhileMercadoIsOpen_Refuses403()
        {
            // Arrange
            using var database = await CreateDatabaseAsync(AllRoles);
            await HoldAtBothLocationsAsync(database, MariaId, (AccessModule.Members, AccessLevel.Manage), (AccessModule.Menus, AccessLevel.Manage));
            var sut = RoleRules(database, MariaId, BatelId, MercadoId);

            // Act
            var act = () => sut.RequireAsync(NoLevels, MenusRead);

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.Code.ShouldBe("access.denied", "a role covers the whole organization, so a pass bound to one of two locations may not edit it");
        }

        [Fact]
        [Trait("Rule", "T223")]
        public async Task RequireAsync_PassBoundToBatelManagerProposesRoleLevelsAndBatelIsTheOnlyLocation_Passes()
        {
            // Arrange
            using var database = await CreateDatabaseAsync(AllRoles);
            await HoldAtBothLocationsAsync(database, MariaId, (AccessModule.Members, AccessLevel.Manage), (AccessModule.Menus, AccessLevel.Manage));
            var sut = RoleRules(database, MariaId, BatelId);

            // Act
            var act = () => sut.RequireAsync(NoLevels, MenusRead);

            // Assert
            await Should.NotThrowAsync(act, "when Batel is the only non-closed location the bound pass covers the whole organization");
        }

        [Fact]
        [Trait("Rule", "T224")]
        public async Task RequireAsync_OwnerWithPassBoundToBatelProposesRoleLevels_Refuses403()
        {
            // Arrange
            using var database = await CreateDatabaseAsync(AllRoles);
            var sut = RoleRules(database, AnaId, BatelId);

            // Act
            var act = () => sut.RequireAsync(NoLevels, MenusRead);

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.Code.ShouldBe("access.denied", "a bound pass never counts as the Owner, so role edits need a password session");
        }

        [Fact]
        [Trait("Rule", "T225")]
        public async Task SetAsync_OwnerWithPassBoundToBatelSetsThePinOfAMemberWhoWorksNowhere_Refuses403()
        {
            // Arrange
            using var database = await CreateDatabaseAsync("Admin", "Waiter");
            var currentUser = BoundToBatel(AnaId);
            var sut = new MemberPinService(database.CreateContext(), Tenant(CantinaId), currentUser, TestPasswordHasher.Create(),
                TestVerificationCodeHasher.Create(), Substitute.For<IMemberDelegationRules>(), Substitute.For<IAuditLog>(),
                TestLocalizer.Create(), Substitute.For<IRefreshTokenService>(), Substitute.For<ILogger<MemberPinService>>());

            // Act
            var act = () => sut.SetAsync(MariaId, "4821");

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.Code.ShouldBe("access.denied", "a bound pass never counts as the Owner, and only the Owner may manage the PIN of a member who works at no location");
        }
    }
}
