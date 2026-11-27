using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Identity.Entities.Invitations;
using RestaurantManagement.Modules.Identity.Models.Invitations;

namespace RestaurantManagement.Modules.Identity.Services.Invitations
{
    // Read-only: nothing is claimed, changed or audited, and the answer holds names only.
    public partial class InvitationService
    {
        public async Task<InvitationPreviewResponse> PreviewAsync(InvitationPreviewRequest request)
        {
            var invitation = await FindOpenAsync(request.Token);
            var roles = await (
                from label in _db.OrganizationInvitationRoles
                join role in _db.OrganizationRoles on label.RoleId equals role.Id
                where label.InvitationId == invitation.Id
                select new { label.LocationId, role.Name }).ToListAsync();
            var levelLocationIds = await _db.OrganizationInvitationLevels
                .Where(l => l.InvitationId == invitation.Id).Select(l => l.LocationId).ToListAsync();
            var inviter = await _db.Users.Where(u => u.Id == invitation.InvitedByUserId)
                .Select(u => u.FirstName + " " + u.LastName).FirstOrDefaultAsync() ?? string.Empty;

            using var scope = _tenantScope.Begin(invitation.OrganizationId);
            var organization = (await _organizationLookup.GetOrganizationsAsync(new[] { invitation.OrganizationId })).FirstOrDefault();
            var locations = new List<InvitationPreviewLocation>();
            foreach (var locationId in roles.Select(r => r.LocationId).Concat(levelLocationIds).Distinct())
            {
                var location = await _organizationLookup.GetLocationAsync(locationId);
                locations.Add(new InvitationPreviewLocation
                {
                    Name = location?.Name ?? string.Empty,
                    Roles = roles.Where(r => r.LocationId == locationId).Select(r => r.Name).OrderBy(n => n).ToList()
                });
            }

            return new InvitationPreviewResponse
            {
                OrganizationName = organization?.Name ?? string.Empty,
                InviterName = inviter.Trim(),
                Email = invitation.Email,
                ExpiresAt = invitation.ExpiresAt,
                Locations = locations.OrderBy(l => l.Name, StringComparer.Ordinal).ToList()
            };
        }
    }
}
