namespace RestaurantManagement.Modules.Organization.Models
{
    public class SetupProgressResponse
    {
        public DateTime? OnboardingCompletedAt { get; set; }

        public List<SetupStepResponse> Steps { get; set; } = new();
    }

    public class SetupStepResponse
    {
        public string Key { get; set; } = string.Empty;

        public bool Done { get; set; }
    }
}
