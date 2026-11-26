using Microsoft.AspNetCore.Mvc;
using RestaurantManagement.Modules.Organization.Models;
using RestaurantManagement.Modules.Organization.Services;

namespace RestaurantManagement.Modules.Organization.Controllers
{
    [ApiController]
    [Route("api/v1/postal-codes")]
    public class PostalCodesController : ControllerBase
    {
        private readonly ILocationService _locationService;

        public PostalCodesController(ILocationService locationService) => _locationService = locationService;

        // GET api/v1/postal-codes/{country}/{code}
        [HttpGet("{country}/{code}")]
        public async Task<ActionResult<PostalCodeResponse>> GetPostalCode(string country, string code, CancellationToken cancellationToken)
            => Ok(await _locationService.GetPostalCodeAsync(country, code, cancellationToken));
    }
}
