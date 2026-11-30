using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantManagement.Modules.Identity.Models.Invitations;
using RestaurantManagement.Modules.Identity.Services.Invitations;
using RestaurantManagement.Modules.Identity.Services.Languages;
using RestaurantManagement.Shared.RateLimiting;

namespace RestaurantManagement.Modules.Identity.Controllers
{
    [ApiController]
    [Route("api/v1/invitations")]
    public class InvitationsController : ControllerBase
    {
        private readonly IInvitationService _invitationService;

        public InvitationsController(IInvitationService invitationService) => _invitationService = invitationService;

        // POST api/v1/invitations
        [HttpPost]
        [Authorize]
        public async Task<ActionResult<InvitationResponse>> Create([FromBody] CreateInvitationRequest request)
        {
            var language = SupportedLanguages.FromCurrentCulture();
            return Ok(await _invitationService.CreateAsync(request, language));
        }

        // DELETE api/v1/invitations/{invitationId}
        [HttpDelete("{invitationId:guid}")]
        [Authorize]
        public async Task<IActionResult> Cancel(Guid invitationId)
        {
            await _invitationService.CancelAsync(invitationId);
            return NoContent();
        }

        // POST api/v1/invitations/preview
        [HttpPost("preview")]
        [AllowAnonymous]
        [EnableRateLimiting(AuthRateLimitPolicies.Verify)]
        public async Task<ActionResult<InvitationPreviewResponse>> Preview([FromBody] InvitationPreviewRequest request)
            => Ok(await _invitationService.PreviewAsync(request));

        // POST api/v1/invitations/accept
        [HttpPost("accept")]
        [Authorize]
        public async Task<IActionResult> Accept([FromBody] AcceptInvitationRequest request)
        {
            await _invitationService.AcceptAsync(request);
            return NoContent();
        }
    }
}
