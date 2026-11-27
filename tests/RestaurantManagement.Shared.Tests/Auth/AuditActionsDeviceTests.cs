using RestaurantManagement.Shared.Services.AuditLog;
using Shouldly;

namespace RestaurantManagement.Shared.Tests.Auth;

public class AuditActionsDeviceTests
{
    [Theory]
    [InlineData("device.enrolled")]
    [InlineData("device.location_changed")]
    [InlineData("device.revoked")]
    [Trait("Rule", "SH178")]
    public void All_FixedListOfAuditedActions_ContainsTheDeviceActions(string action)
    {
        // Arrange
        // Act
        var actions = AuditActions.All;

        // Assert
        actions.ShouldContain(action, "the audit log accepts the action in its filter, so enrolling, moving and removing tablets can be searched for");
    }
}
