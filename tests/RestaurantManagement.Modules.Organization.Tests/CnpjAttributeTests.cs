using RestaurantManagement.Modules.Organization.Models;
using Shouldly;
using Xunit;

namespace RestaurantManagement.Modules.Organization.Tests
{
    /// <summary>
    /// The CNPJ (Cadastro Nacional da Pessoa Jurídica: the Brazilian company tax ID) check on a location. Real shapes:
    /// 11.222.333/0001-81 and 45.723.174/0001-10 have matching check digits; 11.222.333/0001-82 does not.
    /// </summary>
    public class CnpjAttributeTests
    {
        [Theory]
        [InlineData("11.222.333/0001-81")]
        [InlineData("11222333000181")]
        [InlineData("45.723.174/0001-10")]
        [InlineData("45723174000110")]
        [Trait("Rule", "OR88")]
        public void IsValid_FourteenDigitsWithMatchingCheckDigits_MaskedOrNot_ReturnsTrue(string cnpj)
        {
            // Arrange
            var sut = new CnpjAttribute();

            // Act
            var valid = sut.IsValid(cnpj);

            // Assert
            valid.ShouldBeTrue("a CNPJ with matching check digits is accepted, with its mask or digits only");
        }

        [Fact]
        [Trait("Rule", "OR88")]
        public void IsValid_NoCnpjSent_ReturnsTrue()
        {
            // Arrange
            var sut = new CnpjAttribute();

            // Act
            var valid = sut.IsValid(null);

            // Assert
            valid.ShouldBeTrue("the CNPJ is optional: a location without one is valid");
        }

        [Theory]
        [InlineData("11.222.333/0001-82")]
        [InlineData("11222333000118")]
        [InlineData("1122233300018")]
        [InlineData("112223330001810")]
        [InlineData("11.222.333/0001-8A")]
        [InlineData("ABCDEFGHIJKLMN")]
        [InlineData("11111111111111")]
        [InlineData("00.000.000/0000-00")]
        [Trait("Rule", "OR89")]
        public void IsValid_WrongLengthLettersAllEqualDigitsOrBadCheckDigit_ReturnsFalse(string cnpj)
        {
            // Arrange
            var sut = new CnpjAttribute();

            // Act
            var valid = sut.IsValid(cnpj);

            // Assert
            valid.ShouldBeFalse("a CNPJ that is not 14 digits, has letters, repeats one digit or has a wrong check digit is refused");
        }
    }
}
