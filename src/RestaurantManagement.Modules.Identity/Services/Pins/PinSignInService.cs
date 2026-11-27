using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Models.Pins;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Modules.Identity.Services.Registration;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using RestaurantManagement.Shared;
using RestaurantManagement.Shared.Options;
using RestaurantManagement.Shared.Services.Organization;

namespace RestaurantManagement.Modules.Identity.Services.Pins
{
    // Stub (tester): bodies are written by the implementer (plan 2026-11-26-pin-sign-in).
    public class PinSignInService : IPinSignInService
    {
        public PinSignInService(
            IdentityDbContext db,
            IVerificationCodeHasher codeHasher,
            ISessionService sessions,
            IOrganizationLookup organizations,
            IOptions<SecurityOptions> security,
            TimeProvider clock,
            IStringLocalizer<SharedResource> localizer)
        {
        }

        public Task<PinSignInMembersResponse> ListMembersAsync(string? deviceToken) => throw new NotImplementedException();

        public Task<SessionResult> LoginAsync(string? deviceToken, PinLoginRequest request, ClientInfo client) => throw new NotImplementedException();
    }
}
