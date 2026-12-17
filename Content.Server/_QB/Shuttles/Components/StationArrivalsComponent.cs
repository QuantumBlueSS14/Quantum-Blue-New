using Content.Shared.Maps;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server.Shuttles.Components;

public sealed partial class StationArrivalsComponent : Component
{
    /// <summary>
    /// List of arrivals-and-shuttle setups that this station has.
    /// </summary>
    [DataField]
    public List<ArrivalsDefinition> Arrivals = default;
}

public sealed partial record ArrivalsDefinition
{
    /// <summary>
    /// The game map containing the arrivals station, used to set it up if one does not already exist.
    /// </summary>
    [DataField]
    public ProtoId<GameMapPrototype>? ArrivalsProto;

    /// <summary>
    /// ID used to identify the arrivals station. If two ArrivalsDefinitionshave the same ArrivalsId, their shuttles will launch from the same map.
    /// If not given, uses the prototype id instead.
    /// </summary>
    /// <remarks>
    /// If you want to actually have multiple shuttles this way, make sure that there are at least enough docks for the amount of shuttles.
    /// </remarks>
    [DataField]
    public string? ArrivalsID;

    /// <summary>
    /// Priority tag given to this specific arrivals shuttle, used to determine which dock to land at.
    /// </summary>
    [DataField]
    public string? DockingPriority;
    /// <summary>
    /// The entity id of the shuttle, if it has been setup. It is not recommended to set this manually.
    /// </summary>
    [DataField("shuttle")]
    public EntityUid Shuttle;

    /// <summary>
    /// The path to the grid used by the arrivals shuttle
    /// </summary>
    /// <remarks>
    /// DO NOT USE A MAP
    /// </remarks>
    [DataField("shuttlePath", required: true)]
    public ResPath ShuttlePath; // explicitly defined in yaml now, for non-programmer convenience
}
