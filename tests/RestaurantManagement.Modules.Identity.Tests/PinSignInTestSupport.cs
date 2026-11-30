using Microsoft.Extensions.Options;
using NSubstitute;
using RestaurantManagement.Modules.Identity.Entities.Devices;
using RestaurantManagement.Modules.Identity.Entities.Members;
using RestaurantManagement.Modules.Identity.Entities.Users;
using RestaurantManagement.Modules.Identity.Models.Pins;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Modules.Identity.Services.Invitations;
using RestaurantManagement.Modules.Identity.Services.Pins;
using RestaurantManagement.Modules.Identity.Services.Sessions;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Options;
using RestaurantManagement.Shared.Services.Organization;
using static RestaurantManagement.Modules.Identity.Tests.MemberAccessTestSupport;

namespace RestaurantManagement.Modules.Identity.Tests
{
    /// <summary>
    /// Shared setup of the PIN sign-in tests (plan 2026-11-26-pin-sign-in), on top of <see cref="MemberPinTestSupport.CreateDatabaseAsync"/>.
    /// Cantina da Nonna has two tablets at Batel (<see cref="BatelTabletToken"/>, <see cref="SecondBatelTabletToken"/>), one revoked tablet
    /// and nobody can sign in at Mercado Municipal but Maria. Six members sign in at Batel with <see cref="RightPin"/>: Bia Rocha, Caio Nunes,
    /// Davi Lima, Kaue Dias, Maria Souza and Nina Prado. Left out on purpose: Ana (Owner, has a stored PIN), Lia (no PIN), Leo (levels at
    /// Mercado only), Igor (deactivated) and Vera (unverified). Trattoria do Sol has a tablet at Centro; Paolo Souza signs in there, and
    /// Maria also belongs to Trattoria. The clock starts at <see cref="Start"/>.
    /// </summary>
    public static class PinSignInTestSupport
    {
        public const string RightPin = "4821";
        public const string WrongPin = "0000";
        public const string BatelTabletToken = "tablet-do-salao-batel-token-0001";
        public const string SecondBatelTabletToken = "tablet-da-cozinha-batel-token-0002";
        public const string RevokedTabletToken = "tablet-antigo-batel-token-0003";
        public const string CentroTabletToken = "tablet-do-salao-centro-token-0004";

        public static readonly DateTimeOffset Start = new(2026, 11, 26, 18, 0, 0, TimeSpan.Zero);
        public static readonly Guid BatelTabletId = Guid.Parse("66666666-ffff-4fff-8fff-000000000011");
        public static readonly Guid SecondBatelTabletId = Guid.Parse("66666666-ffff-4fff-8fff-000000000012");
        public static readonly Guid RevokedTabletId = Guid.Parse("66666666-ffff-4fff-8fff-000000000013");
        public static readonly Guid CentroTabletId = Guid.Parse("66666666-ffff-4fff-8fff-000000000014");

        // Members of Cantina who sign in at Batel (each also a constant string for [InlineData]).
        public const string BiaIdText = "77777777-aaaa-4aaa-8aaa-000000000001";
        public const string CaioIdText = "77777777-aaaa-4aaa-8aaa-000000000002";
        public const string DaviIdText = "77777777-aaaa-4aaa-8aaa-000000000003";
        public const string KaueIdText = "77777777-aaaa-4aaa-8aaa-000000000004";
        public const string NinaIdText = "77777777-aaaa-4aaa-8aaa-000000000005";
        public const string LiaIdText = "77777777-aaaa-4aaa-8aaa-000000000006";
        public const string LeoIdText = "77777777-aaaa-4aaa-8aaa-000000000007";
        public const string IgorIdText = "77777777-aaaa-4aaa-8aaa-000000000008";
        public const string VeraIdText = "77777777-aaaa-4aaa-8aaa-000000000009";
        public const string UnknownIdText = "77777777-aaaa-4aaa-8aaa-0000000000ff";

        public static readonly Guid BiaId = Guid.Parse(BiaIdText);
        public static readonly Guid CaioId = Guid.Parse(CaioIdText);
        public static readonly Guid DaviId = Guid.Parse(DaviIdText);
        public static readonly Guid KaueId = Guid.Parse(KaueIdText);
        public static readonly Guid NinaId = Guid.Parse(NinaIdText);

        /// <summary>The five members other than Maria, whose wrong PINs together can reach a tablet's limit with four each.</summary>
        public static readonly Guid[] FiveMembers = { BiaId, CaioId, DaviId, KaueId, NinaId };

        public static async Task<IdentityTestDatabase> CreatePinSignInDatabaseAsync()
        {
            var database = await MemberPinTestSupport.CreateDatabaseAsync();
            var hasher = TestVerificationCodeHasher.Create();
            using var context = database.CreateContext();
            var now = Start.UtcDateTime;

            AddStaff(context, hasher, BiaIdText, "Bia", "Rocha", RightPin, BatelId);
            AddStaff(context, hasher, CaioIdText, "Caio", "Nunes", RightPin, BatelId);
            AddStaff(context, hasher, DaviIdText, "Davi", "Lima", RightPin, BatelId);
            AddStaff(context, hasher, KaueIdText, "Kaue", "Dias", RightPin, BatelId);
            AddStaff(context, hasher, NinaIdText, "Nina", "Prado", RightPin, BatelId);
            AddStaff(context, hasher, LiaIdText, "Lia", "Alves", null, BatelId);
            AddStaff(context, hasher, LeoIdText, "Leo", "Maia", RightPin, MercadoId);
            AddStaff(context, hasher, IgorIdText, "Igor", "Costa", RightPin, BatelId, isActive: false);
            AddStaff(context, hasher, VeraIdText, "Vera", "Lopes", RightPin, BatelId, isVerified: false);
            await context.SaveChangesAsync();

            // Maria and Paolo sign in with a PIN too; Maria works at Batel and Mercado in Cantina and at Centro in Trattoria.
            foreach (var member in context.Set<OrganizationMember>().Where(m => m.UserId == MariaId || m.UserId == PaoloId || m.UserId == AnaId).ToList())
            {
                member.PinHash = hasher.ComputeHash(member.Id, RightPin);
                member.PinSetAt = now;
            }

            context.Set<MemberLocationLevel>().AddRange(
                Level(CantinaId, MariaId, BatelId), Level(TrattoriaId, MariaId, TrattoriaCentroId), Level(TrattoriaId, PaoloId, TrattoriaCentroId));
            context.Set<Device>().AddRange(
                Tablet(CantinaId, BatelTabletId, BatelId, BatelTabletToken, revoked: false),
                Tablet(CantinaId, SecondBatelTabletId, BatelId, SecondBatelTabletToken, revoked: false),
                Tablet(CantinaId, RevokedTabletId, BatelId, RevokedTabletToken, revoked: true),
                Tablet(TrattoriaId, CentroTabletId, TrattoriaCentroId, CentroTabletToken, revoked: false));
            await context.SaveChangesAsync();
            return database;
        }

        public static PinSignInService CreateService(
            IdentityTestDatabase database, TimeProvider clock, ISessionService? sessions = null, SecurityOptions? security = null)
        {
            var locations = Substitute.For<IOrganizationLookup>();
            locations.GetLocationAsync(BatelId).Returns(new LocationSummaryDto { Id = BatelId, OrganizationId = CantinaId, Name = "Batel" });
            locations.GetLocationAsync(MercadoId).Returns(new LocationSummaryDto { Id = MercadoId, OrganizationId = CantinaId, Name = "Mercado Municipal" });
            locations.GetLocationAsync(TrattoriaCentroId).Returns(new LocationSummaryDto { Id = TrattoriaCentroId, OrganizationId = TrattoriaId, Name = "Centro" });
            return new PinSignInService(database.CreateContext(), TestVerificationCodeHasher.Create(), sessions ?? SessionsStub(), locations,
                Options.Create(security ?? new SecurityOptions()), clock, TestLocalizer.Create());
        }

        /// <summary>A session service that answers every started PIN session with an empty result.</summary>
        public static ISessionService SessionsStub()
        {
            var sessions = Substitute.For<ISessionService>();
            sessions.StartPinSessionAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<ClientInfo>())
                .Returns(new SessionResult { Auth = new AuthResponse(), RefreshToken = "cGluLXNpZ24taW4tdGVzdC1yZWZyZXNoLXRva2Vu" });
            return sessions;
        }

        public static PinLoginRequest Login(Guid userId, string pin) => new() { UserId = userId, Pin = pin };

        /// <summary>Signs in with a wrong PIN <paramref name="times"/> times, swallowing each refusal.</summary>
        public static async Task WrongPinsAsync(PinSignInService sut, string deviceToken, Guid userId, int times)
        {
            for (var attempt = 0; attempt < times; attempt++)
                try
                {
                    await sut.LoginAsync(deviceToken, Login(userId, WrongPin), TestClients.KitchenTablet);
                }
                catch (Shared.Utils.Exceptions.BusinessException)
                {
                    // Each refusal is expected; only the count of attempts matters here.
                }
        }

        private static void AddStaff(
            Data.IdentityDbContext context, Services.Registration.IVerificationCodeHasher hasher, string id, string firstName, string lastName,
            string? pin, Guid locationId, bool isActive = true, bool isVerified = true)
        {
            var userId = Guid.Parse(id);
            var now = Start.UtcDateTime;
            context.Users.Add(new User
            {
                Id = userId,
                Email = $"{firstName.ToLowerInvariant()}@cantinadanonna.com.br",
                PasswordHash = "hash",
                FirstName = firstName,
                LastName = lastName,
                IsActive = isActive,
                IsVerified = isVerified
            });
            var member = TestMembers.Member(userId, CantinaId);
            member.PinHash = pin is null ? null : hasher.ComputeHash(member.Id, pin);
            member.PinSetAt = pin is null ? null : now;
            context.Set<OrganizationMember>().Add(member);
            context.Set<MemberLocationLevel>().Add(Level(CantinaId, userId, locationId));
        }

        private static MemberLocationLevel Level(Guid organizationId, Guid userId, Guid locationId) => new()
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            UserId = userId,
            LocationId = locationId,
            Module = AccessModule.Menus,
            Level = AccessLevel.Read,
            CreatedAt = Start.UtcDateTime,
            UpdatedAt = Start.UtcDateTime
        };

        private static Device Tablet(Guid organizationId, Guid id, Guid locationId, string token, bool revoked) => new()
        {
            Id = id,
            OrganizationId = organizationId,
            Name = "Tablet do salão",
            LocationId = locationId,
            TokenHash = InvitationTokens.Hash(token),
            EnrolledByUserId = AnaId,
            EnrolledAt = Start.UtcDateTime,
            RevokedAt = revoked ? Start.UtcDateTime : null,
            CreatedAt = Start.UtcDateTime,
            UpdatedAt = Start.UtcDateTime
        };
    }
}
