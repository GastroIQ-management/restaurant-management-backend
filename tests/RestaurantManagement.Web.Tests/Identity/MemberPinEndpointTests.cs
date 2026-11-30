using System.Net;
using System.Net.Http.Json;
using RestaurantManagement.Shared.Services.AuditLog;
using Shouldly;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.MemberPinWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// <c>PUT api/v1/members/me/pin</c> on a real PostgreSQL database (plan 2026-11-26-member-pin, T1). Bia (Waiter at
/// Batel of Cantina da Nonna) sets her own PIN; Ana is the Owner. The user comes only from the token.
/// </summary>
public class MemberPinEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private readonly PostgresDatabaseFixture _postgres;

    public MemberPinEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private sealed record PinReply(Guid UserId, bool HasPin, DateTime? PinSetAt);

    [Fact]
    [Trait("Rule", "T198")]
    public async Task SetOwnPin_WrongCurrentPassword_ReturnsUnauthorizedAndKeepsThePin()
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        await HavePinAsync(factory, CantinaId, BiaId);
        var client = factory.ClientFor(BiaId, CantinaId);

        // Act
        var response = await client.PutAsJsonAsync(OwnPinUrl, new { pin = Pin, currentPassword = "Errada@Senha2026" });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "a wrong current password is refused");
        (await StoredPinAsync(factory, CantinaId, BiaId)).PinHash.ShouldBe(SeededFingerprint, "the PIN is unchanged after a wrong password");
    }

    [Fact]
    [Trait("Rule", "T199")]
    public async Task SetOwnPin_Owner_ReturnsForbiddenWithTheOwnerCodeAndStoresNothing()
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await client.PutAsJsonAsync(OwnPinUrl, new { pin = Pin, currentPassword = Password });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "a 4-digit code must never unlock the Owner's unrestricted access");
        (await LocalizedResponses.CodeAsync(response)).ShouldBe("pin.not_allowed_for_owner", "the refusal names why");
        (await StoredPinAsync(factory, CantinaId, AnaId)).PinHash.ShouldBeNull("the Owner holds no PIN");
    }

    [Fact]
    [Trait("Rule", "T200")]
    public async Task SetOwnPin_NoOrganizationInTheToken_ReturnsForbiddenAndStoresNothing()
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        var client = factory.ClientFor(BiaId, organizationId: null);

        // Act
        var response = await client.PutAsJsonAsync(OwnPinUrl, new { pin = Pin, currentPassword = Password });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "a PIN belongs to a membership, so an organization is required");
        (await StoredPinAsync(factory, CantinaId, BiaId)).PinHash.ShouldBeNull("nothing is stored without an organization");
    }

    [Theory]
    [InlineData("1111")]
    [InlineData("1234")]
    [InlineData("12345")]
    [InlineData("12a4")]
    [InlineData(null)]
    [Trait("Rule", "T201")]
    public async Task SetOwnPin_WeakOrMalformedPin_ReturnsBadRequestOnPinAndKeepsThePin(string? pin)
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        await HavePinAsync(factory, CantinaId, BiaId);
        var client = factory.ClientFor(BiaId, CantinaId);

        // Act
        var response = await client.PutAsJsonAsync(OwnPinUrl, new { pin, currentPassword = Password });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, "a PIN that is not 4 digits, all equal or a straight run is refused");
        (await LocalizedResponses.FieldErrorsAsync(response, "Pin")).ShouldNotBeEmpty("the answer names the Pin field");
        (await StoredPinAsync(factory, CantinaId, BiaId)).PinHash.ShouldBe(SeededFingerprint, "a refused PIN leaves the stored one as it was");
    }

    [Fact]
    [Trait("Rule", "T201")]
    public async Task SetOwnPin_WeakPinInPortugueseAndEnglish_AnswersInTheRequestedLanguage()
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        var client = factory.ClientFor(BiaId, CantinaId);
        var body = new { pin = "1111", currentPassword = Password };

        // Act
        var portuguese = await client.SendAsync(LocalizedResponses.Request("PUT", OwnPinUrl, "pt-BR", body));
        var english = await client.SendAsync(LocalizedResponses.Request("PUT", OwnPinUrl, "en", body));

        // Assert
        var inPortuguese = await LocalizedResponses.FieldErrorsAsync(portuguese, "Pin");
        var inEnglish = await LocalizedResponses.FieldErrorsAsync(english, "Pin");
        inPortuguese.ShouldNotBeEmpty("the Portuguese answer names the Pin field");
        inPortuguese.ShouldNotBe(inEnglish, "the PIN error is translated, not one fixed text");
    }

    [Fact]
    [Trait("Rule", "T202")]
    public async Task SetOwnPin_ValidPinAndPassword_Returns200WithHasPinAndTimeAndStoresTheFingerprint()
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        var client = factory.ClientFor(BiaId, CantinaId);

        // Act
        var response = await client.PutAsJsonAsync(OwnPinUrl, new { pin = Pin, currentPassword = Password });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "a member may set their own PIN with their current password");
        var reply = (await response.Content.ReadFromJsonAsync<PinReply>())!;
        reply.UserId.ShouldBe(BiaId, "the PIN is the caller's, taken from the token");
        reply.HasPin.ShouldBeTrue("the answer says the member now has a PIN");
        reply.PinSetAt.ShouldNotBeNull("the answer shows when the PIN was set");
        (await StoredPinAsync(factory, CantinaId, BiaId)).PinHash.ShouldNotBeNullOrEmpty("a fingerprint is stored for the membership");
    }

    [Fact]
    [Trait("Rule", "T203")]
    public async Task SetOwnPin_ValidPin_ReadablePinIsNeverInTheAnswerTheDatabaseOrTheAuditLog()
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        var client = factory.ClientFor(BiaId, CantinaId);

        // Act
        var response = await client.PutAsJsonAsync(OwnPinUrl, new { pin = Pin, currentPassword = Password });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the PIN is set");
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(Pin, customMessage: "the answer never repeats the PIN");
        var stored = await StoredPinAsync(factory, CantinaId, BiaId);
        stored.PinHash.ShouldNotBeNullOrEmpty("a fingerprint is stored");
        stored.PinHash.ShouldNotBe(Pin, "the database holds a fingerprint, never the readable PIN");
        var entries = await AuditEntriesAsync(factory, CantinaId, AuditActions.MemberPinChanged);
        var entry = entries.ShouldHaveSingleItem("one PIN change writes exactly one audit entry");
        entry.EntityId.ShouldBe(BiaId, "the entry names the member");
        $"{entry.Before}{entry.After}{entry.Reason}".ShouldNotContain(Pin, customMessage: "the audit entry never holds the PIN");
    }

    [Theory]
    [InlineData("PUT", "me")]
    [InlineData("PUT", "member")]
    [InlineData("DELETE", "member")]
    [Trait("Rule", "T205")]
    public async Task PinRoutes_NoAccessToken_ReturnUnauthorized(string method, string target)
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        var client = factory.CreateClient();
        var url = target == "me" ? OwnPinUrl : PinUrl(BiaId);
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method == "PUT")
            request.Content = JsonContent.Create(new { pin = Pin, currentPassword = Password });

        // Act
        var response = await client.SendAsync(request);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "a PIN is never set or cleared without signing in");
    }
}
