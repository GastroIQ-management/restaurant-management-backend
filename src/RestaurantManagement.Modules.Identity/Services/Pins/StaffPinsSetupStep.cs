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

        public string Key => throw new NotImplementedException();

        public int Order => throw new NotImplementedException();

        public Task<bool> IsDoneAsync(Guid organizationId, CancellationToken cancellationToken)
            => throw new NotImplementedException();
    }
}
