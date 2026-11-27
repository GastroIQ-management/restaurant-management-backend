using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Localization;
using NSubstitute;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Data.Tenancy;
using RestaurantManagement.Shared.Middleware;
using RestaurantManagement.Shared.Services.Identity;
using RestaurantManagement.Shared.Services.Organization;
using RestaurantManagement.Shared.Utils.Exceptions;
using Shouldly;

namespace RestaurantManagement.Shared.Tests.Middleware;

/// <summary>
/// The X-Location-Id check on a pass bound to one location (a tablet session). Ana holds levels at
/// Batel and Mercado Municipal of Cantina da Nonna, the pass is bound to Batel.
/// </summary>
public class LocationAccessMiddlewareBoundTests
{
    private const string TrattoriaCentro = "44444444-dddd-4ddd-8ddd-000000000003";
    private const string MercadoMunicipal = "44444444-dddd-4ddd-8ddd-000000000002";

    private static readonly Guid AnaId = Guid.Parse("11111111-aaaa-4aaa-8aaa-00000000000a");
    private static readonly Guid CantinaId = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");
    private static readonly Guid TrattoriaId = Guid.Parse("b2b2b2b2-0000-4000-8000-000000000002");
    private static readonly Guid BatelId = Guid.Parse("44444444-dddd-4ddd-8ddd-000000000001");
    private static readonly Guid MercadoId = Guid.Parse(MercadoMunicipal);
    private static readonly Guid CentroId = Guid.Parse(TrattoriaCentro);

    private readonly IOrganizationLookup _organizationLookup = Substitute.For<IOrganizationLookup>();
    private readonly IMemberAccessLookup _memberAccess = Substitute.For<IMemberAccessLookup>();
    private readonly SelectedLocation _selectedLocation = new();
    private bool _nextCalled;

    public LocationAccessMiddlewareBoundTests()
    {
        _organizationLookup.GetLocationAsync(BatelId).Returns(new LocationSummaryDto { Id = BatelId, OrganizationId = CantinaId });
        _organizationLookup.GetLocationAsync(MercadoId).Returns(new LocationSummaryDto { Id = MercadoId, OrganizationId = CantinaId });
        _organizationLookup.GetLocationAsync(CentroId).Returns(new LocationSummaryDto { Id = CentroId, OrganizationId = TrattoriaId });
        _memberAccess.GetAccessGridAsync(AnaId, CantinaId).Returns(new AccessGridDto
        {
            Cells = new[]
            {
                new AccessCellDto { LocationId = BatelId, Module = AccessModule.Menus, Level = AccessLevel.Read },
                new AccessCellDto { LocationId = MercadoId, Module = AccessModule.Menus, Level = AccessLevel.Read }
            }
        });
    }

    private Task InvokeAsync(string? locationHeader)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.UserId.Returns(AnaId);
        currentUser.OrganizationId.Returns(CantinaId);
        currentUser.LocationId.Returns(BatelId);
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.NameIdentifier, AnaId.ToString()) }, authenticationType: "Bearer"))
        };
        if (locationHeader is not null)
            context.Request.Headers[LocationAccessMiddleware.HeaderName] = locationHeader;
        var localizer = Substitute.For<IStringLocalizer<SharedResource>>();
        localizer[Arg.Any<string>()].Returns(call => new LocalizedString(call.Arg<string>(), call.Arg<string>()));
        var sut = new LocationAccessMiddleware(_ =>
        {
            _nextCalled = true;
            return Task.CompletedTask;
        });
        return sut.InvokeAsync(context, currentUser, _organizationLookup, _memberAccess, _selectedLocation, localizer);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("44444444-dddd-4ddd-8ddd-000000000001")]
    [Trait("Rule", "SH166")]
    public async Task InvokeAsync_PassBoundToBatelWithNoHeaderOrTheSameHeader_SelectsBatelAndContinues(string? header)
    {
        // Arrange / Act
        await InvokeAsync(header);

        // Assert
        _selectedLocation.LocationId.ShouldBe(BatelId, "a bound pass works at its own location, with or without the header");
        _nextCalled.ShouldBeTrue("the request goes on");
    }

    [Theory]
    [InlineData(MercadoMunicipal)]
    [InlineData(TrattoriaCentro)]
    [Trait("Rule", "SH167")]
    public async Task InvokeAsync_PassBoundToBatelWithAnotherLocationHeader_ThrowsForbiddenAndStops(string header)
    {
        // Arrange / Act
        var act = () => InvokeAsync(header);

        // Assert
        var exception = await act.ShouldThrowAsync<BusinessException>();
        exception.StatusCode.ShouldBe(403, "a bound pass may not select another location, even one where the member holds levels");
        exception.Code.ShouldBe("location.access_denied", "the refusal carries the location access denied code");
        _nextCalled.ShouldBeFalse("the request goes no further");
        _selectedLocation.LocationId.ShouldBeNull("no location is selected after a refusal");
    }
}
