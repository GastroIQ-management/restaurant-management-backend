using NSubstitute;
using RestaurantManagement.Modules.Identity.Entities.Members;
using RestaurantManagement.Modules.Identity.Entities.Users;
using RestaurantManagement.Modules.Identity.Services.Members;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Utils.Exceptions;
using Shouldly;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// The delegation rules on a pass bound to Batel when the change targets a stored member (Bruno), as member
    /// access changes and PIN management do. Ana is the Owner; Maria is the caller and holds Members and Menus Manage
    /// at both Cantina da Nonna locations.
    /// </summary>
    public class MemberRulesLocationBoundTargetTests
    {
        private static readonly Guid BrunoId = Guid.Parse("55555555-eeee-4eee-8eee-00000000000e");

        private static async Task<IdentityTestDatabase> CreateAsync(bool mariaIsManager)
        {
            var database = await CreateDatabaseAsync("Admin", "Waiter");
            using var context = database.CreateContext();
            context.Users.Add(new User
            {
                Id = BrunoId,
                Email = "bruno@cantinadanonna.com.br",
                PasswordHash = "hash",
                FirstName = "Bruno",
                LastName = "Souza",
                IsVerified = true
            });
            context.Set<OrganizationMember>().Add(TestMembers.Member(BrunoId, CantinaId));
            var now = new DateTime(2026, 10, 20, 18, 30, 0, DateTimeKind.Utc);
            foreach (var locationId in new[] { BatelId, MercadoId })
                foreach (var module in new[] { AccessModule.Members, AccessModule.Menus })
                    if (mariaIsManager)
                        context.Set<MemberLocationLevel>().Add(new MemberLocationLevel
                        {
                            Id = Guid.NewGuid(),
                            OrganizationId = CantinaId,
                            UserId = MariaId,
                            LocationId = locationId,
                            Module = module,
                            Level = AccessLevel.Manage,
                            CreatedAt = now,
                            UpdatedAt = now
                        });
            await context.SaveChangesAsync();
            return database;
        }

        private static MemberDelegationRules BoundRules(IdentityTestDatabase database, Guid callerId)
        {
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.UserId.Returns(callerId);
            currentUser.OrganizationId.Returns(CantinaId);
            currentUser.LocationId.Returns(BatelId);
            return new MemberDelegationRules(database.CreateContext(), Tenant(CantinaId), currentUser, TestLocalizer.Create());
        }

        private static LocationGrant MenusReadAt(Guid locationId)
            => new(locationId, new Dictionary<AccessModule, AccessLevel> { [AccessModule.Menus] = AccessLevel.Read });

        [Fact]
        [Trait("Rule", "T226")]
        public async Task RequireAsync_PassBoundToBatelManagerChangesAStoredMemberAtMercado_Refuses403()
        {
            // Arrange
            using var database = await CreateAsync(mariaIsManager: true);
            var sut = BoundRules(database, MariaId);

            // Act
            var act = () => sut.RequireAsync(BrunoId, new[] { MenusReadAt(MercadoId) });

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.Code.ShouldBe("access.denied", "a bound pass may not change a stored member's access at another location");
        }

        [Fact]
        [Trait("Rule", "T227")]
        public async Task RequireAsync_OwnerWithPassBoundToBatelChangesAStoredMember_Refuses403()
        {
            // Arrange
            using var database = await CreateAsync(mariaIsManager: false);
            var sut = BoundRules(database, AnaId);

            // Act
            var act = () => sut.RequireAsync(BrunoId, new[] { MenusReadAt(BatelId) });

            // Assert
            var exception = await act.ShouldThrowAsync<BusinessException>();
            exception.Code.ShouldBe("access.denied", "a bound pass never counts as the Owner, even when the change targets a stored member");
        }

        [Fact]
        [Trait("Rule", "T228")]
        public async Task RequireAsync_PassBoundToBatelManagerChangesAStoredMemberAtBatel_Passes()
        {
            // Arrange
            using var database = await CreateAsync(mariaIsManager: true);
            var sut = BoundRules(database, MariaId);

            // Act
            var act = () => sut.RequireAsync(BrunoId, new[] { MenusReadAt(BatelId) });

            // Assert
            await Should.NotThrowAsync(act, "a bound manager keeps her Members Manage at the bound location for a stored member too");
        }
    }
}
