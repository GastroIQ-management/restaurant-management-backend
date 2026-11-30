using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Localization;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Data.Tenancy;
using RestaurantManagement.Shared.Services.Identity;
using RestaurantManagement.Shared.Services.Organization;
using RestaurantManagement.Shared.Utils.Exceptions;

namespace RestaurantManagement.Shared.Middleware
{
    /// <summary>
    /// Checks the X-Location-Id header of a signed-in request against the user's access grid
    /// and stores the location in <see cref="SelectedLocation"/> when allowed.
    /// </summary>
    public sealed class LocationAccessMiddleware
    {
        public const string HeaderName = "X-Location-Id";

        private readonly RequestDelegate _next;

        public LocationAccessMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(
            HttpContext context,
            ICurrentUser currentUser,
            IOrganizationLookup organizationLookup,
            IMemberAccessLookup memberAccessLookup,
            SelectedLocation selectedLocation,
            IStringLocalizer<SharedResource> localizer)
        {
            var isSignedIn = context.User.Identity?.IsAuthenticated == true && currentUser.UserId is not null;
            var hasHeader = context.Request.Headers.TryGetValue(HeaderName, out var header);
            if (isSignedIn && currentUser.LocationId is { } boundLocationId)
            {
                // A location-bound pass acts at its own location only; the grid is narrowed to it in AccessGuard.
                if (hasHeader && (!Guid.TryParse(header.ToString(), out var requested) || requested != boundLocationId))
                    throw new BusinessException(ErrorCodes.LocationAccessDenied, localizer["LocationAccessDenied"]);

                selectedLocation.LocationId = boundLocationId;
                await _next(context);
                return;
            }

            if (!isSignedIn || !hasHeader)
            {
                await _next(context);
                return;
            }

            if (!Guid.TryParse(header.ToString(), out var locationId))
                throw new BusinessException(ErrorCodes.LocationInvalidId, localizer["InvalidLocationId"]);

            var organizationId = currentUser.OrganizationId
                ?? throw new BusinessException(ErrorCodes.LocationAccessDenied, localizer["LocationAccessDenied"]);

            var location = await organizationLookup.GetLocationAsync(locationId);
            if (location is null || location.OrganizationId != organizationId
                || !await WorksAtAsync(memberAccessLookup, currentUser.UserId!.Value, organizationId, locationId))
                throw new BusinessException(ErrorCodes.LocationAccessDenied, localizer["LocationAccessDenied"]);

            selectedLocation.LocationId = locationId;
            await _next(context);
        }

        private static async Task<bool> WorksAtAsync(IMemberAccessLookup memberAccessLookup, Guid userId, Guid organizationId, Guid locationId)
        {
            var grid = await memberAccessLookup.GetAccessGridAsync(userId, organizationId);
            return AccessGridDecision.WorksAt(grid, locationId);
        }
    }
}
