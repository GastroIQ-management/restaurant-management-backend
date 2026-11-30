using Microsoft.AspNetCore.Authentication.JwtBearer;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Utils.Exceptions;
using RestaurantManagement.Web.Hosting;

namespace RestaurantManagement.Web.Auth
{
    public static class LocationClaimValidator
    {
        // A location claim that is not an ID must not read as "no claim": that would widen a
        // location-bound pass into an unrestricted one, so the whole token is rejected. It answers
        // like a forged token (same code), so the body never says why. Fail alone would not raise
        // OnAuthenticationFailed, so the answer is written here, as that handler does.
        public static async Task RejectMalformedAsync(TokenValidatedContext context)
        {
            var claim = context.Principal?.FindFirst(AppClaimTypes.LocationId);
            if (claim is not null && !Guid.TryParse(claim.Value, out _))
            {
                context.NoResult();
                await context.HttpContext.WriteProblemAsync(ErrorCodes.InvalidToken, "InvalidToken");
            }
        }
    }
}
