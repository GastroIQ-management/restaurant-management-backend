using System.ComponentModel.DataAnnotations;
using RestaurantManagement.Modules.Identity.Models.Pins;
using Shouldly;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// The tablet PIN rule (plan 2026-11-26-member-pin, T1): exactly 4 digits (0-9), not all the same digit
    /// and not a straight run up or down, the most guessed codes.
    /// </summary>
    public class PinRulesAttributeTests
    {
        private static ValidationResult? Validate(string pin)
            => new PinRulesAttribute().GetValidationResult(pin, new ValidationContext(new object()) { MemberName = "Pin" });

        [Theory]
        [InlineData("123")]            // 3 digits
        [InlineData("12345")]          // 5 digits
        [InlineData("12a4")]           // a letter
        [InlineData("")]               // empty
        [InlineData("    ")]           // blanks
        [InlineData("٤٨٢١")]           // 4 digits of another script, not 0-9
        [InlineData("0000")]           // all digits equal
        [InlineData("7777")]           // all digits equal
        [InlineData("1234")]           // straight run up
        [InlineData("0123")]           // straight run up from zero
        [InlineData("6789")]           // straight run up to nine
        [InlineData("4321")]           // straight run down
        [InlineData("9876")]           // straight run down from nine
        [InlineData("3210")]           // straight run down to zero
        [Trait("Rule", "T194")]
        public void Validate_MalformedOrGuessablePin_IsRefused(string pin)
        {
            // Arrange
            // Act
            var result = Validate(pin);

            // Assert
            result.ShouldNotBe(ValidationResult.Success, "a PIN that is not 4 digits, is all one digit or is a straight run is refused");
        }

        [Theory]
        [InlineData("4821")]
        [InlineData("0852")]
        [InlineData("1357")]
        [InlineData("1243")]           // close to a run but not one
        [Trait("Rule", "T194")]
        public void Validate_FourDigitsThatAreNotGuessable_IsAccepted(string pin)
        {
            // Arrange
            // Act
            var result = Validate(pin);

            // Assert
            result.ShouldBe(ValidationResult.Success, "four digits that are not all equal and not a straight run are a valid PIN");
        }
    }
}
