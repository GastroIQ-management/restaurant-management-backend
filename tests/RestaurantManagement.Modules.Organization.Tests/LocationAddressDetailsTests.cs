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
    /// Street number, address line 2 (Complemento), district (bairro), CNPJ and legal name (Razão social) on a location.
    /// Cantina da Nonna has a store in Curitiba; every field is optional.
    /// </summary>
    public class LocationAddressDetailsTests
    {
        private static readonly DateTime CreationTime = new(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc);

        private static CreateLocationRequest CreateRequest(string? streetNumber = null, string? addressLine2 = null, string? district = null, string? cnpj = null, string? legalName = null) => new()
        {
            Id = Guid.NewGuid(),
            Name = "Unidade Batel",
            Address = "Av. Batel",
            City = "Curitiba",
            State = "PR",
            PostalCode = "80420-090",
            Country = "Brasil",
            TimeZone = "America/Sao_Paulo",
            StreetNumber = streetNumber,
            AddressLine2 = addressLine2,
            District = district,
            Cnpj = cnpj,
            LegalName = legalName
        };

        private static EditLocationRequest EditRequest(string? streetNumber = null, string? addressLine2 = null, string? district = null, string? cnpj = null, string? legalName = null) => new()
        {
            Name = "Unidade Batel",
            Address = "Av. Batel",
            City = "Curitiba",
            State = "PR",
            PostalCode = "80420-090",
            Country = "Brasil",
            TimeZone = "America/Sao_Paulo",
            StreetNumber = streetNumber,
            AddressLine2 = addressLine2,
            District = district,
            Cnpj = cnpj,
            LegalName = legalName
        };

        public static TheoryData<object, string> RequestsOverAnAddressLimit => new()
        {
            { CreateRequest(streetNumber: new string('1', 21)), "StreetNumber" },
            { CreateRequest(addressLine2: new string('A', 101)), "AddressLine2" },
            { CreateRequest(district: new string('B', 101)), "District" },
            { EditRequest(streetNumber: new string('1', 21)), "StreetNumber" },
            { EditRequest(addressLine2: new string('A', 101)), "AddressLine2" },
            { EditRequest(district: new string('B', 101)), "District" },
        };

        public static TheoryData<object, string> RequestsWithLegalNameOverTheLimit => new()
        {
            { CreateRequest(legalName: new string('C', 151)), "LegalName" },
            { EditRequest(legalName: new string('C', 151)), "LegalName" },
        };

        public static TheoryData<object> RequestsAtEveryLimit => new()
        {
            CreateRequest(new string('1', 20), new string('A', 100), new string('B', 100), "11.222.333/0001-81", new string('C', 150)),
            EditRequest(new string('1', 20), new string('A', 100), new string('B', 100), "11.222.333/0001-81", new string('C', 150)),
        };

        public static TheoryData<object> RequestsWithoutNewFields => new()
        {
            CreateRequest(),
            EditRequest(),
        };

        private static List<ValidationResult> Validate(object request)
        {
            var results = new List<ValidationResult>();
            Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
            return results;
        }

        private static async Task<Guid> SeedOrganizationAsync(OrganizationTestDatabase database)
        {
            var organizationId = Guid.NewGuid();
            using var context = database.CreateContext();
            context.Organizations.Add(new Entities.Organization
            {
                Id = organizationId,
                Name = "Cantina da Nonna",
                Currency = Currency.BRL,
                CreatedAt = CreationTime,
                UpdatedAt = CreationTime
            });
            await context.SaveChangesAsync();
            return organizationId;
        }

        private static async Task<Guid> SeedLocationAsync(OrganizationTestDatabase database, Guid organizationId)
        {
            var locationId = Guid.NewGuid();
            using var context = database.CreateContext();
            context.Locations.Add(new Location
            {
                Id = locationId,
                OrganizationId = organizationId,
                Name = "Unidade Batel",
                Address = "Av. Batel",
                City = "Curitiba",
                State = "PR",
                PostalCode = "80420-090",
                Country = "Brasil",
                Status = LocationStatus.Active,
                TimeZone = "America/Sao_Paulo",
                Type = LocationType.Store,
                Code = "BATEL",
                CreatedAt = CreationTime,
                UpdatedAt = CreationTime
            });
            await context.SaveChangesAsync();
            return locationId;
        }

        private static LocationService CreateService(Data.OrganizationDbContext context, Guid organizationId)
            => new LocationService(context, TestAccess.Permissive(), TestTenant.Of(organizationId), TestLocalizer.Create(), Substitute.For<IAuditLog>(), Substitute.For<ILogger<LocationService>>());

        [Fact]
        [Trait("Rule", "OR86")]
        public async Task CreateLocationAsync_AddressDetailsSent_ReturnsThemAndListsThem()
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            var organizationId = await SeedOrganizationAsync(database);
            using var context = database.CreateContext(TestTenant.Of(organizationId));
            var sut = CreateService(context, organizationId);

            // Act
            var created = await sut.CreateLocationAsync(Guid.NewGuid(), CreateRequest("1578", "Sala 12", "Batel"));
            var listed = (await sut.GetLocationsAsync(Guid.NewGuid())).Single();

            // Assert
            created.StreetNumber.ShouldBe("1578", "a create stores and returns the street number");
            created.AddressLine2.ShouldBe("Sala 12", "a create stores and returns address line 2");
            created.District.ShouldBe("Batel", "a create stores and returns the district");
            listed.District.ShouldBe("Batel", "the location list carries the district");
        }

        [Fact]
        [Trait("Rule", "OR86")]
        public async Task EditLocationAsync_AddressDetailsChanged_ReplacesThem()
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            var organizationId = await SeedOrganizationAsync(database);
            var locationId = await SeedLocationAsync(database, organizationId);
            using var context = database.CreateContext(TestTenant.Of(organizationId));
            var sut = CreateService(context, organizationId);

            // Act
            var edited = await sut.EditLocationAsync(Guid.NewGuid(), locationId, EditRequest("300", "Loja 2", "Centro Cívico"));

            // Assert
            edited.StreetNumber.ShouldBe("300", "an edit replaces the street number");
            edited.AddressLine2.ShouldBe("Loja 2", "an edit replaces address line 2");
            edited.District.ShouldBe("Centro Cívico", "an edit replaces the district");
        }

        [Fact]
        [Trait("Rule", "OR86")]
        public async Task EditLocationAsync_AddressDetailsOmitted_ClearsThem()
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            var organizationId = await SeedOrganizationAsync(database);
            var locationId = await SeedLocationAsync(database, organizationId);
            using var context = database.CreateContext(TestTenant.Of(organizationId));
            var sut = CreateService(context, organizationId);
            var filled = await sut.EditLocationAsync(Guid.NewGuid(), locationId, EditRequest("300", "Loja 2", "Centro Cívico", "11.222.333/0001-81", "Cantina da Nonna Ltda"));
            filled.District.ShouldBe("Centro Cívico");

            // Act
            var edited = await sut.EditLocationAsync(Guid.NewGuid(), locationId, EditRequest());

            // Assert
            edited.StreetNumber.ShouldBeNull("an edit that leaves the street number out clears it");
            edited.AddressLine2.ShouldBeNull("an edit that leaves address line 2 out clears it");
            edited.District.ShouldBeNull("an edit that leaves the district out clears it");
            edited.Cnpj.ShouldBeNull("an edit that leaves the CNPJ out clears it");
            edited.LegalName.ShouldBeNull("an edit that leaves the legal name out clears it");
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [Trait("Rule", "OR86")]
        public void NewFields_BlankOrWhitespace_BecomeNullOnCreateAndEdit(string blank)
        {
            // Arrange
            var create = CreateRequest(blank, blank, blank, blank, blank);
            var edit = EditRequest(blank, blank, blank, blank, blank);

            // Act
            var results = Validate(create).Concat(Validate(edit)).ToList();

            // Assert
            new[] { create.StreetNumber, create.AddressLine2, create.District, create.Cnpj, create.LegalName }
                .ShouldAllBe(v => v == null, "a blank new field on create counts as not sent");
            new[] { edit.StreetNumber, edit.AddressLine2, edit.District, edit.Cnpj, edit.LegalName }
                .ShouldAllBe(v => v == null, "a blank new field on edit counts as not sent");
            results.ShouldBeEmpty("blank values are valid, not format errors");
        }

        [Theory]
        [MemberData(nameof(RequestsOverAnAddressLimit))]
        [Trait("Rule", "OR87")]
        public void Validate_StreetNumberOver20AddressLine2Over100OrDistrictOver100_ReturnsErrorOnThatField(object request, string field)
        {
            // Arrange: the request comes from RequestsOverAnAddressLimit

            // Act
            var results = Validate(request);

            // Assert
            results.SelectMany(r => r.MemberNames).Distinct().ShouldBe(new[] { field }, customMessage: "a value over its limit is refused, naming only that field");
        }

        [Theory]
        [MemberData(nameof(RequestsWithLegalNameOverTheLimit))]
        [Trait("Rule", "OR87")]
        public void Validate_LegalNameOver150Characters_ReturnsErrorOnLegalName(object request, string field)
        {
            // Arrange: the request comes from RequestsWithLegalNameOverTheLimit

            // Act
            var results = Validate(request);

            // Assert
            results.SelectMany(r => r.MemberNames).Distinct().ShouldBe(new[] { field }, customMessage: "a legal name over 150 characters is refused, naming only that field");
        }

        [Theory]
        [MemberData(nameof(RequestsAtEveryLimit))]
        [Trait("Rule", "OR87")]
        public void Validate_NewFieldsExactlyAtTheirLimits_IsValid(object request)
        {
            // Arrange: the request comes from RequestsAtEveryLimit

            // Act
            var results = Validate(request);

            // Assert
            results.ShouldBeEmpty("values exactly at their limits (20, 100, 100, 150 characters) are accepted");
        }

        [Theory]
        [MemberData(nameof(RequestsWithoutNewFields))]
        [Trait("Rule", "OR86")]
        public void Validate_NewFieldsOmitted_IsValid(object request)
        {
            // Arrange: the request comes from RequestsWithoutNewFields

            // Act
            var results = Validate(request);

            // Assert
            results.ShouldBeEmpty("a location needs none of the new fields, as before");
        }

        [Fact]
        [Trait("Rule", "OR88")]
        public async Task CreateLocationAsync_CnpjWithMask_ReturnsFourteenDigitsAndLegalName()
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            var organizationId = await SeedOrganizationAsync(database);
            using var context = database.CreateContext(TestTenant.Of(organizationId));
            var sut = CreateService(context, organizationId);

            // Act
            var created = await sut.CreateLocationAsync(Guid.NewGuid(), CreateRequest(cnpj: "11.222.333/0001-81", legalName: "Cantina da Nonna Ltda"));

            // Assert
            created.Cnpj.ShouldBe("11222333000181", "the CNPJ is stored and returned as 14 digits, without dots, slash or dash");
            created.LegalName.ShouldBe("Cantina da Nonna Ltda", "the legal name is stored and returned as sent");
        }

        [Fact]
        [Trait("Rule", "OR88")]
        public async Task EditLocationAsync_CnpjWithMask_ReturnsFourteenDigits()
        {
            // Arrange
            using var database = new OrganizationTestDatabase();
            var organizationId = await SeedOrganizationAsync(database);
            var locationId = await SeedLocationAsync(database, organizationId);
            using var context = database.CreateContext(TestTenant.Of(organizationId));
            var sut = CreateService(context, organizationId);

            // Act
            var edited = await sut.EditLocationAsync(Guid.NewGuid(), locationId, EditRequest(cnpj: "45.723.174/0001-10"));

            // Assert
            edited.Cnpj.ShouldBe("45723174000110", "an edit also stores the CNPJ as 14 digits");
        }
    }
}
