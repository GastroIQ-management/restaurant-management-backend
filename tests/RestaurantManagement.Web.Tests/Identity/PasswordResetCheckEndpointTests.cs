using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Entities.Passwords;
using RestaurantManagement.Modules.Identity.Entities.Users;
using RestaurantManagement.Modules.Identity.Services.Registration;
using Shouldly;
using Xunit;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// POST api/v1/auth/reset-password/check end to end on a real PostgreSQL database (plan T1): the real reset service,
/// no sign-in. Maria has asked for a reset code.
/// </summary>
public class PasswordResetCheckEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string CheckUrl = "/api/v1/auth/reset-password/check";
    private const string ResetUrl = "/api/v1/auth/reset-password";
    private const string MariaEmail = "maria@cantinadanonna.com.br";
    private const string NewPassword = "Nhoque@Batata2027";
    private const string Code = "482913";

    private static readonly Guid MariaId = Guid.Parse("11111111-aaaa-4aaa-8aaa-00000000000a");

    private readonly PostgresDatabaseFixture _postgres;

    public PasswordResetCheckEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    /// <summary>The real app on its own database with Maria and one open reset code.</summary>
    private static async Task SeedMariaWithCodeAsync(TenantApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        db.Users.Add(new User
        {
            Id = MariaId,
            Email = MariaEmail,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Massa@Fresca2026"),
            FirstName = "Maria",
            LastName = "Souza",
            IsVerified = true
        });
        db.PasswordResetCodes.Add(new PasswordResetCode
        {
            UserId = MariaId,
            CodeHash = scope.ServiceProvider.GetRequiredService<IVerificationCodeHasher>().ComputeHash(MariaId, Code),
            ExpiresAt = DateTime.UtcNow.AddMinutes(10)
        });
        await db.SaveChangesAsync();
    }

    // Scenario 15
    [Fact]
    [Trait("Rule", "P30")]
    public async Task CheckResetCode_ValidCodeAndNoSignIn_Returns200AndTheResetStillWorks()
    {
        // Arrange
        await using var factory = await TenantApiFactory.CreateAsync(_postgres);
        await SeedMariaWithCodeAsync(factory);
        var client = factory.CreateClient();

        // Act
        var check = await client.PostAsJsonAsync(CheckUrl, new { email = MariaEmail, code = Code });

        // Assert
        check.StatusCode.ShouldBe(HttpStatusCode.OK, "a correct code is confirmed without a sign-in");
        (await check.Content.ReadAsStringAsync()).ShouldNotContain(Code, customMessage: "the code must never be echoed back");
        var reset = await client.PostAsJsonAsync(ResetUrl, new { email = MariaEmail, code = Code, newPassword = NewPassword });
        reset.StatusCode.ShouldBe(HttpStatusCode.OK, "the code that passed the check still resets the password");
    }

    // Scenario 16
    [Fact]
    [Trait("Rule", "P32")]
    public async Task CheckResetCode_WrongCodeAndUnknownEmail_IdenticalUnauthorizedStatusAndBody()
    {
        // Arrange
        await using var factory = await TenantApiFactory.CreateAsync(_postgres);
        await SeedMariaWithCodeAsync(factory);
        var client = factory.CreateClient();
        var wrongCode = await client.PostAsJsonAsync(CheckUrl, new { email = MariaEmail, code = "000000" });

        // Act
        var unknownEmail = await client.PostAsJsonAsync(CheckUrl, new { email = "ninguem@cantinadanonna.com.br", code = Code });

        // Assert
        wrongCode.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "a wrong code is refused with a 401");
        unknownEmail.StatusCode.ShouldBe(wrongCode.StatusCode, "an unknown email must look exactly like a wrong code, so nobody can discover who has an account");
        (await BodyWithoutTraceIdAsync(unknownEmail)).ShouldBe(await BodyWithoutTraceIdAsync(wrongCode), "the body must not reveal whether the email has an account");
    }

    // Each answer carries its own traceId, so it is left out of the comparison
    private static async Task<string> BodyWithoutTraceIdAsync(HttpResponseMessage response)
    {
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
        body.Remove("traceId");
        return body.ToJsonString();
    }
}
