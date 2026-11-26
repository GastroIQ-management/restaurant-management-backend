using System.ComponentModel.DataAnnotations;

namespace RestaurantManagement.Modules.Organization.Models
{
    /// <summary>
    /// Accepts a CNPJ (Cadastro Nacional da Pessoa Jurídica: the Brazilian company tax ID) of 14 digits,
    /// with or without mask, whose two check digits match.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class CnpjAttribute : ValidationAttribute
    {
        public override bool IsValid(object? value) => throw new NotImplementedException();
    }
}
