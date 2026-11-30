using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantManagement.Modules.Identity.Models.Members;
using RestaurantManagement.Modules.Identity.Models.Pins;
using RestaurantManagement.Modules.Identity.Services.Members;
using RestaurantManagement.Modules.Identity.Services.Pins;
using RestaurantManagement.Shared.RateLimiting;
using RestaurantManagement.Shared.Services.Idempotency;

namespace RestaurantManagement.Modules.Identity.Controllers
{
    [ApiController]
    [Route("api/v1/members")]
    [Authorize]
    public class MembersController : ControllerBase
    {
        private readonly IMemberAccessService _memberAccessService;
        private readonly IMemberPinService _memberPinService;

        public MembersController(IMemberAccessService memberAccessService, IMemberPinService memberPinService)
        {
            _memberAccessService = memberAccessService;
            _memberPinService = memberPinService;
        }

        // PUT api/v1/members/{userId}/access/{locationId}
        // The delegation rules do the authorization, so the action declares no policy of its own.
        [HttpPut("{userId:guid}/access/{locationId:guid}")]
        public async Task<ActionResult<MemberLocationAccessResponse>> SetAccess(Guid userId, Guid locationId, [FromBody] SetMemberAccessRequest request)
        {
            var response = await _memberAccessService.SetAccessAsync(userId, locationId, request.RoleNames, request.Levels);
            return Ok(response);
        }

        // PUT api/v1/members/me/pin
        // Checks the current password, so it shares the change-password limit. No idempotency key: the hash would cover the PIN and password.
        [HttpPut("me/pin")]
        [IgnoreIdempotencyKey]
        [EnableRateLimiting(AuthRateLimitPolicies.ChangePassword)]
        public async Task<ActionResult<MemberPinResponse>> SetOwnPin([FromBody] SetOwnPinRequest request)
            => Ok(await _memberPinService.SetOwnAsync(request));

        // PUT api/v1/members/{userId}/pin
        [HttpPut("{userId:guid}/pin")]
        [IgnoreIdempotencyKey]
        public async Task<ActionResult<MemberPinResponse>> SetPin(Guid userId, [FromBody] SetMemberPinRequest request)
            => Ok(await _memberPinService.SetAsync(userId, request.Pin));

        // DELETE api/v1/members/{userId}/pin
        [HttpDelete("{userId:guid}/pin")]
        [IgnoreIdempotencyKey]
        public async Task<ActionResult<MemberPinResponse>> ClearPin(Guid userId)
            => Ok(await _memberPinService.ClearAsync(userId));
    }
}
