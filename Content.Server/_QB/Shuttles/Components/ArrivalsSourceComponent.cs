using Robust.Shared.Utility;

namespace Content.Server.Shuttles.Components;

public sealed partial class ArrivalsSourceComponent : Component
{
    /// <summary>
    /// The ID that this arrivals source is referred to by. This can be used to allow multiple arrivals shuttles to share the same map.
    /// Only one station can spawn with a component having this ID, any others will have the component removed
    /// </summary>
    [DataField(required: true)]
    public string ArrivalsID;
}
