using Microsoft.Extensions.Logging;
using NSubstitute;
using RestaurantManagement.Modules.Organization.Services;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Services.AuditLog;
using RestaurantManagement.Shared.Services.PostalCodes;
using RestaurantManagement.Shared.Utils.Exceptions;
using RestaurantManagement.Shared.Data.Tenancy;
using Shouldly;
using Xunit;

namespace RestaurantManagement.Modules.Organization.Tests
{
    /// <summary>
    /// The postal-code lookup of LocationService, with IPostalCodeLookup (the ViaCEP client) substituted.
    /// Any signed-in member with an organization and any access may look up; it reads no organization data.
    /// </summary>
    public class PostalCodeLookupServiceTests
    {
        private static readonly PostalCodeAddressDto RuaXv = new()
        {
            PostalCode = "80010000",
            Street = "Rua XV de Novembro",
            District = "Centro",
            City = "Curitiba",
            State = "PR",
            Country = "BR"
        };

        private static IPostalCodeLookup LookupFinding(PostalCodeAddressDto address)
        {
            var lookup = Substitute.For<IPostalCodeLookup>();
            lookup.FindAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(PostalCodeLookupResult.Found(address));
            return lookup;
        }

        private static LocationService CreateSut(OrganizationTestDatabase database, ITenantContext tenant, IAccessGuard guard, IPostalCodeLookup lookup)
            => new(database.CreateContext(tenant), guard, tenant, TestLocalizer.Create(),
                Substitute.For<IAuditLog>(), Substitute.For<ILogger<LocationService>>(), postalCodeLookup: lookup);

        [Theory]
        [InlineData("Owner")]
        [InlineData("WaiterWithOnlyMenusRead")]
        [InlineData("WaiterWithLocationsRead")]
        [Trait("Rule", "OR95")]
        public async Task GetPostalCodeAsync_OwnerOrMemberWithAnyAccess_ReturnsTheAddress(string member)
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            var organizationId = Guid.NewGuid();
            var batelId = Guid.NewGuid();
            var userId = Guid.NewGuid();
            var grid = member switch
            {
                "Owner" => TestAccess.OwnerGrid,
                "WaiterWithOnlyMenusRead" => TestAccess.Grid((batelId, AccessModule.Menus, AccessLevel.Read)),
                _ => TestAccess.Grid((batelId, AccessModule.Locations, AccessLevel.Read))
            };
            var sut = CreateSut(database, TestTenant.Of(organizationId), TestAccess.Guard(userId, organizationId, grid, batelId), LookupFinding(RuaXv));

            // Act
            var response = await sut.GetPostalCodeAsync("BR", "80010-000");

            // Assert
            response.City.ShouldBe("Curitiba", "the Owner and any member with access to something may look up; no organization data is read, so there is no cross-tenant case");
        }

        [Fact]
        [Trait("Rule", "OR100")]
        public async Task GetPostalCodeAsync_CountryAndCodeAsSent_AreHandedToTheLookupUnchanged()
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            var organizationId = Guid.NewGuid();
            var lookup = LookupFinding(RuaXv);
            var sut = CreateSut(database, TestTenant.Of(organizationId), TestAccess.OwnerGuard(Guid.NewGuid(), organizationId), lookup);

            // Act
            await sut.GetPostalCodeAsync("br", "80010000");

            // Assert
            await lookup.Received(1).FindAsync("br", "80010000", Arg.Any<CancellationToken>());
        }
    }
}
