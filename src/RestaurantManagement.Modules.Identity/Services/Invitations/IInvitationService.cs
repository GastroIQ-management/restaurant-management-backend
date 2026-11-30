using RestaurantManagement.Modules.Identity.Models.Invitations;
using RestaurantManagement.Modules.Identity.Models.Sessions;

namespace RestaurantManagement.Modules.Identity.Services.Invitations
{
    public interface IInvitationService
    {
        /// <summary>Creates (or replaces the pending) invitation, audits it and emails the link. Language is "en", "pt" or "fr"; an existing account's own language replaces it.</summary>
        Task<InvitationResponse> CreateAsync(CreateInvitationRequest request, string language);

        /// <summary>Cancels a pending invitation of the token organization (404 when not found or not pending).</summary>
        Task CancelAsync(Guid invitationId);

        /// <summary>Public, read-only: what an open invitation offers (names only). Any other token gets the same 400 as accepting.</summary>
        Task<InvitationPreviewResponse> PreviewAsync(InvitationPreviewRequest request);

        /// <summary>Signed in: joins with the signed-in account when its email equals the invited email.</summary>
        Task AcceptAsync(AcceptInvitationRequest request);

        /// <summary>Public: creates a verified account for the invited email and joins.</summary>
        Task<AcceptedInvitation> AcceptWithNewAccountAsync(AcceptInvitationWithAccountRequest request, ClientInfo client);
    }
}
