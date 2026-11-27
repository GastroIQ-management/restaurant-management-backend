using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantManagement.Modules.Identity.Models.Pins;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Modules.Identity.Services.Pins;
using RestaurantManagement.Shared.Services.Idempotency;

namespace RestaurantManagement.Modules.Identity.Controllers
{
    // Stub (tester): public tablet sign-in. The implementer adds the PinSignIn rate limit, the refresh token transport and the answers.
    [ApiController]
    [Route("api/v1/auth/pin")]
    public class PinSignInController : ControllerBase
    {
        private const string DeviceTokenHeader = "X-Device-Token";

        private readonly IPinSignInService _pinSignInService;

        public PinSignInController(IPinSignInService pinSignInService) => _pinSignInService = pinSignInService;

        // GET api/v1/auth/pin/members
        [HttpGet("members")]
        [AllowAnonymous]
        public async Task<ActionResult<PinSignInMembersResponse>> Members()
            => Ok(await _pinSignInService.ListMembersAsync(Request.Headers[DeviceTokenHeader].FirstOrDefault()));

        // POST api/v1/auth/pin/login
        [HttpPost("login")]
        [AllowAnonymous]
        [IgnoreIdempotencyKey]
        public async Task<ActionResult<AuthResponse>> Login([FromBody] PinLoginRequest request)
        {
            var result = await _pinSignInService.LoginAsync(
                Request.Headers[DeviceTokenHeader].FirstOrDefault(), request, RefreshTokenCookie.ClientOf(HttpContext));
            return Ok(result.Auth);
        }
    }
}
