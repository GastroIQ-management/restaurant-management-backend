namespace RestaurantManagement.Shared.Services.PostalCodes
{
    public class PostalCodeAddressDto
    {
        public string PostalCode { get; set; } = string.Empty;
        public string Street { get; set; } = string.Empty;
        public string District { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        /// <summary>Two-letter state code (UF).</summary>
        public string State { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
    }
}
