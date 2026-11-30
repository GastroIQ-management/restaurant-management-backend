namespace RestaurantManagement.Modules.Identity.Entities.Users
{
    // Proof that a person accepted one version of one document ("terms" or "privacy_policy") at account
    // creation. Account data, so it has no organization. Never updated: a later consent adds rows.
    public class UserConsent
    {
        public const int DocumentMaxLength = 20;
        public const int VersionMaxLength = 20;
        public const int IpAddressMaxLength = 45;

        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public string Document { get; set; } = null!;
        public string Version { get; set; } = null!;
        public DateTime AcceptedAt { get; set; }
        public string? IpAddress { get; set; }

        public const string TermsDocument = "terms";
        public const string PrivacyPolicyDocument = "privacy_policy";

        // The two rows every new account stores: one per document, with the versions the person saw.
        public static IEnumerable<UserConsent> ForNewAccount(
            Guid userId, string termsVersion, string privacyPolicyVersion, DateTime acceptedAt, string? ipAddress)
        {
            yield return Create(userId, TermsDocument, termsVersion, acceptedAt, ipAddress);
            yield return Create(userId, PrivacyPolicyDocument, privacyPolicyVersion, acceptedAt, ipAddress);
        }

        private static UserConsent Create(Guid userId, string document, string version, DateTime acceptedAt, string? ipAddress) => new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Document = document,
            Version = version,
            AcceptedAt = acceptedAt,
            IpAddress = ipAddress
        };
    }
}
