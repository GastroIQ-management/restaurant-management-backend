using System.ComponentModel.DataAnnotations;
using RestaurantManagement.Modules.Identity.Models.Invitations;
using RestaurantManagement.Modules.Identity.Models.Registration;
using Shouldly;
using Xunit;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Creating an account requires the version of the Terms of use and of the Privacy policy the person saw
    /// (required, 20 characters at most), at registration and when accepting an invitation with a new account.
    /// </summary>
    public class ConsentVersionValidationTests
    {
        private static RegisterRequest ValidRegistration() => new()
        {
            Email = "ana@cantinadanonna.com.br",
            Password = "Massa@Fresca2026",
            FirstName = "Ana",
            LastName = "Souza",
            TermsVersion = "2026-11-01",
            PrivacyPolicyVersion = "2026-11-01"
        };

        private static AcceptInvitationWithAccountRequest ValidAcceptance() => new()
        {
            Token = "bGluay1kZS1jb252aXRl",
            FirstName = "Bruno",
            LastName = "Souza",
            Password = "Senha@Segura9",
            TermsVersion = "2026-11-01",
            PrivacyPolicyVersion = "2026-11-01"
        };

        private static List<ValidationResult> Validate(object request)
        {
            var results = new List<ValidationResult>();
            Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
            return results;
        }

        public static TheoryData<string, Action<RegisterRequest>> BrokenRegistrations => new()
        {
            { "TermsVersion", r => r.TermsVersion = null! },
            { "TermsVersion", r => r.TermsVersion = "" },
            { "TermsVersion", r => r.TermsVersion = "   " },
            { "TermsVersion", r => r.TermsVersion = new string('v', 21) },
            { "PrivacyPolicyVersion", r => r.PrivacyPolicyVersion = null! },
            { "PrivacyPolicyVersion", r => r.PrivacyPolicyVersion = "   " },
            { "PrivacyPolicyVersion", r => r.PrivacyPolicyVersion = new string('v', 21) },
        };

        public static TheoryData<string, Action<AcceptInvitationWithAccountRequest>> BrokenAcceptances => new()
        {
            { "TermsVersion", r => r.TermsVersion = null! },
            { "TermsVersion", r => r.TermsVersion = "   " },
            { "TermsVersion", r => r.TermsVersion = new string('v', 21) },
            { "PrivacyPolicyVersion", r => r.PrivacyPolicyVersion = null! },
            { "PrivacyPolicyVersion", r => r.PrivacyPolicyVersion = "" },
            { "PrivacyPolicyVersion", r => r.PrivacyPolicyVersion = new string('v', 21) },
        };

        [Theory]
        [MemberData(nameof(BrokenRegistrations))]
        [Trait("Rule", "R20")]
        public void Validate_RegistrationVersionMissingBlankOrOver20Characters_ReturnsErrorOnThatField(string field, Action<RegisterRequest> breakField)
        {
            // Arrange
            var request = ValidRegistration();
            breakField(request);

            // Act
            var results = Validate(request);

            // Assert
            results.ShouldContain(r => r.MemberNames.Contains(field), "a missing, blank or over-20-character document version is refused on that field");
        }

        [Fact]
        [Trait("Rule", "R20")]
        public void Validate_RegistrationVersionsOfExactly20Characters_ReturnsNoError()
        {
            // Arrange
            var request = ValidRegistration();
            request.TermsVersion = new string('v', 20);
            request.PrivacyPolicyVersion = new string('p', 20);

            // Act
            var results = Validate(request);

            // Assert
            results.ShouldBeEmpty("a version of exactly 20 characters is the longest accepted");
        }

        [Theory]
        [MemberData(nameof(BrokenAcceptances))]
        [Trait("Rule", "T192")]
        public void Validate_AcceptanceVersionMissingBlankOrOver20Characters_ReturnsErrorOnThatField(string field, Action<AcceptInvitationWithAccountRequest> breakField)
        {
            // Arrange
            var request = ValidAcceptance();
            breakField(request);

            // Act
            var results = Validate(request);

            // Assert
            results.ShouldContain(r => r.MemberNames.Contains(field), "accepting with a new account needs both document versions, 20 characters at most");
        }

        [Fact]
        [Trait("Rule", "T192")]
        public void Validate_AcceptanceVersionsOfExactly20Characters_ReturnsNoError()
        {
            // Arrange
            var request = ValidAcceptance();
            request.TermsVersion = new string('v', 20);
            request.PrivacyPolicyVersion = new string('p', 20);

            // Act
            var results = Validate(request);

            // Assert
            results.ShouldBeEmpty("a version of exactly 20 characters is the longest accepted");
        }
    }
}
