namespace Content.Server.Shuttles.Components;

public sealed partial class ArrivalsShuttleComponent : Component
{
    /// <summary>
    /// The Arrivals station that the shuttle travels to and from.
    /// </summary>
    [DataField]
    public EntityUid ArrivalsStation;
}
