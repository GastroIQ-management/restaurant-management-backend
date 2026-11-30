using RestaurantManagement.Shared.Services.AuditLog;
using Shouldly;

namespace RestaurantManagement.Shared.Tests.Auth;

public class AuditActionsOnboardingTests
{
    [Fact]
    [Trait("Rule", "SH159")]
    public void All_FixedListOfAuditedActions_ContainsOrganizationOnboardingCompleted()
    {
        // Arrange
        // Act
        var action = AuditActions.OrganizationOnboardingCompleted;

        // Assert
        action.ShouldBe("organization.onboarding_completed", "finishing onboarding is recorded under its own action name");
        AuditActions.All.ShouldContain(action, "the audit log accepts the action in its filter, so a completion can be searched for");
    }
}
