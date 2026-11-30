using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using Shouldly;

namespace RestaurantManagement.Web.Tests;

/// <summary>Body and rate limit rules of <c>POST api/v1/invitations/preview</c> (no database needed).</summary>
public class InvitationPreviewLimitsEndpointTests
{
    private const string PreviewUrl = "/api/v1/invitations/preview";

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(201)]
    [Trait("Rule", "T181")]
    public async Task Preview_TokenMissingEmptyOrOver200Characters_ReturnsBadRequestOnToken(int? tokenLength)
    {
        // Arrange
        using var factory = new AuthApiFactory();
        var client = factory.CreateClient();
        string? token = tokenLength is null ? null : new string('A', tokenLength.Value);

        // Act
        var response = await client.PostAsJsonAsync(PreviewUrl, new { token });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, "a missing, empty or over 200 character token is refused");
        (await response.Content.ReadAsStringAsync()).ShouldContain("oken", Case.Insensitive, "the error names the token field");
    }

    [Fact]
    [Trait("Rule", "T182")]
    public async Task Preview_MoreRequestsThanTheVerifyLimit_ReturnsTooManyRequests()
    {
        // Arrange
        using var factory = new AuthApiFactory().WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AuthRateLimit:Verify:PermitLimit"] = "1",
                ["AuthRateLimit:Verify:WindowSeconds"] = "600"
            })));
        var client = factory.CreateClient();
        await client.PostAsJsonAsync(PreviewUrl, new { token = "invalid" });

        // Act
        var second = await client.PostAsJsonAsync(PreviewUrl, new { token = "invalid" });

        // Assert
        second.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests, "the public preview is limited per address like accepting");
    }
}
