using System.ComponentModel.DataAnnotations;

namespace RestaurantManagement.Modules.Identity.Models.Pins
{
    /// <summary>The tablet PIN rule: exactly 4 digits (0-9), not all equal, not a straight run up or down.</summary>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
    public class PinRulesAttribute : ValidationAttribute
    {
        public const int Length = 4;

        public PinRulesAttribute() => ErrorMessage = "PinRules_ValidationError";

        public override bool IsValid(object? value)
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
