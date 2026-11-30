using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using RestaurantManagement.Modules.Identity.Models.Pins;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Modules.Identity.Services.NativeApps;
using RestaurantManagement.Modules.Identity.Services.Pins;
using RestaurantManagement.Shared.RateLimiting;
using RestaurantManagement.Shared.Services.Idempotency;

namespace RestaurantManagement.Modules.Identity.Controllers
{
    // Public tablet sign-in: the device token identifies the tablet, the PIN identifies the member.
    [ApiController]
    [Route("api/v1/auth/pin")]
    public class PinSignInController : ControllerBase
    {
        private const string DeviceTokenHeader = "X-Device-Token";

        private readonly IPinSignInService _pinSignInService;

        public PinSignInController(IPinSignInService pinSignInService) => _pinSignInService = pinSignInService;

        // POST api/v1/auth/pin/members (POST like every auth endpoint, so nothing about the tablet travels in a link)
        [HttpPost("members")]
        [AllowAnonymous]
        [EnableRateLimiting(AuthRateLimitPolicies.PinSignIn)]
        [IgnoreIdempotencyKey]
        public async Task<ActionResult<PinSignInMembersResponse>> Members()
            => Ok(await _pinSignInService.ListMembersAsync(Request.Headers[DeviceTokenHeader].FirstOrDefault()));

        // POST api/v1/auth/pin/login
        [HttpPost("login")]
        [AllowAnonymous]
        [EnableRateLimiting(AuthRateLimitPolicies.PinSignIn)]
        [IgnoreIdempotencyKey]
        public async Task<ActionResult<AuthResponse>> Login(
            [FromBody] PinLoginRequest request, [FromServices] IOptions<NativeAppOptions> native)
        {
            var result = await _pinSignInService.LoginAsync(
                Request.Headers[DeviceTokenHeader].FirstOrDefault(), request, RefreshTokenCookie.ClientOf(HttpContext));
            return Ok(new RefreshTokenTransport(HttpContext, native.Value).Write(result));
        }
    }
}
