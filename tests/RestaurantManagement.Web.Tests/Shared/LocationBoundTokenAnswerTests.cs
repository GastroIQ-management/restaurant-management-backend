using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using RestaurantManagement.Shared.Options;
using Shouldly;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// A token whose location claim is not an ID is rejected exactly like a forged one: same status and
/// same error code, so the body never says why.
/// </summary>
public class LocationBoundTokenAnswerTests : IClassFixture<PostgresDatabaseFixture>
{
    private static readonly Guid AnaId = Guid.Parse("11111111-aaaa-4aaa-8aaa-00000000000a");
    private static readonly Guid CantinaId = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");

    private readonly PostgresDatabaseFixture _postgres;

    public LocationBoundTokenAnswerTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    [Fact]
    [Trait("Rule", "SH177")]
    public async Task GetMenus_LocationClaimThatIsNotAnId_AnswersLikeAForgedToken()
    {
        // Arrange
        await using var factory = await TenantApiFactory.CreateAsync(_postgres);
        var jwt = factory.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
        var forged = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(jwt.Issuer, jwt.Audience,
            new[] { new Claim(ClaimTypes.NameIdentifier, AnaId.ToString()) },
            expires: DateTime.UtcNow.AddMinutes(15),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes("another-restaurant-signing-key-of-at-least-32-bytes")), SecurityAlgorithms.HmacSha256)));
        var malformed = TestAccessTokens.CreateBoundToLocation(factory.Services, AnaId, CantinaId, "batel");

        // Act
        var forgedResponse = await GetMenusAsync(factory, forged);
        var malformedResponse = await GetMenusAsync(factory, malformed);

        // Assert
        forgedResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "a forged token is rejected with 401");
        malformedResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "a malformed location claim is rejected with 401");
        (await LocalizedResponses.CodeAsync(forgedResponse)).ShouldBe("auth.invalid_token", "a forged token answers with the invalid token code");
        (await LocalizedResponses.CodeAsync(malformedResponse)).ShouldBe("auth.invalid_token", "a malformed location claim answers with the same code as a forged token, so the body never says why");
    }

    private static Task<HttpResponseMessage> GetMenusAsync(TenantApiFactory factory, string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client.GetAsync("/api/v1/menus");
    }
}
