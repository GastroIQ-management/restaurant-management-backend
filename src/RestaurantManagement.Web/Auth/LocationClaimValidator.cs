using Microsoft.AspNetCore.Authentication.JwtBearer;
using RestaurantManagement.Shared.Auth;

namespace RestaurantManagement.Web.Auth
{
    public static class LocationClaimValidator
    {
        // A location claim that is not an ID must not read as "no claim": that would widen a
        // location-bound pass into an unrestricted one, so the whole token is rejected.
        public static Task RejectMalformedAsync(TokenValidatedContext context)
        {
            var claim = context.Principal?.FindFirst(AppClaimTypes.LocationId);
            if (claim is not null && !Guid.TryParse(claim.Value, out _))
            {
                context.Fail("Malformed location claim");
            }

            return Task.CompletedTask;
        }
    }
}
