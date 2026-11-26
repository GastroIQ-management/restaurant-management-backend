using Microsoft.Extensions.Localization;
using RestaurantManagement.Modules.Organization.Models;
using RestaurantManagement.Modules.Organization.Services.Organizations;
using RestaurantManagement.Shared;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Data.Tenancy;
using RestaurantManagement.Shared.Services.PostalCodes;
using RestaurantManagement.Shared.Utils.Exceptions;

namespace RestaurantManagement.Modules.Organization.Services.PostalCodes
{
    public class PostalCodeService : IPostalCodeService
    {
        private readonly IAccessGuard _accessGuard;
        private readonly ITenantContext _tenantContext;
        private readonly IStringLocalizer<SharedResource> _localizer;
        private readonly IPostalCodeLookup _postalCodeLookup;

        public PostalCodeService(
            IAccessGuard accessGuard,
            ITenantContext tenantContext,
            IStringLocalizer<SharedResource> localizer,
            IPostalCodeLookup postalCodeLookup)
        {
            _accessGuard = accessGuard;
            _tenantContext = tenantContext;
            _localizer = localizer;
            _postalCodeLookup = postalCodeLookup;
        }

        public async Task<PostalCodeResponse> GetPostalCodeAsync(string country, string code, CancellationToken cancellationToken = default)
        {
            if (_tenantContext.OrganizationId is null)
                throw new BusinessException(ErrorCodes.OrganizationRequired, _localizer["OrganizationRequired"].Value);

            // The access check comes first so no lookup is sent for a caller who may not use it
            await _accessGuard.RequireAnyAccessAsync();

            var result = await _postalCodeLookup.FindAsync(country, code, cancellationToken);
            return result.Status switch
            {
                PostalCodeLookupStatus.Found => MapToResponse(result.Address!),
                PostalCodeLookupStatus.Invalid => throw PostalCodeError(OrganizationErrorCodes.PostalCodeInvalid, "PostalCodeInvalid"),
                PostalCodeLookupStatus.NotFound => throw PostalCodeError(OrganizationErrorCodes.PostalCodeNotFound, "PostalCodeNotFound"),
                PostalCodeLookupStatus.NotSupported => throw PostalCodeError(OrganizationErrorCodes.PostalCodeCountryNotSupported, "PostalCodeCountryNotSupported"),
                _ => throw PostalCodeError(OrganizationErrorCodes.PostalCodeLookupUnavailable, "PostalCodeLookupUnavailable")
            };
        }

        private BusinessException PostalCodeError(ErrorCode code, string messageKey)
            => new(code, _localizer[messageKey].Value);

        private static PostalCodeResponse MapToResponse(PostalCodeAddressDto address)
        {
            var digits = new string(address.PostalCode.Where(char.IsDigit).ToArray());
            return new PostalCodeResponse
            {
                PostalCode = digits.Length == 8 ? $"{digits[..5]}-{digits[5..]}" : address.PostalCode,
                Street = address.Street,
                District = address.District,
                City = address.City,
                State = address.State,
                Country = address.Country
            };
        }
    }
}
