namespace RestaurantManagement.Shared.Services.PostalCodes
{
    public interface IPostalCodeLookup
    {
        /// <summary>Country is a two-letter code; only "BR" is supported, any other value answers NotSupported.</summary>
        Task<PostalCodeLookupResult> FindAsync(string country, string code, CancellationToken cancellationToken = default);
    }
}
