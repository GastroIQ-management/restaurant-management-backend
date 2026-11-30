using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantManagement.Modules.Identity.Models.Devices;
using RestaurantManagement.Modules.Identity.Services.Devices;
using RestaurantManagement.Shared.Services.Idempotency;

namespace RestaurantManagement.Modules.Identity.Controllers
{
    [ApiController]
    [Route("api/v1/devices")]
    public class DevicesController : ControllerBase
    {
        private readonly IDeviceService _deviceService;

        public DevicesController(IDeviceService deviceService) => _deviceService = deviceService;

        // POST api/v1/devices
        // The answer carries the one-time device token, so no idempotency key.
        [HttpPost]
        [Authorize]
        [IgnoreIdempotencyKey]
        public async Task<ActionResult<EnrolledDeviceResponse>> Enroll([FromBody] EnrollDeviceRequest request)
            => Ok(await _deviceService.EnrollAsync(request));

        // GET api/v1/devices
        [HttpGet]
        [Authorize]
        public async Task<ActionResult<List<DeviceResponse>>> List() => Ok(await _deviceService.ListAsync());

        // PUT api/v1/devices/{deviceId}/location
        [HttpPut("{deviceId:guid}/location")]
        [Authorize]
        public async Task<ActionResult<DeviceResponse>> Move(Guid deviceId, [FromBody] MoveDeviceRequest request)
            => Ok(await _deviceService.MoveAsync(deviceId, request));

        // DELETE api/v1/devices/{deviceId}
        [HttpDelete("{deviceId:guid}")]
        [Authorize]
        public async Task<IActionResult> Revoke(Guid deviceId)
        {
            await _deviceService.RevokeAsync(deviceId);
            return NoContent();
        }
    }
}
