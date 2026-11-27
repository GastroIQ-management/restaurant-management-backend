using RestaurantManagement.Modules.Identity.Models.Sessions;

namespace RestaurantManagement.Modules.Identity.Services.Sessions
{
    public interface ISessionService
    {
        Task<SessionResult> LoginAsync(LoginRequest request, ClientInfo client, string? previousRefreshToken);
        Task<SessionResult> RefreshTokenAsync(string? refreshToken);
        Task<SessionResult> SelectOrganizationAsync(Guid userId, SelectOrganizationRequest request, string? refreshToken, ClientInfo client);

        /// <summary>
        /// Starts a session for the user: same answer as login. With an organization, the token is for that organization only
        /// and the user must be a member of it; with none, the token holds no organization.
        /// </summary>
        Task<SessionResult> StartSessionAsync(Guid userId, Guid? organizationId, ClientInfo client);

        /// <summary>
        /// Starts a PIN session for a member on an enrolled tablet: the login answer plus <c>locationId</c>, an access token
        /// for that organization and location only, and a short refresh token bound to the device.
        /// </summary>
        Task<SessionResult> StartPinSessionAsync(Guid userId, Guid organizationId, Guid locationId, Guid deviceId, ClientInfo client);

        Task LogoutAsync(string? refreshToken);
        Task LogoutAllAsync(Guid userId);
    }
}
