using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Localization;
using RestaurantManagement.Shared;

namespace RestaurantManagement.Modules.Identity.Models.Pins
{
    /// <summary>A missing ID binds as <see cref="Guid.Empty"/>, which [Required] accepts; this refuses it as a missing value.</summary>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
    public class NotEmptyGuidAttribute : ValidationAttribute
    {
        public NotEmptyGuidAttribute() => ErrorMessage = "RequiredAttribute_ValidationError";

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value is Guid id && id != Guid.Empty)
                return ValidationResult.Success;

            var localizer = (IStringLocalizer<SharedResource>?)validationContext.GetService(typeof(IStringLocalizer<SharedResource>));
            var message = localizer is null ? ErrorMessage! : localizer[ErrorMessage!].Value;
            return new ValidationResult(message, validationContext.MemberName is null ? null : new[] { validationContext.MemberName });
        }
    }
}
