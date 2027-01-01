using Content.Server.Station.Systems;
using Content.Shared.Parallax.Biomes;
using Robust.Shared.Prototypes;

namespace Content.Server.Station.Components;

/// <summary>
/// Version of biome component that picks from different biomes at random, with weighting
/// </summary>
[RegisterComponent, Access(typeof(StationBiomeSystem))]
public sealed partial class StationRandomBiomeComponent : Component
{
    /// <summary>
    /// List of possible biomes, and the chances they will be selected.
    /// </summary>
    [DataField(required: true)]
    public Dictionary<ProtoId<BiomeTemplatePrototype>, float> BiomeWeights = new Dictionary<ProtoId<BiomeTemplatePrototype>, float>()
        {
            {"Grasslands", 1f}
        };

    // If null, its random
    [DataField]
    public int? Seed = null;

    /// <summary>
    /// Map light colours for each possible biome. If not specified, uses default in EnsurePlanet
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<BiomeTemplatePrototype>, Color> MapLightColors = new();
}
