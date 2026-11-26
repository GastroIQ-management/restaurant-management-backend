using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Localization;
using RestaurantManagement.Shared;

namespace RestaurantManagement.Modules.Organization.Models
{
    /// <summary>
    /// Accepts a CNPJ (Cadastro Nacional da Pessoa Jurídica: the Brazilian company tax ID) of 14 digits,
    /// with or without mask, whose two check digits match.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class CnpjAttribute : ValidationAttribute
    {
        private static readonly int[] FirstWeights = { 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 };
        private static readonly int[] SecondWeights = { 6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 };

        public CnpjAttribute() => ErrorMessage = "Cnpj_ValidationError";

        // The platform only translates the messages of its own attributes, so the catalog text is read here.
        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (IsValid(value)) return ValidationResult.Success;

            var localizer = (IStringLocalizer<SharedResource>?)validationContext.GetService(typeof(IStringLocalizer<SharedResource>));
            var field = validationContext.MemberName ?? validationContext.DisplayName;
            var message = localizer is null ? $"{field} must be a valid CNPJ." : localizer[ErrorMessageString, field].Value;
            return new ValidationResult(message, validationContext.MemberName is null ? null : new[] { validationContext.MemberName });
        }

        public override bool IsValid(object? value)
        {
            if (value is null) return true;
            return value is string text && Digits(text) is { } digits && HasValidCheckDigits(digits);
        }

        /// <summary>Returns the 14 digits of a valid CNPJ, or the value unchanged when it is null or not valid.</summary>
        public static string? Normalize(string? value) =>
            value is not null && Digits(value) is { } digits && HasValidCheckDigits(digits) ? digits : value;

        // Only the mask characters are removed, so a letter or any other character makes the value invalid.
        private static string? Digits(string text)
        {
            var digits = text.Trim().Replace(".", "").Replace("/", "").Replace("-", "");
            return digits.Length == 14 && digits.All(char.IsAsciiDigit) ? digits : null;
        }

        private static bool HasValidCheckDigits(string digits)
        {
            if (digits.Distinct().Count() == 1) return false;
            var first = CheckDigit(digits, FirstWeights);
            return digits[12] - '0' == first && digits[13] - '0' == CheckDigit(digits, SecondWeights);
        }

        private static int CheckDigit(string digits, int[] weights)
        {
            var sum = 0;
            for (var i = 0; i < weights.Length; i++) sum += (digits[i] - '0') * weights[i];
            var rest = sum % 11;
            return rest < 2 ? 0 : 11 - rest;
        }
    }
}
