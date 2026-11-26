using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace RestaurantManagement.Shared.Services.PostalCodes
{
    public class ViaCepPostalCodeLookup : IPostalCodeLookup
    {
        private const string Brazil = "BR";
        private const int CepLength = 8;

        private readonly HttpClient _httpClient;
        private readonly ILogger<ViaCepPostalCodeLookup> _logger;

        public ViaCepPostalCodeLookup(HttpClient httpClient, ILogger<ViaCepPostalCodeLookup> logger)
        {
            _httpClient = httpClient;
            _logger = logger;
        }

        public async Task<PostalCodeLookupResult> FindAsync(string country, string code, CancellationToken cancellationToken = default)
        {
            if (!string.Equals(country?.Trim(), Brazil, StringComparison.OrdinalIgnoreCase))
                return PostalCodeLookupResult.NotSupported();

            var digits = NormalizeCep(code);
            if (digits is null)
                return PostalCodeLookupResult.Invalid();

            try
            {
                using var response = await _httpClient.GetAsync($"ws/{digits}/json/", cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Postal-code lookup answered status {StatusCode}", (int)response.StatusCode);
                    return PostalCodeLookupResult.Unavailable();
                }

                var body = await response.Content.ReadFromJsonAsync<ViaCepResponse>(cancellationToken);
                return Map(body, digits);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException)
            {
                if (cancellationToken.IsCancellationRequested)
                    throw;

                // Only the exception type is logged: the message could carry response content.
                _logger.LogWarning("Postal-code lookup failed: {ExceptionType}", ex.GetType().Name);
                return PostalCodeLookupResult.Unavailable();
            }
        }

        private static string? NormalizeCep(string? code)
        {
            var digits = (code ?? string.Empty).Trim().Replace("-", string.Empty);
            return digits.Length == CepLength && digits.All(char.IsAsciiDigit) ? digits : null;
        }

        private PostalCodeLookupResult Map(ViaCepResponse? body, string digits)
        {
            if (body is null)
            {
                _logger.LogWarning("Postal-code lookup answered an empty body");
                return PostalCodeLookupResult.Unavailable();
            }

            if (body.Error)
                return PostalCodeLookupResult.NotFound();

            return PostalCodeLookupResult.Found(new PostalCodeAddressDto
            {
                PostalCode = digits,
                Street = body.Street ?? string.Empty,
                District = body.District ?? string.Empty,
                City = body.City ?? string.Empty,
                State = body.State ?? string.Empty,
                Country = Brazil
            });
        }

        private sealed class ViaCepResponse
        {
            [JsonPropertyName("erro")]
            [JsonConverter(typeof(FlexibleBoolConverter))]
            public bool Error { get; set; }

            [JsonPropertyName("logradouro")]
            public string? Street { get; set; }

            [JsonPropertyName("bairro")]
            public string? District { get; set; }

            [JsonPropertyName("localidade")]
            public string? City { get; set; }

            [JsonPropertyName("uf")]
            public string? State { get; set; }
        }

        // ViaCEP has answered "erro" both as a boolean and as the string "true".
        private sealed class FlexibleBoolConverter : JsonConverter<bool>
        {
            public override bool Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
                reader.TokenType switch
                {
                    JsonTokenType.True => true,
                    JsonTokenType.String => string.Equals(reader.GetString(), "true", StringComparison.OrdinalIgnoreCase),
                    _ => false
                };

            public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options) =>
                writer.WriteBooleanValue(value);
        }
    }
}
