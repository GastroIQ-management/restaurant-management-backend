using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Modules.Identity.Data;
using Shouldly;
using Xunit;

namespace RestaurantManagement.Web.Tests;

/// <summary>A PIN session remembers its location and its device in two optional columns; a password session leaves both empty.</summary>
public class RefreshTokensPinColumnsTests : IClassFixture<PostgresDatabaseFixture>
{
    private const string PinColumnsSql = """
        SELECT count(*)::text
        FROM information_schema.columns
        WHERE table_name = 'refresh_tokens' AND column_name IN ('location_id', 'device_id') AND is_nullable = 'YES' AND data_type = 'uuid'
        """;

    private readonly PostgresDatabaseFixture _fixture;

    public RefreshTokensPinColumnsTests(PostgresDatabaseFixture fixture) => _fixture = fixture;

    [Fact]
    [Trait("Rule", "D36")]
    public async Task Migrate_CleanDatabase_RefreshTokensHasOptionalLocationAndDeviceColumns()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseNpgsql(await _fixture.CreateDatabaseAsync())
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var context = new IdentityDbContext(options);
        await context.Database.MigrateAsync();

        // Act
        var connection = context.Database.GetDbConnection();
        if (connection.State == System.Data.ConnectionState.Closed)
            await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = PinColumnsSql;
        var columnCount = (string)(await command.ExecuteScalarAsync())!;

        // Assert
        columnCount.ShouldBe("2", "a PIN session stores its location and device; a password session has neither, so both columns are optional");
    }
}
