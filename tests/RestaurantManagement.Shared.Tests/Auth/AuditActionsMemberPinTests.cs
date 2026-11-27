using RestaurantManagement.Shared.Services.AuditLog;
using Shouldly;

namespace RestaurantManagement.Shared.Tests.Auth;

public class AuditActionsMemberPinTests
{
    [Fact]
    [Trait("Rule", "SH160")]
    public void All_FixedListOfAuditedActions_ContainsMemberPinChanged()
    {
        // Arrange
        // Act
        var action = AuditActions.MemberPinChanged;

        // Assert
        action.ShouldBe("member.pin_changed", "setting or clearing a tablet PIN is recorded under its own action name");
        AuditActions.All.ShouldContain(action, "the audit log accepts the action in its filter, so a PIN change can be searched for");
    }
}
