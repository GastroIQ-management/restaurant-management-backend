using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Organization.Data;

namespace RestaurantManagement.Modules.Organization.Services
{
    // Numbers the codes of locations created without one: the lowest free LOC<n> of the organization.
    internal sealed class LocationCodeGenerator
    {
        private readonly OrganizationDbContext _orgDb;

        public LocationCodeGenerator(OrganizationDbContext orgDb)
        {
            _orgDb = orgDb;
        }

        // The tenant query filter limits this to the token organization.
        public async Task<string> NextFreeAsync()
        {
            var taken = (await _orgDb.Locations.Select(l => l.Code).ToListAsync()).ToHashSet();
            var number = 1;
            while (taken.Contains($"LOC{number}"))
                number++;
            return $"LOC{number}";
        }
    }
}
