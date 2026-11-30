using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RestaurantManagement.Modules.Identity.Data;
using Shouldly;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;
using static RestaurantManagement.Web.Tests.MemberPinWebSupport;
using static RestaurantManagement.Web.Tests.PinSignInWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// Wrong PINs sent in parallel on a real PostgreSQL database (plan 2026-11-26-pin-sign-in, T2). The attempt is reserved with one
/// conditional UPDATE before the PIN is checked, so a burst gets at most the lock limit of checks. Only the member limit (5) is
/// covered here: the tablet limit uses the same reservation.
/// </summary>
public class PinSignInBurstTests : IClassFixture<PostgresDatabaseFixture>
{
    private const int BurstSize = 28;
    private const int MemberLimit = 5;

    private readonly PostgresDatabaseFixture _postgres;

    public PinSignInBurstTests(PostgresDatabaseFixture postgres) => _postgres = postgres;

    [Fact]
    [Trait("Rule", "T298")]
    public async Task Login_ParallelWrongPinsOfOneMember_CheckNoMoreThanTheLimitAndLockTheMember()
    {
        // Arrange
        var (factory, app, tablet, _) = await CreatePinSignInFactoryAsync(_postgres);
        await using var _ = factory;

        // Act
        var answers = await Task.WhenAll(Enumerable.Range(0, BurstSize).Select(_ => LoginAsync(app, tablet.Token, DaviId, WrongPin)));
        var right = await LoginAsync(app, tablet.Token, DaviId, Pin);

        // Assert
        answers.ShouldAllBe(a => a.StatusCode == HttpStatusCode.Unauthorized, "every wrong PIN of the burst is refused");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var member = await db.OrganizationMembers.AsNoTracking().SingleAsync(m => m.UserId == DaviId && m.OrganizationId == CantinaId);
        var device = await db.Devices.AsNoTracking().SingleAsync(d => d.Id == tablet.Id);
        member.PinLockedUntil.ShouldNotBeNull("the member ends locked after the burst");
        member.FailedPinCount.ShouldBe(0, "no attempt past the limit was counted: the lock holds and starts no new count");
        device.PinFailureCount.ShouldBe(MemberLimit, "only the lock limit of wrong PINs were checked; the other attempts were refused unchecked");
        right.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, "the right PIN is refused once the burst has locked the member");
    }
}
