using Microsoft.Extensions.Options;

namespace RestaurantManagement.Shared.Services.PostalCodes
{
    public class PostalCodeLookupOptionsValidator : IValidateOptions<PostalCodeLookupOptions>
    {
        public ValidateOptionsResult Validate(string? name, PostalCodeLookupOptions options)
        {
            var failures = new List<string>();

            if (!Uri.TryCreate(options.BaseAddress, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps)
                failures.Add("PostalCodeLookup:BaseAddress must be an absolute HTTPS address.");

            if (options.TimeoutSeconds <= 0)
                failures.Add("PostalCodeLookup:TimeoutSeconds must be greater than zero.");

            return failures.Count == 0
                ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail(failures);
        }
    }
}
