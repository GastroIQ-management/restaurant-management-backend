namespace RestaurantManagement.Shared.Services.PostalCodes
{
    public class PostalCodeLookupOptions
    {
        public const string SectionName = "PostalCodeLookup";

        public string BaseAddress { get; set; } = string.Empty;
        public int TimeoutSeconds { get; set; } = 3;
    }
}
