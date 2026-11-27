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
    }
}
