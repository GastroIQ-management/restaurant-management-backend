using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using RestaurantManagement.Modules.Organization.Entities;
using RestaurantManagement.Modules.Organization.Services.Organizations;
using RestaurantManagement.Shared;
using RestaurantManagement.Shared.Auth;
using RestaurantManagement.Shared.Data.Tenancy;
using RestaurantManagement.Shared.Services.AuditLog;
using RestaurantManagement.Shared.Utils.Exceptions;
using Shouldly;
using Xunit;

namespace RestaurantManagement.Modules.Organization.Tests
{
    /// <summary>
    /// The Owner of Cantina da Nonna records that onboarding is finished: the time is stored once on the
    /// organization and one audit entry is written. Ana is the Owner; Joao is an Admin with Locations Manage
    /// at every location (Batel is the only one).
    /// </summary>
    public class OnboardingServiceTests
    {
        private static readonly Guid AnaId = Guid.Parse("11111111-aaaa-4aaa-8aaa-00000000000a");
        private static readonly Guid CantinaId = Guid.Parse("a1a1a1a1-0000-4000-8000-000000000001");
        private static readonly Guid BatelId = Guid.Parse("44444444-dddd-4ddd-8ddd-000000000001");
        private static readonly DateTime Now = new(2026, 11, 26, 14, 30, 0, DateTimeKind.Utc);
        private static readonly DateTime FirstCompletion = new(2026, 11, 20, 9, 15, 0, DateTimeKind.Utc);

        private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => now;
        }

        private static async Task SeedCantinaAsync(OrganizationTestDatabase database, DateTime? completedAt = null)
        {
            using var context = database.CreateContext();
            context.Organizations.Add(new Entities.Organization
            {
                Id = CantinaId,
                Name = "Cantina da Nonna",
                Currency = Currency.BRL,
                OnboardingCompletedAt = completedAt,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            context.OrganizationSettings.Add(new OrganizationSettings
            {
                Id = Guid.Parse("88888888-0000-4000-8000-000000000001"),
                OrganizationId = CantinaId,
                ServiceChargeRate = 10m,
                DiscountApprovalLimit = 5m,
                BusinessDayCutoff = new TimeOnly(4, 0),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            await context.SaveChangesAsync();
        }

        private static OnboardingService CreateSut(
            OrganizationTestDatabase database, ITenantContext tenant, string role, IAuditLog auditLog,
            ILogger<OnboardingService>? logger = null)
        {
            var grid = role == "Owner"
                ? TestAccess.OwnerGrid
                : TestAccess.Grid((BatelId, AccessModule.Locations, AccessLevel.Manage));
            return new OnboardingService(database.CreateContext(tenant), TestAccess.Guard(AnaId, CantinaId, grid, BatelId), tenant,
                TestLocalizer.Create(), logger ?? Substitute.For<ILogger<OnboardingService>>(), auditLog, new FixedTimeProvider(Now));
        }

        private static async Task<DateTime?> StoredCompletionAsync(OrganizationTestDatabase database)
        {
            using var context = database.CreateContext(TestTenant.Of(CantinaId));
            return (await context.Organizations.SingleAsync()).OnboardingCompletedAt;
        }

        // Scenario 1
        [Fact]
        [Trait("Rule", "OR102")]
        public async Task CompleteOnboardingAsync_OwnerFirstTime_StoresServerTimeAndReturnsIt()
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            await SeedCantinaAsync(database);
            var sut = CreateSut(database, TestTenant.Of(CantinaId), "Owner", Substitute.For<IAuditLog>());

            // Act
            var response = await sut.CompleteOnboardingAsync(AnaId);

            // Assert
            response.Id.ShouldBe(CantinaId);
            response.OnboardingCompletedAt.ShouldBe(Now, "the answer carries the time the Owner finished onboarding");
            (await StoredCompletionAsync(database)).ShouldBe(Now, "the completion time is the server time and is stored on the organization");
        }

        // Scenario 2
        [Fact]
        [Trait("Rule", "OR102")]
        public async Task CompleteOnboardingAsync_OwnerFirstTime_RecordsOneOnboardingCompletedEntry()
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            await SeedCantinaAsync(database);
            var auditLog = Substitute.For<IAuditLog>();
            var sut = CreateSut(database, TestTenant.Of(CantinaId), "Owner", auditLog);

            // Act
            await sut.CompleteOnboardingAsync(AnaId);

            // Assert
            var call = auditLog.ReceivedCalls().ShouldHaveSingleItem("the first completion records exactly one audit entry");
            var entry = call.GetArguments()[0].ShouldBeOfType<AuditEntryDto>();
            entry.Action.ShouldBe(AuditActions.OrganizationOnboardingCompleted, "the entry says onboarding was completed");
            entry.EntityType.ShouldBe("Organization");
            entry.EntityId.ShouldBe(CantinaId, "the entry points at the organization");
            entry.Before.ShouldBeNull("nothing was recorded before the first completion");
            entry.After.ShouldNotBeNull("the entry keeps the completion time");
            JsonDocument.Parse(entry.After!).RootElement.GetProperty("onboardingCompletedAt").GetDateTime().ShouldBe(Now);
        }

        // Scenario 3
        [Fact]
        [Trait("Rule", "OR103")]
        public async Task CompleteOnboardingAsync_AlreadyCompleted_KeepsFirstTimeAndRecordsNothing()
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            await SeedCantinaAsync(database, FirstCompletion);
            var auditLog = Substitute.For<IAuditLog>();
            var sut = CreateSut(database, TestTenant.Of(CantinaId), "Owner", auditLog);

            // Act
            var response = await sut.CompleteOnboardingAsync(AnaId);

            // Assert
            response.OnboardingCompletedAt.ShouldBe(FirstCompletion, "completing again answers with the first time, not a new one");
            (await StoredCompletionAsync(database)).ShouldBe(FirstCompletion, "a repeat never moves the stored date");
            auditLog.ReceivedCalls().ShouldBeEmpty("a repeat writes no new audit entry");
        }

        // Scenario 4
        [Theory]
        [InlineData("Admin", true)]
        [InlineData("Owner", false)]
        [Trait("Rule", "OR104")]
        public async Task CompleteOnboardingAsync_NotTheOwnerOrNoOrganizationInToken_IsRefusedAndSetsNothing(string role, bool tokenHasOrganization)
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            await SeedCantinaAsync(database);
            var auditLog = Substitute.For<IAuditLog>();
            var sut = CreateSut(database, TestTenant.Of(tokenHasOrganization ? CantinaId : null), role, auditLog);

            // Act
            var complete = () => sut.CompleteOnboardingAsync(AnaId);

            // Assert
            (await Should.ThrowAsync<BusinessException>(complete)).StatusCode.ShouldBe(403, "only the Owner of the token organization may finish onboarding");
            (await StoredCompletionAsync(database)).ShouldBeNull("a refused completion sets nothing");
            auditLog.ReceivedCalls().ShouldBeEmpty("a refused completion is not recorded in the audit log");
        }

        // Scenario 5
        [Fact]
        [Trait("Rule", "OR105")]
        public async Task CompleteOnboardingAsync_RecordingFails_KeepsCompletionAndLogsError()
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            await SeedCantinaAsync(database);
            var auditLog = Substitute.For<IAuditLog>();
            auditLog.RecordAsync(Arg.Any<AuditEntryDto>(), Arg.Any<CancellationToken>())
                .ThrowsAsync(new InvalidOperationException("Audit log unavailable"));
            var logger = Substitute.For<ILogger<OnboardingService>>();
            var sut = CreateSut(database, TestTenant.Of(CantinaId), "Owner", auditLog, logger);

            // Act
            var response = await sut.CompleteOnboardingAsync(AnaId);

            // Assert
            auditLog.ReceivedCalls().ShouldHaveSingleItem("the audit entry is attempted once");
            response.OnboardingCompletedAt.ShouldBe(Now, "the completion is returned even when the audit entry cannot be recorded");
            (await StoredCompletionAsync(database)).ShouldBe(Now, "the completion is saved even when the audit entry cannot be recorded");
            logger.Received().Log(
                LogLevel.Error,
                Arg.Any<EventId>(),
                Arg.Any<object>(),
                Arg.Any<Exception>(),
                Arg.Any<Func<object, Exception?, string>>());
        }
    }
}
