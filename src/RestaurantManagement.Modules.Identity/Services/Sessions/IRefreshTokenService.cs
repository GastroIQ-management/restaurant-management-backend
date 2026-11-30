using RestaurantManagement.Modules.Identity.Entities.Sessions;
using RestaurantManagement.Modules.Identity.Models.Sessions;

namespace RestaurantManagement.Modules.Identity.Services.Sessions
{
    public interface IRefreshTokenService
    {
        /// <summary>Starts a new family for a sign-in and returns the raw token (shown once) and its expiry.</summary>
        Task<IssuedRefreshToken> IssueAsync(Guid userId, Guid? organizationId, string? deviceDescription, string? ipAddress);

        /// <summary>
        /// Replaces an active token with a new one in the same family. A null organization keeps the
        /// token's own organization. Returns null when the token is unknown, expired or already revoked,
        /// or belongs to someone other than <paramref name="expectedUserId"/> (that token is left untouched).
        /// </summary>
        Task<IssuedRefreshToken?> RotateAsync(string rawToken, Guid? organizationId = null, Guid? expectedUserId = null);

        /// <summary>
        /// Revokes one token. Returns false when it is unknown or already revoked; an already revoked
        /// token is treated as reuse and its whole family is revoked.
        /// </summary>
        Task<bool> RevokeAsync(string rawToken);

        /// <summary>
        /// Starts a new family for a PIN session on a device: limited to 30 idle minutes and 12 hours from now,
        /// and bound to the device and its location.
        /// </summary>
        Task<IssuedRefreshToken> IssuePinSessionAsync(Guid userId, Guid organizationId, Guid locationId, Guid deviceId, string? deviceDescription, string? ipAddress);

        /// <summary>True when the stored token belongs to a PIN session; false for password sessions and unknown tokens. Changes nothing.</summary>
        Task<bool> IsPinSessionAsync(string rawToken);

        /// <summary>Revokes every active token of one device, whoever signed in on it, and returns how many were revoked.</summary>
        Task<int> RevokeForDeviceAsync(Guid deviceId, string reason = RefreshToken.ReasonDeviceChanged);

        /// <summary>Revokes the active PIN sessions of one user in one organization (password sessions stay) and returns how many.</summary>
        Task<int> RevokePinSessionsAsync(Guid userId, Guid organizationId, string reason = RefreshToken.ReasonPinChanged);

        /// <summary>Revokes every active token of a user and returns how many were revoked.</summary>
        Task<int> RevokeAllForUserAsync(Guid userId, string reason = RefreshToken.ReasonLogoutEverywhere);
    }
}
