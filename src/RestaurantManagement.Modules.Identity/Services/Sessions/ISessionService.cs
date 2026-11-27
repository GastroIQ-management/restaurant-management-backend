using RestaurantManagement.Modules.Identity.Models.Sessions;

namespace RestaurantManagement.Modules.Identity.Services.Sessions
{
    public interface ISessionService
    {
        Task<SessionResult> LoginAsync(LoginRequest request, ClientInfo client, string? previousRefreshToken);
        Task<SessionResult> RefreshTokenAsync(string? refreshToken);
        Task<SessionResult> SelectOrganizationAsync(Guid userId, SelectOrganizationRequest request, string? refreshToken, ClientInfo client);

        /// <summary>Starts a session for the user inside the given organization: same answer as login, token for that organization only.</summary>
        Task<SessionResult> StartSessionAsync(Guid userId, Guid organizationId, ClientInfo client);

        Task LogoutAsync(string? refreshToken);
        Task LogoutAllAsync(Guid userId);
    }
}
