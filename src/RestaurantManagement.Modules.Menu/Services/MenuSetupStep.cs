using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Menu.Data;
using RestaurantManagement.Shared.Services.Setup;

namespace RestaurantManagement.Modules.Menu.Services
{
    public class MenuSetupStep : ISetupStepSource
    {
        private readonly MenuDbContext _menuDb;

        public MenuSetupStep(MenuDbContext menuDb)
        {
            _menuDb = menuDb;
        }

        public string Key => "menu";

        public int Order => 1;

        // The query filter limits the answer to the token organization.
        public Task<bool> IsDoneAsync(Guid organizationId, CancellationToken cancellationToken)
            => _menuDb.Menus.AnyAsync(cancellationToken);
    }
}
