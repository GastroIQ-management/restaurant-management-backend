using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RestaurantManagement.Modules.Identity.Data;
using RestaurantManagement.Modules.Identity.Entities.Members;
using RestaurantManagement.Shared.Auth;
using static RestaurantManagement.Web.Tests.InvitationWebSupport;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// Extra world of the member PIN endpoint tests, on top of <see cref="InvitationWebSupport"/>: Ana (Owner), Bia (Waiter at
/// Batel) and Maria (Admin with Members = Manage at Batel only) know their password; Nina (Manager), Caio (Cashier),
/// Davi (Waiter) and Kaue (Kitchen) are members of Cantina da Nonna at Batel with their role's default levels.
/// </summary>
internal static class MemberPinWebSupport
{
    public const string Password = "Massa@Fresca2026";
    public const string Pin = "4821";
    public const string SeededFingerprint = "seeded-fingerprint";

    public static readonly Guid NinaId = Guid.Parse("88888888-0000-4000-8000-0000000000a1");
    public static readonly Guid CaioId = Guid.Parse("88888888-0000-4000-8000-0000000000a2");
    public static readonly Guid DaviId = Guid.Parse("88888888-0000-4000-8000-0000000000a3");
    public static readonly Guid KaueId = Guid.Parse("88888888-0000-4000-8000-0000000000a4");

    public static string PinUrl(Guid userId) => $"/api/v1/members/{userId}/pin";

    public const string OwnPinUrl = "/api/v1/members/me/pin";

    public static async Task<TenantApiFactory> CreatePinFactoryAsync(PostgresDatabaseFixture postgres)
    {
        var factory = await InvitationWebSupport.CreateFactoryAsync(postgres);
        await SeedStaffAsync(factory, NinaId, "nina@cantinadanonna.com.br", "Nina",
            (AccessModule.Locations, AccessLevel.Read), (AccessModule.Menus, AccessLevel.Manage), (AccessModule.Orders, AccessLevel.Read),
            (AccessModule.Kitchen, AccessLevel.Read), (AccessModule.Reports, AccessLevel.Manage));
        await SeedStaffAsync(factory, CaioId, "caio@cantinadanonna.com.br", "Caio", CashierLevels);
        await SeedStaffAsync(factory, DaviId, "davi@cantinadanonna.com.br", "Davi", WaiterLevels);
        await SeedStaffAsync(factory, KaueId, "kaue@cantinadanonna.com.br", "Kaue",
            (AccessModule.Locations, AccessLevel.Read), (AccessModule.Menus, AccessLevel.Read), (AccessModule.Orders, AccessLevel.Read),
            (AccessModule.Kitchen, AccessLevel.Manage));
        foreach (var userId in new[] { AnaId, BiaId, MariaId })
            await SetPasswordAsync(factory, userId);
        return factory;
    }

    public static Guid CallerOf(string role) => role switch
    {
        "Manager" => NinaId,
        "Cashier" => CaioId,
        "Waiter" => DaviId,
        _ => KaueId
    };

    private static async Task SeedStaffAsync(
        TenantApiFactory factory, Guid userId, string email, string firstName, params (AccessModule Module, AccessLevel Level)[] levels)
    {
        await factory.SeedUserAsync(userId, email, firstName, TenantApiFactory.MemberOf(CantinaId));
        await factory.GrantAsync(userId, CantinaId, BatelId, levels);
    }

    private static async Task SetPasswordAsync(TenantApiFactory factory, Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var user = await db.Users.SingleAsync(u => u.Id == userId);
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password);
        await db.SaveChangesAsync();
    }

    /// <summary>Gives a member a stored PIN directly, so a test can prove a refused change leaves it as it was.</summary>
    public static Task HavePinAsync(TenantApiFactory factory, Guid organizationId, Guid userId)
        => factory.InOrganizationAsync<IdentityDbContext, bool>(organizationId, async db =>
        {
            var member = await db.Set<OrganizationMember>().SingleAsync(m => m.UserId == userId);
            member.PinHash = SeededFingerprint;
            member.PinSetAt = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
            await db.SaveChangesAsync();
            return true;
        });

    /// <summary>The stored fingerprint and time of a member's PIN in an organization.</summary>
    public static Task<(string? PinHash, DateTime? PinSetAt)> StoredPinAsync(TenantApiFactory factory, Guid organizationId, Guid userId)
        => factory.InOrganizationAsync<IdentityDbContext, (string?, DateTime?)>(organizationId, async db =>
        {
            var member = await db.Set<OrganizationMember>().AsNoTracking().SingleAsync(m => m.UserId == userId);
            return (member.PinHash, member.PinSetAt);
        });

    public static Task<HttpResponseMessage> SendAsync(HttpClient client, string method, Guid userId, string pin)
        => method == "DELETE"
            ? client.DeleteAsync(PinUrl(userId))
            : client.PutAsJsonAsync(PinUrl(userId), new { pin });
}
