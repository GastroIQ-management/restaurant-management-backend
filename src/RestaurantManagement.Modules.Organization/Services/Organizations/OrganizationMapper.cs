using System.Globalization;
using RestaurantManagement.Modules.Organization.Entities;
using RestaurantManagement.Modules.Organization.Models;

namespace RestaurantManagement.Modules.Organization.Services.Organizations
{
    internal static class OrganizationMapper
    {
        public static OrganizationResponse ToResponse(Entities.Organization org, OrganizationSettings? settings) => new()
        {
            Version = org.Version,
            Id = org.Id,
            Name = org.Name,
            Description = org.Description,
            LogoUrl = org.LogoUrl,
            PrimaryColor = org.PrimaryColor,
            SecondaryColor = org.SecondaryColor,
            AccentColor = org.AccentColor,
            Currency = org.Currency,
            PlanType = settings?.PlanType ?? "UNKNOWN",
            MaxLocations = settings?.MaxLocations ?? 0,
            TrialEndDate = settings?.TrialEndDate,
            IsTrialActive = settings?.IsTrialActive ?? false,
            ServiceChargeRate = settings?.ServiceChargeRate ?? 0,
            DiscountApprovalLimit = settings?.DiscountApprovalLimit ?? 0,
            BusinessDayCutoff = (settings?.BusinessDayCutoff ?? default).ToString("HH:mm", CultureInfo.InvariantCulture),
            OnboardingCompletedAt = org.OnboardingCompletedAt
        };
    }
}
