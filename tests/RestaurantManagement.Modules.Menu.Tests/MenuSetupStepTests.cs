using RestaurantManagement.Modules.Menu.Services;
using Shouldly;
using Xunit;

namespace RestaurantManagement.Modules.Menu.Tests
{
    /// <summary>
    /// The "menu" setup step is done once the organization has at least one menu. Cantina da Nonna and
    /// Maple Leaf Bistro are two organizations; the step answers through the menu tenant filters.
    /// </summary>
    public class MenuSetupStepTests
    {
        private static readonly Guid CantinaId = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");
        private static readonly Guid MapleId = Guid.Parse("b2b2b2b2-0000-4000-8000-000000000002");

        private static async Task SeedMenuAsync(MenuTestDatabase database, Guid organizationId, string name)
        {
            using var context = database.CreateContext();
            context.Menus.Add(new Entities.Menu
            {
                Id = Guid.NewGuid(),
                OrganizationId = organizationId,
                Name = name,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            await context.SaveChangesAsync();
        }

        private static MenuSetupStep CreateSut(MenuTestDatabase database, Guid organizationId)
            => new(database.CreateContext(TestTenant.Of(organizationId)));

        // Scenario 6
        [Fact]
        [Trait("Rule", "M95")]
        public async Task IsDoneAsync_OrganizationHasNoMenu_ReturnsFalse()
        {
            // Arrange
            using var database = new MenuTestDatabase();
            var sut = CreateSut(database, CantinaId);

            // Act
            var done = await sut.IsDoneAsync(CantinaId, CancellationToken.None);

            // Assert
            done.ShouldBeFalse("with no menu the step is not done");
        }

        // Scenario 7
        [Fact]
        [Trait("Rule", "M95")]
        public async Task IsDoneAsync_OrganizationHasOneMenu_ReturnsTrue()
        {
            // Arrange
            using var database = new MenuTestDatabase();
            await SeedMenuAsync(database, CantinaId, "Cardapio Principal");
            var sut = CreateSut(database, CantinaId);

            // Act
            var done = await sut.IsDoneAsync(CantinaId, CancellationToken.None);

            // Assert
            done.ShouldBeTrue("one menu is enough to finish the step");
        }

        // Scenario 8
        [Fact]
        [Trait("Rule", "M96")]
        public async Task IsDoneAsync_OnlyAnotherOrganizationHasAMenu_ReturnsFalse()
        {
            // Arrange
            using var database = new MenuTestDatabase();
            await SeedMenuAsync(database, MapleId, "Lunch Menu");
            var sut = CreateSut(database, CantinaId);

            // Act
            var done = await sut.IsDoneAsync(CantinaId, CancellationToken.None);

            // Assert
            done.ShouldBeFalse("another organization's menu never makes this organization's step done");
        }

        // Scenario 9
        [Fact]
        [Trait("Rule", "M95")]
        public void KeyAndOrder_MenuStep_AreMenuAndFirst()
        {
            // Arrange
            using var database = new MenuTestDatabase();
            var sut = CreateSut(database, CantinaId);

            // Act
            var (key, order) = (sut.Key, sut.Order);

            // Assert
            key.ShouldBe("menu", "the client recognises the step by this key");
            order.ShouldBe(1, "the menu step is the first of the checklist");
        }
    }
}
