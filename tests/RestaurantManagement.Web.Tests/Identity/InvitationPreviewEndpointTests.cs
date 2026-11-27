using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Entities.Invitations;
using Shouldly;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// <c>POST api/v1/invitations/preview</c> (public) on a real PostgreSQL database. Ana Silva (Owner of Cantina da
/// Nonna) invites Bruno as a Waiter at Batel; Tereza Silva (Owner of Trattoria do Sol) invites Carla as a Sommelier
/// at Centro; Rita has an account and belongs to Trattoria do Sol.
/// </summary>
public class InvitationPreviewEndpointTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string PreviewUrl = "/api/v1/invitations/preview";
    private const string CarlaEmail = "carla@exemplo.com.br";

    public enum LinkState { Expired, AlreadyUsed, Replaced, Cancelled, Unknown }

    private readonly PostgresDatabaseFixture _postgres;

    public InvitationPreviewEndpointTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    private static async Task<JsonNode> ReadAsync(HttpResponseMessage response)
        => JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

    /// <summary>The error body without the trace ID, which differs on every request.</summary>
    private static async Task<string> BodyWithoutTraceIdAsync(HttpResponseMessage response)
    {
        var body = (await ReadAsync(response)).AsObject();
        body.Remove("traceId");
        return body.ToJsonString();
    }

    private static async Task<Guid> InviteCarlaAsync(TenantApiFactory factory)
    {
        var response = await factory.ClientFor(TerezaId, TrattoriaId).PostAsJsonAsync("/api/v1/invitations",
            InviteBody(CarlaEmail, CentroId, new[] { "Sommelier" }));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<InvitationReply>())!.Id;
    }

    [Fact]
    [Trait("Rule", "T175")]
    [Trait("Rule", "W4")]
    public async Task Preview_OpenInvitationAndNoAccessToken_Returns200WithTheNamesTheAcceptScreenShows()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync(_postgres);
        await InviteAsync(factory, AnaId, BrunoEmail, BatelId, new[] { "Waiter" });
        var token = LatestTokenSentTo(factory, BrunoEmail);

        // Act
        var response = await factory.CreateClient().PostAsJsonAsync(PreviewUrl, new { token });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the invited person has no account or token yet, so the preview is public");
        var body = await ReadAsync(response);
        body["organizationName"]!.GetValue<string>().ShouldBe("Cantina da Nonna", "the screen names the organization");
        body["inviterName"]!.GetValue<string>().ShouldBe("Ana Silva", "the screen names who invites");
        body["email"]!.GetValue<string>().ShouldBe(BrunoEmail);
        body["expiresAt"].ShouldNotBeNull();
        var location = body["locations"]!.AsArray().ShouldHaveSingleItem();
        location!["name"]!.GetValue<string>().ShouldBe("Batel");
        location["roles"]!.AsArray().Select(r => r!.GetValue<string>()).ShouldBe(new[] { "Waiter" });
    }

    [Theory]
    [InlineData(LinkState.Expired)]
    [InlineData(LinkState.AlreadyUsed)]
    [InlineData(LinkState.Replaced)]
    [InlineData(LinkState.Cancelled)]
    [InlineData(LinkState.Unknown)]
    [Trait("Rule", "T176")]
    public async Task Preview_LinkExpiredUsedReplacedCancelledOrUnknown_Returns400WithTheSameBodyAsAnUnknownToken(LinkState state)
    {
        // Arrange
        await using var factory = await CreateFactoryAsync(_postgres);
        var invitationId = await InviteAsync(factory, AnaId, RitaEmail, BatelId, new[] { "Waiter" });
        var token = LatestTokenSentTo(factory, RitaEmail);
        switch (state)
        {
            case LinkState.Expired:
                await factory.InOrganizationAsync<IdentityDbContext, bool>(CantinaId, async db =>
                {
                    (await db.Set<OrganizationInvitation>().SingleAsync(i => i.Id == invitationId)).ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
                    await db.SaveChangesAsync();
                    return true;
                });
                break;
            case LinkState.AlreadyUsed:
                (await factory.ClientFor(RitaId, null).PostAsJsonAsync("/api/v1/invitations/accept", new { token })).EnsureSuccessStatusCode();
                break;
            case LinkState.Replaced:
                await InviteAsync(factory, AnaId, RitaEmail, BatelId, new[] { "Cashier" });
                break;
            case LinkState.Cancelled:
                (await factory.ClientFor(AnaId, CantinaId).DeleteAsync($"/api/v1/invitations/{invitationId}")).EnsureSuccessStatusCode();
                break;
        }
        var client = factory.CreateClient();
        var unknown = await client.PostAsJsonAsync(PreviewUrl, new { token = "token-que-nunca-foi-emitido" });

        // Act
        var response = await client.PostAsJsonAsync(PreviewUrl, new { token = state == LinkState.Unknown ? "token-que-nunca-foi-emitido" : token });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, "a link that is not open is refused");
        (await ReadAsync(response))["code"]!.GetValue<string>().ShouldBe("invitation.link_invalid", "the code is the same as when accepting");
        (await BodyWithoutTraceIdAsync(response)).ShouldBe(await BodyWithoutTraceIdAsync(unknown),
            "the answer never tells whether the link expired, was used, replaced, cancelled or never existed");
    }

    [Fact]
    [Trait("Rule", "T177")]
    public async Task Preview_OpenInvitation_BodyHoldsOnlyTheNamedFieldsAndNoIdOrToken()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync(_postgres);
        var invitationId = await InviteAsync(factory, AnaId, BrunoEmail, BatelId, new[] { "Waiter" });
        var token = LatestTokenSentTo(factory, BrunoEmail);

        // Act
        var response = await factory.CreateClient().PostAsJsonAsync(PreviewUrl, new { token });

        // Assert
        var raw = await response.Content.ReadAsStringAsync();
        var body = JsonNode.Parse(raw)!.AsObject();
        body.Select(p => p.Key).ShouldBe(new[] { "organizationName", "inviterName", "email", "expiresAt", "locations" }, ignoreOrder: true,
            "the answer carries names, address and expiry only");
        body["locations"]!.AsArray().Single()!.AsObject().Select(p => p.Key).ShouldBe(new[] { "name", "roles" }, ignoreOrder: true,
            "a location carries its name and role names only");
        raw.ShouldNotContain(token, Case.Sensitive, "the answer never repeats the one-time token");
        raw.ShouldNotContain(invitationId.ToString(), Case.Insensitive, "the answer holds no invitation ID");
        raw.ShouldNotContain(CantinaId.ToString(), Case.Insensitive, "the answer holds no organization ID");
        raw.ShouldNotContain(BatelId.ToString(), Case.Insensitive, "the answer holds no location ID");
        raw.ShouldNotContain(AnaId.ToString(), Case.Insensitive, "the answer holds no user ID");
    }

    [Fact]
    [Trait("Rule", "T178")]
    public async Task Preview_InvitationsInTwoOrganizations_EachTokenShowsOnlyItsOwnOrganizationInviterAndLocations()
    {
        // Arrange
        await using var factory = await CreateFactoryAsync(_postgres);
        await InviteAsync(factory, AnaId, BrunoEmail, BatelId, new[] { "Waiter" });
        var cantinaToken = LatestTokenSentTo(factory, BrunoEmail);
        await InviteCarlaAsync(factory);
        var trattoriaToken = LatestTokenSentTo(factory, CarlaEmail);
        var client = factory.CreateClient();

        // Act
        var cantinaResponse = await client.PostAsJsonAsync(PreviewUrl, new { token = cantinaToken });
        var trattoriaResponse = await client.PostAsJsonAsync(PreviewUrl, new { token = trattoriaToken });

        // Assert
        cantinaResponse.StatusCode.ShouldBe(HttpStatusCode.OK, "an open Cantina link is previewed");
        trattoriaResponse.StatusCode.ShouldBe(HttpStatusCode.OK, "an open Trattoria link is previewed");
        var cantina = await ReadAsync(cantinaResponse);
        var trattoria = await ReadAsync(trattoriaResponse);
        cantina["organizationName"]!.GetValue<string>().ShouldBe("Cantina da Nonna", "a Cantina token shows Cantina");
        cantina["inviterName"]!.GetValue<string>().ShouldBe("Ana Silva");
        cantina["locations"]!.AsArray().Select(l => l!["name"]!.GetValue<string>()).ShouldBe(new[] { "Batel" },
            "a Cantina token shows no location of Trattoria");
        trattoria["organizationName"]!.GetValue<string>().ShouldBe("Trattoria do Sol", "a Trattoria token shows Trattoria");
        trattoria["inviterName"]!.GetValue<string>().ShouldBe("Tereza Silva");
        trattoria["locations"]!.AsArray().Select(l => l!["name"]!.GetValue<string>()).ShouldBe(new[] { "Centro" },
            "a Trattoria token shows no location of Cantina");
        trattoria["locations"]![0]!["roles"]!.AsArray().Select(r => r!.GetValue<string>()).ShouldBe(new[] { "Sommelier" });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Rule", "T179")]
    public async Task Preview_SignedInMemberOfAnotherOrganization_GetsTheSameAnswerAsAnAnonymousCaller(bool openLink)
    {
        // Arrange
        await using var factory = await CreateFactoryAsync(_postgres);
        await InviteAsync(factory, AnaId, BrunoEmail, BatelId, new[] { "Waiter" });
        var token = openLink ? LatestTokenSentTo(factory, BrunoEmail) : "token-que-nunca-foi-emitido";

        // Act
        var anonymous = await factory.CreateClient().PostAsJsonAsync(PreviewUrl, new { token });
        var member = await factory.ClientFor(RitaId, TrattoriaId).PostAsJsonAsync(PreviewUrl, new { token });

        // Assert
        member.StatusCode.ShouldBe(anonymous.StatusCode, "who is signed in changes neither the status");
        (await BodyWithoutTraceIdAsync(member)).ShouldBe(await BodyWithoutTraceIdAsync(anonymous),
            "nor the body: a member of another organization sees what any caller sees");
    }
}
