using System.ComponentModel.DataAnnotations;
using RestaurantManagement.Modules.Identity.Models.Passwords;
using Shouldly;
using Xunit;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>The reset-code check request: the same email and code rules as the reset request.</summary>
    public class CheckResetCodeRequestValidationTests
    {
        private static List<ValidationResult> Validate(CheckResetCodeRequest request)
        {
            var results = new List<ValidationResult>();
            Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
            return results;
        }

        // Scenario 12
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("1234567")]
        [Trait("Rule", "P37")]
        public void Validate_CodeMissingOrOverSixCharacters_ReturnsErrorOnCode(string? code)
        {
            // Arrange
            var request = new CheckResetCodeRequest { Email = "maria@cantinadanonna.com.br", Code = code! };

            // Act
            var results = Validate(request);

            // Assert
            results.ShouldContain(r => r.MemberNames.Contains("Code"), "a missing code or one over 6 characters is refused with an error on the code");
        }

        // Scenario 13
        [Theory]
        [InlineData("")]
        [InlineData("not-an-email")]
        [Trait("Rule", "P37")]
        public void Validate_EmailMissingOrMalformed_ReturnsErrorOnEmail(string email)
        {
            // Arrange
            var request = new CheckResetCodeRequest { Email = email, Code = "482913" };

            // Act
            var results = Validate(request);

            // Assert
            results.ShouldContain(r => r.MemberNames.Contains("Email"), "a missing or malformed email is refused with an error on the email");
        }

        // Scenario 14
        [Fact]
        [Trait("Rule", "P37")]
        public void Email_TypedWithSpacesAndCapitals_IsTrimmedAndLowercasedLikeTheReset()
        {
            // Act
            var request = new CheckResetCodeRequest { Email = "  Maria@CantinaDaNonna.com.br ", Code = " 482913 " };

            // Assert
            request.Email.ShouldBe("maria@cantinadanonna.com.br", "the email is matched the same way the reset matches it");
            request.Code.ShouldBe("482913", "spaces around the code are ignored");
        }
    }
}
