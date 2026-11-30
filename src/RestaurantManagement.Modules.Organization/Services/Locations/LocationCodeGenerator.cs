using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using RestaurantManagement.Modules.Organization.Data;
using RestaurantManagement.Modules.Organization.Services.Organizations;
using RestaurantManagement.Shared;
using RestaurantManagement.Shared.Utils.Exceptions;

namespace RestaurantManagement.Modules.Organization.Services.Locations
{
    // Location codes: normalizes them, checks they are free, and numbers the ones created without a code (lowest free LOC<n>).
    internal sealed class LocationCodeGenerator
    {
        private readonly OrganizationDbContext _orgDb;
        private readonly IStringLocalizer<SharedResource> _localizer;

        public LocationCodeGenerator(OrganizationDbContext orgDb, IStringLocalizer<SharedResource> localizer)
        {
            _orgDb = orgDb;
            _localizer = localizer;
        }

        public string Normalize(string? code) => code!.Trim().ToUpperInvariant();

        // The tenant query filter limits this check to the token organization.
        public async Task EnsureFreeAsync(string code, Guid? ignoredLocationId)
        {
            var taken = await _orgDb.Locations.AnyAsync(l => l.Code == code && l.Id != ignoredLocationId);
            if (taken)
                throw new BusinessException(OrganizationErrorCodes.LocationCodeAlreadyUsed, _localizer["LocationCodeAlreadyUsed"].Value);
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
