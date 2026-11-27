using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantManagement.Modules.Identity.Models.Members;
using RestaurantManagement.Modules.Identity.Models.Pins;
using RestaurantManagement.Modules.Identity.Services.Members;
using RestaurantManagement.Modules.Identity.Services.Pins;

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
        [HttpPut("me/pin")]
        public async Task<ActionResult<MemberPinResponse>> SetOwnPin([FromBody] SetOwnPinRequest request)
            => Ok(await _memberPinService.SetOwnAsync(request));

        // PUT api/v1/members/{userId}/pin
        [HttpPut("{userId:guid}/pin")]
        public async Task<ActionResult<MemberPinResponse>> SetPin(Guid userId, [FromBody] SetMemberPinRequest request)
            => Ok(await _memberPinService.SetAsync(userId, request.Pin));

        // DELETE api/v1/members/{userId}/pin
        [HttpDelete("{userId:guid}/pin")]
        public async Task<ActionResult<MemberPinResponse>> ClearPin(Guid userId)
            => Ok(await _memberPinService.ClearAsync(userId));
    }
}
