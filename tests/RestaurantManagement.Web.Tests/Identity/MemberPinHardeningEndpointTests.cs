using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Identity.Controllers;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Shared.Utils.Exceptions;
using RestaurantManagement.Shared.Data.Idempotency;
using RestaurantManagement.Shared.RateLimiting;
using RestaurantManagement.Shared.Services.Idempotency;
using Shouldly;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.MemberPinWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// Review fixes of plan 2026-11-26-member-pin: a member who works at no location, the password check of
/// <c>PUT me/pin</c> and the idempotency store, on a real PostgreSQL database.
/// </summary>
public class MemberPinHardeningEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private static readonly Guid LeoId = Guid.Parse("88888888-0000-4000-8000-0000000000a5");
    private static readonly Guid Key = Guid.Parse("01933b2e-7c10-7a55-9d3e-5b1f0c2a4e22");

    private readonly PostgresDatabaseFixture _postgres;

    public MemberPinHardeningEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private async Task<TenantApiFactory> CreateFactoryWithMemberAtNoLocationAsync()
    {
        var factory = await CreatePinFactoryAsync(_postgres);
        await factory.SeedUserAsync(LeoId, "leo@cantinadanonna.com.br", "Leo", TenantApiFactory.MemberOf(CantinaId));
        await HavePinAsync(factory, CantinaId, LeoId);
        return factory;
    }

    [Theory]
    [InlineData("PUT", "Waiter")]
    [InlineData("DELETE", "Waiter")]
    [InlineData("PUT", "Admin")]
    [InlineData("DELETE", "Admin")]
    [Trait("Rule", "T216")]
    public async Task Pin_MemberWorksAtNoLocationAndCallerIsNotTheOwner_ReturnsForbiddenAndKeepsThePin(string method, string role)
    {
        // Arrange
        await using var factory = await CreateFactoryWithMemberAtNoLocationAsync();
        var client = factory.ClientFor(role == "Admin" ? MariaId : DaviId, CantinaId);

        // Act
        var response = await SendAsync(client, method, LeoId, Pin);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "only the Owner may set or clear the PIN of a member who works at no location");
        (await LocalizedResponses.CodeAsync(response)).ShouldBe(ErrorCodes.AccessDenied.Value, "the refusal is the access-denied code");
        (await StoredPinAsync(factory, CantinaId, LeoId)).PinHash.ShouldBe(SeededFingerprint, "a refused change leaves the PIN as it was");
    }

    [Fact]
    [Trait("Rule", "T216")]
    public async Task Pin_MemberWorksAtNoLocationAndCallerIsTheOwner_ClearsThePin()
    {
        // Arrange
        await using var factory = await CreateFactoryWithMemberAtNoLocationAsync();
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await client.DeleteAsync(PinUrl(LeoId));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the Owner is unrestricted");
        (await StoredPinAsync(factory, CantinaId, LeoId)).PinHash.ShouldBeNull("the Owner cleared the PIN");
    }

    [Fact]
    [Trait("Rule", "T217")]
    public void SetOwnPin_CheckingThePassword_SharesTheChangePasswordRateLimit()
    {
        // Arrange
        var action = typeof(MembersController).GetMethod(nameof(MembersController.SetOwnPin))!;

        // Act
        var limit = action.GetCustomAttribute<EnableRateLimitingAttribute>();

        // Assert
        limit.ShouldNotBeNull("the route checks the current password, so a stolen token must not guess it without limit");
        limit.PolicyName.ShouldBe(AuthRateLimitPolicies.ChangePassword, "it uses the same per-IP limit as change-password");
    }

    [Theory]
    [InlineData("PUT", "me")]
    [InlineData("PUT", "member")]
    [InlineData("DELETE", "member")]
    [Trait("Rule", "T218")]
    public async Task Pin_RequestWithAnIdempotencyKey_StoresNoIdempotencyRow(string method, string route)
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        var client = factory.ClientFor(route == "me" ? BiaId : AnaId, CantinaId);
        var url = route == "me" ? OwnPinUrl : PinUrl(BiaId);
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method == "PUT")
            request.Content = route == "me" ? JsonContent.Create(new { pin = Pin, currentPassword = Password }) : JsonContent.Create(new { pin = Pin });
        request.Headers.Add(IdempotencyKeyFilter.HeaderName, Key.ToString());

        // Act
        var response = await client.SendAsync(request);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the change itself goes through");
        (await factory.InOrganizationAsync<IdentityDbContext, int>(CantinaId, db => db.Set<IdempotencyKey>().CountAsync()))
            .ShouldBe(0, "a PIN request is never stored, because its body hash would let the PIN be read back");
    }
}
