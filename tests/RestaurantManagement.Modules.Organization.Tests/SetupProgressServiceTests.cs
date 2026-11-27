using NSubstitute;
using RestaurantManagement.Modules.Organization.Entities;
using RestaurantManagement.Modules.Organization.Services.Organizations;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Data.Tenancy;
using RestaurantManagement.Shared.Services.Setup;
using RestaurantManagement.Shared.Utils.Exceptions;
using Shouldly;
using Xunit;

namespace RestaurantManagement.Modules.Organization.Tests
{
    /// <summary>
    /// The Owner of Cantina da Nonna reads the setup checklist: the onboarding completion time and one step per
    /// registered source. Ana is the Owner; Joao is an Admin with Locations Manage at every location (Batel is the
    /// only one). Maple Leaf Bistro is another organization of Ana's.
    /// </summary>
    public class SetupProgressServiceTests
    {
        private static readonly Guid AnaId = Guid.Parse("11111111-aaaa-4aaa-8aaa-00000000000a");
        private static readonly Guid CantinaId = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");
        private static readonly Guid MapleId = Guid.Parse("b2b2b2b2-0000-4000-8000-000000000002");
        private static readonly Guid BatelId = Guid.Parse("44444444-dddd-4ddd-8ddd-000000000001");
        private static readonly DateTime CantinaCompletion = new(2026, 11, 20, 9, 15, 0, DateTimeKind.Utc);
        private static readonly DateTime MapleCompletion = new(2026, 11, 22, 18, 0, 0, DateTimeKind.Utc);

        private static async Task SeedAsync(OrganizationTestDatabase database)
        {
            using var context = database.CreateContext();
            context.Organizations.Add(NewOrganization(CantinaId, "Cantina da Nonna", Currency.BRL, CantinaCompletion));
            context.Organizations.Add(NewOrganization(MapleId, "Maple Leaf Bistro", Currency.CAD, MapleCompletion));
            await context.SaveChangesAsync();
        }

        private static Entities.Organization NewOrganization(Guid id, string name, Currency currency, DateTime? completedAt) => new()
        {
            Id = id,
            Name = name,
            Currency = currency,
            OnboardingCompletedAt = completedAt,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        private static ISetupStepSource Source(string key, int order, bool done)
        {
            var source = Substitute.For<ISetupStepSource>();
            source.Key.Returns(key);
            source.Order.Returns(order);
            source.IsDoneAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(done);
            return source;
        }

        private static SetupProgressService CreateSut(
            OrganizationTestDatabase database, ITenantContext tenant, string role, params ISetupStepSource[] sources)
        {
            var grid = role == "Owner"
                ? TestAccess.OwnerGrid
                : TestAccess.Grid((BatelId, AccessModule.Locations, AccessLevel.Manage));
            return new SetupProgressService(database.CreateContext(tenant), TestAccess.Guard(AnaId, CantinaId, grid, BatelId), tenant,
                sources, TestLocalizer.Create());
        }

        // Scenario 1
        [Theory]
        [InlineData("Admin", true)]
        [InlineData("Owner", false)]
        [Trait("Rule", "OR108")]
        public async Task GetSetupProgressAsync_NotTheOwnerOrNoOrganizationInToken_IsRefusedAndAsksNoSource(string role, bool tokenHasOrganization)
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            await SeedAsync(database);
            var menu = Source("menu", 1, true);
            var sut = CreateSut(database, TestTenant.Of(tokenHasOrganization ? CantinaId : null), role, menu);

            // Act
            var read = () => sut.GetSetupProgressAsync(CancellationToken.None);

            // Assert
            (await Should.ThrowAsync<BusinessException>(read)).StatusCode.ShouldBe(403, "only the Owner of the token organization reads the setup progress");
            await menu.DidNotReceiveWithAnyArgs().IsDoneAsync(default, default);
        }

        // Scenario 2
        [Fact]
        [Trait("Rule", "OR109")]
        public async Task GetSetupProgressAsync_SourcesRegisteredOutOfOrder_ReturnsOneStepPerSourceSortedByOrder()
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            await SeedAsync(database);
            var sut = CreateSut(database, TestTenant.Of(CantinaId), "Owner",
                Source("paymentMethods", 3, false), Source("menu", 1, true), Source("tables", 2, false));

            // Act
            var response = await sut.GetSetupProgressAsync(CancellationToken.None);

            // Assert
            response.Steps.Select(s => s.Key).ShouldBe(new[] { "menu", "tables", "paymentMethods" }, "steps follow each source's order, not the order they were registered");
            response.Steps.Select(s => s.Done).ShouldBe(new[] { true, false, false }, "each step carries what its own source answered");
        }

        // Scenario 3
        [Fact]
        [Trait("Rule", "OR109")]
        public async Task GetSetupProgressAsync_NoSourceRegistered_ReturnsEmptyStepsAndTheCompletionTime()
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            await SeedAsync(database);
            var sut = CreateSut(database, TestTenant.Of(CantinaId), "Owner");

            // Act
            var response = await sut.GetSetupProgressAsync(CancellationToken.None);

            // Assert
            response.Steps.ShouldBeEmpty("a module that reports no step adds nothing to the checklist");
            response.OnboardingCompletedAt.ShouldBe(CantinaCompletion, "the answer carries the organization's completion time");
        }

        // Scenario 4
        [Fact]
        [Trait("Rule", "OR110")]
        public async Task GetSetupProgressAsync_OwnerOfTwoOrganizations_AsksSourcesAboutAndReturnsTheTokenOrganizationOnly()
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            await SeedAsync(database);
            var menu = Source("menu", 1, true);
            var sut = CreateSut(database, TestTenant.Of(CantinaId), "Owner", menu);

            // Act
            var response = await sut.GetSetupProgressAsync(CancellationToken.None);

            // Assert
            response.OnboardingCompletedAt.ShouldBe(CantinaCompletion, "the completion time is the token organization's, never the other one's");
            await menu.Received(1).IsDoneAsync(CantinaId, Arg.Any<CancellationToken>());
            await menu.DidNotReceive().IsDoneAsync(MapleId, Arg.Any<CancellationToken>());
        }

        // Scenario 5
        [Fact]
        [Trait("Rule", "OR111")]
        public async Task GetSetupProgressAsync_OnboardingNotCompleted_ReturnsNullCompletionTime()
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            using (var context = database.CreateContext())
            {
                context.Organizations.Add(NewOrganization(CantinaId, "Cantina da Nonna", Currency.BRL, null));
                await context.SaveChangesAsync();
            }
            var sut = CreateSut(database, TestTenant.Of(CantinaId), "Owner");

            // Act
            var response = await sut.GetSetupProgressAsync(CancellationToken.None);

            // Assert
            response.OnboardingCompletedAt.ShouldBeNull("an organization that has not finished onboarding shows no completion time");
        }

        // Scenario 17
        [Fact]
        [Trait("Rule", "OR108")]
        public async Task GetSetupProgressAsync_TokenOrganizationHasNoRow_ThrowsNotFoundAndAsksNoSource()
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            var menu = Source("menu", 1, true);
            var sut = CreateSut(database, TestTenant.Of(CantinaId), "Owner", menu);

            // Act
            var read = () => sut.GetSetupProgressAsync(CancellationToken.None);

            // Assert
            (await Should.ThrowAsync<BusinessException>(read)).StatusCode.ShouldBe(404, "an organization that does not exist has no setup progress");
            await menu.DidNotReceiveWithAnyArgs().IsDoneAsync(default, default);
        }
    }
}
