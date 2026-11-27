using RestaurantManagement.Modules.Menu.Data;
using RestaurantManagement.Shared.Services.Setup;

namespace RestaurantManagement.Modules.Menu.Services
{
    public class MenuSetupStep : ISetupStepSource
    {
        public MenuSetupStep(MenuDbContext menuDb)
        {
        }

        public string Key => throw new NotImplementedException();

        public int Order => throw new NotImplementedException();

        public Task<bool> IsDoneAsync(Guid organizationId, CancellationToken cancellationToken)
            => throw new NotImplementedException();
    }
}
