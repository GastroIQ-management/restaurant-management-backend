using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Shared.Services.Setup;

namespace RestaurantManagement.Modules.Identity.Services.Pins
{
    public class StaffPinsSetupStep : ISetupStepSource
    {
        private readonly IdentityDbContext _db;

        public StaffPinsSetupStep(IdentityDbContext db)
        {
            _db = db;
        }

        public string Key => "staffPins";

        public int Order => 4;

        // Identity has no query filter, so the organization is named in the query.
        public async Task<bool> IsDoneAsync(Guid organizationId, CancellationToken cancellationToken)
        {
            var staff = _db.OrganizationMembers.Where(m => m.OrganizationId == organizationId && !m.IsOwner);
            return await staff.AnyAsync(cancellationToken)
                && !await staff.AnyAsync(m => m.PinHash == null, cancellationToken);
        }
    }
}
