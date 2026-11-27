using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using RestaurantManagement.Modules.Identity.Entities.Devices;
using RestaurantManagement.Shared.Models;

namespace RestaurantManagement.Modules.Identity.Models.Devices
{
    public class EnrollDeviceRequest
    {
        [RequiredId(ErrorMessage = "RequiredAttribute_ValidationError")]
        [JsonConverter(typeof(LenientGuidConverter))]
        public Guid Id { get; set; }

        [Required(ErrorMessage = "RequiredAttribute_ValidationError")]
        [MaxLength(Device.NameMaxLength, ErrorMessage = "MaxLengthAttribute_ValidationError")]
        public string Name { get; set; } = string.Empty;

        [RequiredId(ErrorMessage = "RequiredAttribute_ValidationError")]
        [JsonConverter(typeof(LenientGuidConverter))]
        public Guid LocationId { get; set; }
    }

    public class MoveDeviceRequest
    {
        [RequiredId(ErrorMessage = "RequiredAttribute_ValidationError")]
        [JsonConverter(typeof(LenientGuidConverter))]
        public Guid LocationId { get; set; }
    }

    /// <summary>A device as listed or moved: never carries the token.</summary>
    public class DeviceResponse
    {
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public Guid LocationId { get; set; }

        public DateTime EnrolledAt { get; set; }
    }

    /// <summary>The answer to an enrollment: the only time the readable device token is shown.</summary>
    public class EnrolledDeviceResponse : DeviceResponse
    {
        public string DeviceToken { get; set; } = string.Empty;
    }
}
