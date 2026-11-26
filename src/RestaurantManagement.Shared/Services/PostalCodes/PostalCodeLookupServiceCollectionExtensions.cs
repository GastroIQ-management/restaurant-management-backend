using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using RestaurantManagement.Shared.Options;

namespace RestaurantManagement.Shared.Services.PostalCodes
{
    public static class PostalCodeLookupServiceCollectionExtensions
    {
        public static IServiceCollection AddPostalCodeLookup(this IServiceCollection services, IConfiguration configuration)
        {
            services.Configure<PostalCodeLookupOptions>(configuration.GetSection(PostalCodeLookupOptions.SectionName));
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<PostalCodeLookupOptions>, PostalCodeLookupOptionsValidator>());
            services.AddOptions<PostalCodeLookupOptions>().ValidateOnStart();

            services.AddHttpClient<IPostalCodeLookup, ViaCepPostalCodeLookup>((provider, client) =>
            {
                var options = provider.GetRequiredService<IOptions<PostalCodeLookupOptions>>().Value;
                client.BaseAddress = new Uri(options.BaseAddress.TrimEnd('/') + "/");
                client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            });
            return services;
        }
    }
}
