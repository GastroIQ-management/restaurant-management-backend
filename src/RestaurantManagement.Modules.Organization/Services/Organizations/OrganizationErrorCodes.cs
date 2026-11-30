using RestaurantManagement.Shared.Utils.Exceptions;

namespace RestaurantManagement.Modules.Organization.Services.Organizations
{
    /// <summary>Error codes of this feature (the comment on each line is the value and status it answers).</summary>
    [ErrorCodeCatalog]
    public static class OrganizationErrorCodes
    {
        // "organization.trial_limit_reached", 400
        public static ErrorCode TrialLimitReached { get; } = new("organization.trial_limit_reached", 400);

        // "organization.settings_not_found", 404
        public static ErrorCode SettingsNotFound { get; } = new("organization.settings_not_found", 404);

        // "location.code_already_used", 400
        public static ErrorCode LocationCodeAlreadyUsed { get; } = new("location.code_already_used", 400);

        // "postal_code.invalid", 400
        public static ErrorCode PostalCodeInvalid { get; } = new("postal_code.invalid", 400);

        // "postal_code.not_found", 404
        public static ErrorCode PostalCodeNotFound { get; } = new("postal_code.not_found", 404);

        // "postal_code.country_not_supported", 400
        public static ErrorCode PostalCodeCountryNotSupported { get; } = new("postal_code.country_not_supported", 400);

        // "postal_code.lookup_unavailable", 503
        public static ErrorCode PostalCodeLookupUnavailable { get; } = new("postal_code.lookup_unavailable", 503);
    }
}
