using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Localization;
using RestaurantManagement.Shared;

namespace RestaurantManagement.Modules.Identity.Models.Pins
{
    /// <summary>The tablet PIN rule: exactly 4 digits (0-9), not all equal, not a straight run up or down.</summary>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
    public class PinRulesAttribute : ValidationAttribute
    {
        public const int Length = 4;

        public PinRulesAttribute() => ErrorMessage = "PinRules_ValidationError";

        // The platform only translates the messages of its own attributes, so the catalog text is read here.
        // A missing value is left to [Required].
        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value is null || IsAcceptable(value))
                return ValidationResult.Success;

            var localizer = (IStringLocalizer<SharedResource>?)validationContext.GetService(typeof(IStringLocalizer<SharedResource>));
            var message = localizer is null
                ? "The PIN must be exactly 4 digits, not all the same and not a straight run."
                : localizer[ErrorMessage!].Value;
            return new ValidationResult(message, validationContext.MemberName is null ? null : new[] { validationContext.MemberName });
        }

        private static bool IsAcceptable(object value)
        {
            if (value is not string pin || pin.Length != Length || !pin.All(c => c is >= '0' and <= '9'))
                return false;

            return !IsRun(pin, 0) && !IsRun(pin, 1) && !IsRun(pin, -1);
        }

        // Step 0 is "all digits equal"; +1 and -1 are straight runs up and down.
        private static bool IsRun(string pin, int step)
        {
            for (var i = 1; i < pin.Length; i++)
            {
                if (pin[i] - pin[i - 1] != step)
                    return false;
            }

            return true;
        }
    }
}
