using System.Net;
using System.Net.Http.Json;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Services.AuditLog;
using Shouldly;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.MemberPinWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// <c>PUT</c> and <c>DELETE api/v1/members/{userId}/pin</c> on a real PostgreSQL database (plan 2026-11-26-member-pin,
/// T2), with the real delegation rules. Ana (Owner) and Maria (Admin with Members = Manage at Batel only) manage Bia,
/// a Waiter at Batel of Cantina da Nonna. Paolo belongs to Trattoria do Sol.
/// </summary>
public class MemberPinManageEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private readonly PostgresDatabaseFixture _postgres;

    public MemberPinManageEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private sealed record PinReply(Guid UserId, bool HasPin, DateTime? PinSetAt);

    [Fact]
    [Trait("Rule", "T213")]
    public async Task SetPin_OwnerSetsAWaitersPin_Returns200StoresTheFingerprintAndWritesOneAuditEntry()
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await client.PutAsJsonAsync(PinUrl(BiaId), new { pin = Pin });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the Owner may set any staff member's PIN");
        var reply = (await response.Content.ReadFromJsonAsync<PinReply>())!;
        reply.UserId.ShouldBe(BiaId, "the answer names the member whose PIN was set");
        reply.HasPin.ShouldBeTrue("the member now has a PIN");
        reply.PinSetAt.ShouldNotBeNull("the answer shows when the PIN was set");
        (await StoredPinAsync(factory, CantinaId, BiaId)).PinHash.ShouldNotBeNullOrEmpty("a fingerprint is stored");
        var entry = (await AuditEntriesAsync(factory, CantinaId, AuditActions.MemberPinChanged))
            .ShouldHaveSingleItem("one PIN change writes exactly one audit entry");
        entry.EntityId.ShouldBe(BiaId, "the entry names the member whose PIN changed, not the caller");
    }

    [Fact]
    [Trait("Rule", "T214")]
    public async Task SetPin_AdminWithMembersManageAtTheOnlyLocationOfTheMember_Returns200()
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        var client = factory.ClientFor(MariaId, CantinaId);

        // Act
        var response = await client.PutAsJsonAsync(PinUrl(BiaId), new { pin = Pin });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "Members = Manage at every location the member works at is enough");
        (await StoredPinAsync(factory, CantinaId, BiaId)).PinHash.ShouldNotBeNullOrEmpty("the PIN is stored");
    }

    [Fact]
    [Trait("Rule", "T215")]
    public async Task ClearPin_OwnerClearsAWaitersPin_Returns200WithNoPinAndWritesOneAuditEntry()
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        await HavePinAsync(factory, CantinaId, BiaId);
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await client.DeleteAsync(PinUrl(BiaId));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "a manager may clear a staff member's PIN");
        var reply = (await response.Content.ReadFromJsonAsync<PinReply>())!;
        reply.HasPin.ShouldBeFalse("the member has no PIN any more");
        reply.PinSetAt.ShouldBeNull("there is no time to show once the PIN is cleared");
        var stored = await StoredPinAsync(factory, CantinaId, BiaId);
        stored.PinHash.ShouldBeNull("the fingerprint is removed");
        stored.PinSetAt.ShouldBeNull("the time is removed");
        var entry = (await AuditEntriesAsync(factory, CantinaId, AuditActions.MemberPinChanged))
            .ShouldHaveSingleItem("clearing a PIN writes exactly one audit entry");
        entry.EntityId.ShouldBe(BiaId, "the entry names the member whose PIN was cleared");
    }

    [Fact]
    [Trait("Rule", "T201")]
    public async Task SetPin_StraightRunPin_ReturnsBadRequestOnPinAndKeepsThePin()
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        await HavePinAsync(factory, CantinaId, BiaId);
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var response = await client.PutAsJsonAsync(PinUrl(BiaId), new { pin = "1234" });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, "the rule is the same when a manager sets the PIN");
        (await StoredPinAsync(factory, CantinaId, BiaId)).PinHash.ShouldBe(SeededFingerprint, "a refused PIN leaves the stored one as it was");
    }

    [Theory]
    [InlineData("Manager", "PUT")]
    [InlineData("Manager", "DELETE")]
    [InlineData("Cashier", "PUT")]
    [InlineData("Cashier", "DELETE")]
    [InlineData("Waiter", "PUT")]
    [InlineData("Waiter", "DELETE")]
    [InlineData("Kitchen", "PUT")]
    [InlineData("Kitchen", "DELETE")]
    [Trait("Rule", "T208")]
    public async Task Pin_CallerWithoutMembersManage_ReturnsForbiddenAndKeepsThePin(string callerRole, string method)
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        await HavePinAsync(factory, CantinaId, BiaId);
        var client = factory.ClientFor(CallerOf(callerRole), CantinaId);

        // Act
        var response = await SendAsync(client, method, BiaId, Pin);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "only whoever may change a member's access may set or clear their PIN");
        (await StoredPinAsync(factory, CantinaId, BiaId)).PinHash.ShouldBe(SeededFingerprint, "a refused change leaves the PIN as it was");
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    [Trait("Rule", "T209")]
    public async Task Pin_AdminLacksMembersManageAtOneOfTheMembersLocations_ReturnsForbiddenAndKeepsThePin(string method)
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        await factory.GrantAsync(BiaId, CantinaId, MercadoId, WaiterLevels);
        await HavePinAsync(factory, CantinaId, BiaId);
        var client = factory.ClientFor(MariaId, CantinaId);

        // Act
        var response = await SendAsync(client, method, BiaId, Pin);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "Members = Manage is needed at every location the member works at, and Maria lacks it at Mercado Municipal");
        (await StoredPinAsync(factory, CantinaId, BiaId)).PinHash.ShouldBe(SeededFingerprint, "a refused change leaves the PIN as it was");
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    [Trait("Rule", "T210")]
    public async Task Pin_TargetIsTheOwner_ReturnsForbiddenAndStoresNothing(string method)
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        var client = factory.ClientFor(MariaId, CantinaId);

        // Act
        var response = await SendAsync(client, method, AnaId, Pin);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "nobody sets a PIN for the Owner, who holds unrestricted access");
        (await StoredPinAsync(factory, CantinaId, AnaId)).PinHash.ShouldBeNull("the Owner holds no PIN");
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    [Trait("Rule", "T211")]
    public async Task Pin_ManagerTargetsHerself_ReturnsForbiddenAndKeepsThePin(string method)
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        await HavePinAsync(factory, CantinaId, MariaId);
        var client = factory.ClientFor(MariaId, CantinaId);

        // Act
        var response = await SendAsync(client, method, MariaId, Pin);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "a member changes their own PIN only through the own-PIN route, which needs their password");
        (await StoredPinAsync(factory, CantinaId, MariaId)).PinHash.ShouldBe(SeededFingerprint, "a refused change leaves the PIN as it was");
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    [Trait("Rule", "T212")]
    public async Task Pin_MemberOfAnotherOrganization_AnswersLikeAMissingUserAndKeepsTheirPin(string method)
    {
        // Arrange
        await using var factory = await CreatePinFactoryAsync(_postgres);
        await HavePinAsync(factory, TrattoriaId, PaoloId);
        var client = factory.ClientFor(AnaId, CantinaId);

        // Act
        var otherOrganization = await SendAsync(client, method, PaoloId, Pin);
        var missing = await SendAsync(client, method, Guid.Parse("99999999-9999-4999-8999-999999999999"), Pin);

        // Assert
        otherOrganization.StatusCode.ShouldBe(HttpStatusCode.NotFound, "another organization's member is answered as if they did not exist");
        (await LocalizedResponses.CodeAsync(otherOrganization)).ShouldBe(await LocalizedResponses.CodeAsync(missing),
            "the code is the same as for a missing user, so nobody can tell the member exists");
        (await StoredPinAsync(factory, TrattoriaId, PaoloId)).PinHash.ShouldBe(SeededFingerprint, "the other organization's member keeps their PIN");
    }
}
