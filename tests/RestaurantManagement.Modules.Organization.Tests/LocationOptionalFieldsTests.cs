using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Logging;
using NSubstitute;
using RestaurantManagement.Modules.Organization.Entities;
using RestaurantManagement.Modules.Organization.Models;
using RestaurantManagement.Modules.Organization.Services.Locations;
using RestaurantManagement.Shared;
using RestaurantManagement.Shared.Services.AuditLog;
using Shouldly;
using Xunit;

namespace RestaurantManagement.Modules.Organization.Tests
{
    /// <summary>
    /// Location phone number and code are optional on create and edit. A create without a code gets
    /// the next free LOC number; an edit without a code keeps the stored one. Pizzaria Paulista runs
    /// stores in São Paulo; Cantina da Nonna is another organization.
    /// </summary>
    public class LocationOptionalFieldsTests
    {
        private static readonly DateTime CreationTime = new(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc);

        private static CreateLocationRequest CreateRequest(string? phoneNumber, string? code) => new()
        {
            Id = Guid.NewGuid(),
            Name = "Unidade Paulista",
            Address = "Av. Paulista, 1578",
            City = "São Paulo",
            State = "SP",
            PostalCode = "01310-200",
            Country = "Brasil",
            PhoneNumber = phoneNumber!,
            TimeZone = "America/Sao_Paulo",
            Code = code
        };

        private static EditLocationRequest EditRequest(string? phoneNumber, string? code) => new()
        {
            Name = "Unidade Paulista",
            Address = "Av. Paulista, 1578",
            City = "São Paulo",
            State = "SP",
            PostalCode = "01310-200",
            Country = "Brasil",
            PhoneNumber = phoneNumber!,
            TimeZone = "America/Sao_Paulo",
            Code = code
        };

        public static TheoryData<object> RequestsWithoutPhoneAndCode => new()
        {
            CreateRequest(null, null),
            EditRequest(null, null),
        };

        public static TheoryData<object> RequestsWithBadPhone => new()
        {
            CreateRequest("telefone da loja", "PAU"),
            CreateRequest("+55 11 3000-1000 ramal 2045", "PAU"),
            EditRequest("telefone da loja", "PAU"),
            EditRequest("+55 11 3000-1000 ramal 2045", "PAU"),
        };

        private static List<ValidationResult> Validate(object request)
        {
            var results = new List<ValidationResult>();
            Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
            return results;
        }

        private static async Task<Guid> SeedOrganizationAsync(OrganizationTestDatabase database, string name)
        {
            var organizationId = Guid.NewGuid();
            using var context = database.CreateContext();
            context.Organizations.Add(new Entities.Organization
            {
                Id = organizationId,
                Name = name,
                Currency = Currency.BRL,
                CreatedAt = CreationTime,
                UpdatedAt = CreationTime
            });
            await context.SaveChangesAsync();
            return organizationId;
        }

        private static async Task<Guid> SeedLocationAsync(OrganizationTestDatabase database, Guid organizationId, string code)
        {
            var locationId = Guid.NewGuid();
            using var context = database.CreateContext();
            context.Locations.Add(new Location
            {
                Id = locationId,
                OrganizationId = organizationId,
                Name = $"Unidade {code}",
                Address = "Av. Paulista, 1578",
                City = "São Paulo",
                State = "SP",
                PostalCode = "01310-200",
                Country = "Brasil",
                PhoneNumber = "+55 11 3000-1000",
                Status = LocationStatus.Active,
                TimeZone = "America/Sao_Paulo",
                Type = LocationType.Store,
                Code = code,
                CreatedAt = CreationTime,
                UpdatedAt = CreationTime
            });
            await context.SaveChangesAsync();
            return locationId;
        }

        private static LocationService CreateService(Data.OrganizationDbContext context, Guid organizationId)
            => new LocationService(context, TestAccess.Permissive(), TestTenant.Of(organizationId), TestLocalizer.Create(), Substitute.For<IAuditLog>(), Substitute.For<ILogger<LocationService>>());

        private static async Task<List<LocationResponse>> ListAsync(OrganizationTestDatabase database, Guid organizationId)
        {
            using var context = database.CreateContext(TestTenant.Of(organizationId));
            return await CreateService(context, organizationId).GetLocationsAsync(Guid.NewGuid());
        }

        [Theory]
        [MemberData(nameof(RequestsWithBadPhone))]
        [Trait("Rule", "OR26")]
        public void Validate_PhoneNumberSentInBadFormat_ReturnsErrorOnPhoneNumber(object request)
        {
            // Arrange: the request comes from RequestsWithBadPhone

            // Act
            var results = Validate(request);

            // Assert
            results.SelectMany(r => r.MemberNames).Distinct().ShouldBe(new[] { "PhoneNumber" }, ignoreOrder: false, customMessage: "a phone number that is not a phone or is over 20 characters is refused, naming only the phone field");
        }

        [Theory]
        [MemberData(nameof(RequestsWithoutPhoneAndCode))]
        [Trait("Rule", "OR26")]
        public void Validate_PhoneNumberAndCodeOmitted_IsValid(object request)
        {
            // Arrange: the request comes from RequestsWithoutPhoneAndCode

            // Act
            var results = Validate(request);

            // Assert
            results.ShouldBeEmpty("a location needs neither a phone number nor a code to be created or edited");
        }

        [Fact]
        [Trait("Rule", "OR27")]
        public async Task CreateLocationAsync_LocCodesTakenWithAGap_GetsLowestFreeLocCode()
        {
            // Arrange: LOC1 is taken, LOC2 is free, LOC3 was typed by hand
            using var database = new OrganizationTestDatabase();
            var organizationId = await SeedOrganizationAsync(database, "Pizzaria Paulista");
            await SeedLocationAsync(database, organizationId, "LOC1");
            await SeedLocationAsync(database, organizationId, "LOC3");
            using var context = database.CreateContext(TestTenant.Of(organizationId));
            var sut = CreateService(context, organizationId);

            // Act
            var created = await sut.CreateLocationAsync(Guid.NewGuid(), CreateRequest(null, null));

            // Assert
            created.Code.ShouldBe("LOC2", "a create without a code gets the lowest free LOC number, skipping codes already taken, also hand-typed ones");
            created.PhoneNumber.ShouldBeNull("a location created without a phone number stores none");
        }

        [Fact]
        [Trait("Rule", "OR27")]
        public async Task CreateLocationAsync_AnotherOrganizationHoldsLoc1_StillGetsLoc1()
        {
            // Arrange: Cantina da Nonna already uses LOC1
            using var database = new OrganizationTestDatabase();
            var paulistaId = await SeedOrganizationAsync(database, "Pizzaria Paulista");
            var cantinaId = await SeedOrganizationAsync(database, "Cantina da Nonna");
            await SeedLocationAsync(database, cantinaId, "LOC1");
            using var context = database.CreateContext(TestTenant.Of(paulistaId));
            var sut = CreateService(context, paulistaId);

            // Act
            var created = await sut.CreateLocationAsync(Guid.NewGuid(), CreateRequest(null, null));

            // Assert
            created.Code.ShouldBe("LOC1", "another organization's codes never move the numbering of this organization");
            (await ListAsync(database, paulistaId)).ShouldHaveSingleItem("an organization never sees another organization's locations");
        }

        [Fact]
        [Trait("Rule", "OR27")]
        public async Task EditLocationAsync_CodeAndPhoneOmitted_KeepsStoredCodeAndClearsPhone()
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            var organizationId = await SeedOrganizationAsync(database, "Pizzaria Paulista");
            var locationId = await SeedLocationAsync(database, organizationId, "PAU");
            using var context = database.CreateContext(TestTenant.Of(organizationId));
            var sut = CreateService(context, organizationId);

            // Act
            var edited = await sut.EditLocationAsync(Guid.NewGuid(), locationId, EditRequest(null, null));

            // Assert
            edited.Code.ShouldBe("PAU", "an edit that leaves the code out keeps the stored code");
            edited.PhoneNumber.ShouldBeNull("an edit that leaves the phone number out clears it");
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [Trait("Rule", "OR27")]
        public void PhoneNumber_BlankOrWhitespace_BecomesNullOnCreateAndEdit(string blank)
        {
            // Arrange
            var create = CreateRequest(blank, "PAU");
            var edit = EditRequest(blank, "PAU");

            // Act
            var results = Validate(create).Concat(Validate(edit)).ToList();

            // Assert
            create.PhoneNumber.ShouldBeNull("a blank phone number on create counts as no phone number");
            edit.PhoneNumber.ShouldBeNull("a blank phone number on edit counts as no phone number");
            results.ShouldBeEmpty("a blank phone number is valid, not a format error");
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [Trait("Rule", "OR27")]
        public async Task CreateLocationAsync_CodeBlank_IsTreatedAsOmittedAndGetsLocCode(string blank)
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            var organizationId = await SeedOrganizationAsync(database, "Pizzaria Paulista");
            using var context = database.CreateContext(TestTenant.Of(organizationId));
            var sut = CreateService(context, organizationId);

            // Act
            var created = await sut.CreateLocationAsync(Guid.NewGuid(), CreateRequest(null, blank));

            // Assert
            created.Code.ShouldBe("LOC1", "a blank code counts as no code, so the server generates one");
        }
    }
}
