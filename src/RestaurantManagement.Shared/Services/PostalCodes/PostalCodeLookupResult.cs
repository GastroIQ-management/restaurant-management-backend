namespace RestaurantManagement.Shared.Services.PostalCodes
{
    public enum PostalCodeLookupStatus
    {
        Found,
        NotFound,
        Invalid,
        NotSupported,
        Unavailable
    }

    public class PostalCodeLookupResult
    {
        public PostalCodeLookupStatus Status { get; }
        public PostalCodeAddressDto? Address { get; }

        private PostalCodeLookupResult(PostalCodeLookupStatus status, PostalCodeAddressDto? address)
        {
            Status = status;
            Address = address;
        }

        public static PostalCodeLookupResult Found(PostalCodeAddressDto address) => new(PostalCodeLookupStatus.Found, address);
        public static PostalCodeLookupResult NotFound() => new(PostalCodeLookupStatus.NotFound, null);
        public static PostalCodeLookupResult Invalid() => new(PostalCodeLookupStatus.Invalid, null);
        public static PostalCodeLookupResult NotSupported() => new(PostalCodeLookupStatus.NotSupported, null);
        public static PostalCodeLookupResult Unavailable() => new(PostalCodeLookupStatus.Unavailable, null);
    }
}
