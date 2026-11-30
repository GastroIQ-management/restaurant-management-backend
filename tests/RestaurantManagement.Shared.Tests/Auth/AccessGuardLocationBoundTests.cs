using Microsoft.Extensions.Localization;
using NSubstitute;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Services.Identity;
using RestaurantManagement.Shared.Services.Organization;
using RestaurantManagement.Shared.Utils.Exceptions;
using Shouldly;

namespace RestaurantManagement.Shared.Tests.Auth;

/// <summary>
/// A pass limited to one location (a tablet session) narrows the access guard to that location.
/// Cantina da Nonna has Batel and Mercado Municipal; the waiter holds Menus Manage at both, but
/// the pass is bound to Batel.
/// </summary>
public class AccessGuardLocationBoundTests
{
    private static readonly Guid MariaId = Guid.Parse("11111111-aaaa-4aaa-8aaa-00000000000a");
    private static readonly Guid CantinaId = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");
    private static readonly Guid BatelId = Guid.Parse("44444444-dddd-4ddd-8ddd-000000000001");
    private static readonly Guid MercadoId = Guid.Parse("44444444-dddd-4ddd-8ddd-000000000002");

    private static IAccessGuard CreateGuard(AccessGridDto grid, Guid boundLocation, params Guid[] nonClosedLocations)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.UserId.Returns(MariaId);
        currentUser.OrganizationId.Returns(CantinaId);
        currentUser.LocationId.Returns(boundLocation);
        var memberAccess = Substitute.For<IMemberAccessLookup>();
        memberAccess.GetAccessGridAsync(MariaId, CantinaId).Returns(grid);
        var organizations = Substitute.For<IOrganizationLookup>();
        organizations.GetNonClosedLocationIdsAsync(CantinaId).Returns(nonClosedLocations.ToList());
        var localizer = Substitute.For<IStringLocalizer<SharedResource>>();
        localizer[Arg.Any<string>()].Returns(call => new LocalizedString(call.Arg<string>(), call.Arg<string>()));
        return new AccessGuard(currentUser, memberAccess, organizations, localizer);
    }

    private static AccessGridDto MenusAtBothLocations => new()
    {
        Cells = new[]
        {
            new AccessCellDto { LocationId = BatelId, Module = AccessModule.Menus, Level = AccessLevel.Manage },
            new AccessCellDto { LocationId = MercadoId, Module = AccessModule.Menus, Level = AccessLevel.Manage }
        }
    };

    private static readonly Dictionary<string, Func<IAccessGuard, Task>> OtherLocationChecks = new()
    {
        ["a level at the other location"] = guard => guard.RequireAtLocationAsync(AccessModule.Menus, AccessLevel.Read, MercadoId),
        ["a level at a set holding the other location"] = guard => guard.RequireAtLocationsAsync(AccessModule.Menus, AccessLevel.Read, new[] { BatelId, MercadoId }),
        ["a level at every non-closed location"] = guard => guard.RequireAtEveryLocationAsync(AccessModule.Menus, AccessLevel.Read)
    };

    public static TheoryData<string> OtherLocationCheckNames => new(OtherLocationChecks.Keys);

    [Fact]
    [Trait("Rule", "SH161")]
    public async Task RequireAtLocationAsync_PassBoundToBatelAsksBatel_Passes()
    {
        // Arrange
        var guard = CreateGuard(MenusAtBothLocations, BatelId, BatelId, MercadoId);

        // Act
        var act = () => guard.RequireAtLocationAsync(AccessModule.Menus, AccessLevel.Manage, BatelId);

        // Assert
        await Should.NotThrowAsync(act, "a pass bound to Batel keeps the member's levels at Batel");
    }

    [Theory]
    [MemberData(nameof(OtherLocationCheckNames))]
    [Trait("Rule", "SH162")]
    public async Task Require_PassBoundToBatelAsksBeyondBatel_IsRefused(string check)
    {
        // Arrange
        var guard = CreateGuard(MenusAtBothLocations, BatelId, BatelId, MercadoId);

        // Act
        var act = () => OtherLocationChecks[check](guard);

        // Assert
        var exception = await act.ShouldThrowAsync<BusinessException>();
        exception.StatusCode.ShouldBe(403, "levels held at another location do not count on a pass bound to Batel");
        exception.Code.ShouldBe("access.denied", "the refusal carries the access denied code");
    }

    [Fact]
    [Trait("Rule", "SH163")]
    public async Task Require_PassBoundToBatelWhenBatelIsTheOnlyLocationInvolved_Passes()
    {
        // Arrange
        var guard = CreateGuard(MenusAtBothLocations, BatelId, BatelId);

        // Act
        var set = () => guard.RequireAtLocationsAsync(AccessModule.Menus, AccessLevel.Read, new[] { BatelId });
        var every = () => guard.RequireAtEveryLocationAsync(AccessModule.Menus, AccessLevel.Read);

        // Assert
        await Should.NotThrowAsync(set, "a set holding only the bound location is a question about that location");
        await Should.NotThrowAsync(every, "when Batel is the only non-closed location, 'every location' is Batel");
    }

    [Fact]
    [Trait("Rule", "SH164")]
    public async Task RequireOwnerAsync_OwnerWithPassBoundToBatel_IsRefused()
    {
        // Arrange
        var guard = CreateGuard(new AccessGridDto { IsOwner = true }, BatelId, BatelId, MercadoId);

        // Act
        var ownerOnly = () => guard.RequireOwnerAsync();
        var atBatel = () => guard.RequireAtLocationAsync(AccessModule.Menus, AccessLevel.Read, BatelId);

        // Assert
        var exception = await ownerOnly.ShouldThrowAsync<BusinessException>();
        exception.StatusCode.ShouldBe(403, "a location-bound pass never counts as the Owner, so Owner-only actions stay on password sessions");
        (await atBatel.ShouldThrowAsync<BusinessException>()).StatusCode
            .ShouldBe(403, "the Owner flag does not count on a bound pass, and the Owner holds no stored cell");
    }

    [Fact]
    [Trait("Rule", "SH165")]
    public async Task RequireAnyAccessAsync_PassBoundToBatelAndCellsOnlyAtMercado_IsRefused()
    {
        // Arrange
        var grid = new AccessGridDto
        {
            Cells = new[] { new AccessCellDto { LocationId = MercadoId, Module = AccessModule.Menus, Level = AccessLevel.Read } }
        };
        var guard = CreateGuard(grid, BatelId, BatelId, MercadoId);

        // Act
        var act = () => guard.RequireAnyAccessAsync();

        // Assert
        var exception = await act.ShouldThrowAsync<BusinessException>();
        exception.StatusCode.ShouldBe(403, "a bound pass has no access when the member holds nothing at the bound location");
    }
}
