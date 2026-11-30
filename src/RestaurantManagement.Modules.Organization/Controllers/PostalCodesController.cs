using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantManagement.Modules.Organization.Models;
using RestaurantManagement.Modules.Organization.Services.PostalCodes;
using RestaurantManagement.Shared.RateLimiting;

namespace RestaurantManagement.Modules.Organization.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/v1/postal-codes")]
    public class PostalCodesController : ControllerBase
    {
        private readonly IPostalCodeService _postalCodeService;

        public PostalCodesController(IPostalCodeService postalCodeService) => _postalCodeService = postalCodeService;

        // GET api/v1/postal-codes/{country}/{code}
        [HttpGet("{country}/{code}")]
        [EnableRateLimiting(AuthRateLimitPolicies.PostalCodeLookup)]
        public async Task<ActionResult<PostalCodeResponse>> GetPostalCode(string country, string code, CancellationToken cancellationToken)
            => Ok(await _postalCodeService.GetPostalCodeAsync(country, code, cancellationToken));
    }
}
