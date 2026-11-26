using RestaurantManagement.Modules.Organization.Models;

namespace RestaurantManagement.Modules.Organization.Services.PostalCodes
{
    public interface IPostalCodeService
    {
        Task<PostalCodeResponse> GetPostalCodeAsync(string country, string code, CancellationToken cancellationToken = default);
    }
}
