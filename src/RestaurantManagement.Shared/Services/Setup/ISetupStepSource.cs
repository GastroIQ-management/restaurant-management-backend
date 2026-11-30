namespace RestaurantManagement.Shared.Services.Setup
{
    /// <summary>
    /// One step of the setup checklist, reported by the module that owns the data. Organization lists every
    /// registered source without reading another module's data.
    /// </summary>
    public interface ISetupStepSource
    {
        /// <summary>The step name the client shows, e.g. "menu".</summary>
        string Key { get; }

        /// <summary>Position in the checklist; lower comes first.</summary>
        int Order { get; }

        /// <summary>Whether the step is done for the organization, answered through the module's own tenant filters.</summary>
        Task<bool> IsDoneAsync(Guid organizationId, CancellationToken cancellationToken);
    }
}
