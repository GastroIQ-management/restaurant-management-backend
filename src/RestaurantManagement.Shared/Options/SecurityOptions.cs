namespace RestaurantManagement.Shared.Options
{
    public class SecurityOptions
    {
        public int MaxFailedLoginAttempts { get; set; } = 5;
        public int AccountMaxFailedLoginAttempts { get; set; } = 20;
        public int AccountFailedLoginWindowMinutes { get; set; } = 60;
        public int LockoutDurationMinutes { get; set; } = 15;
        public int VerificationCodeExpiryMinutes { get; set; } = 10;
        public int ResendCooldownSeconds { get; set; } = 60;
        public int MaxVerificationAttempts { get; set; } = 5;
        public int VerificationLockoutDurationMinutes { get; set; } = 15;

        // PIN sign-in on a tablet: 5 wrong PINs lock a member, 20 within the window lock the tablet, each for the lock minutes.
        public int PinMaxFailedAttempts { get; set; } = 5;
        public int PinLockoutMinutes { get; set; } = 15;
        public int DeviceMaxFailedPinAttempts { get; set; } = 20;
        public int DeviceFailedPinWindowMinutes { get; set; } = 60;

        // A PIN session on a shared tablet: ends after 30 minutes without use and 12 hours after sign-in.
        public int PinSessionInactivityMinutes { get; set; } = 30;
        public int PinSessionAbsoluteHours { get; set; } = 12;
    }
}