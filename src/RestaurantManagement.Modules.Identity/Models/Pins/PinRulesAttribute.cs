using System.ComponentModel.DataAnnotations;

namespace RestaurantManagement.Modules.Identity.Models.Pins
{
    /// <summary>STUB: the PIN rule (exactly 4 digits, not all equal, not a straight run). Implemented by T1.</summary>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
    public class PinRulesAttribute : ValidationAttribute
    {
        public PinRulesAttribute() => ErrorMessage = "PinRules_ValidationError";

        public override bool IsValid(object? value) => throw new NotImplementedException();
    }
}
