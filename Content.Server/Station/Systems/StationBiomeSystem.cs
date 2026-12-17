using Content.Server.Parallax;
using Content.Server.Station.Components;
using Content.Server.Station.Events;
using Content.Shared.Mobs;
using Content.Shared.Parallax.Biomes;
using Content.Shared.Random.Helpers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Station.Systems;

public sealed partial class StationBiomeSystem : EntitySystem
{
    [Dependency] private readonly BiomeSystem _biome = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly StationSystem _station = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] protected readonly IRobustRandom _random = default!; // Quantum Blue - For random biome

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<StationBiomeComponent, StationPostInitEvent>(OnStationPostInit);
        SubscribeLocalEvent<StationRandomBiomeComponent, StationPostInitEvent>(OnStationPostInit); // Quantum Blue - Random Biome Component
    }

    private void OnStationPostInit(Entity<StationBiomeComponent> map, ref StationPostInitEvent args)
    {
        // Quantum Blue - Moved functionality to SetPlanet
        MakePlanet(map, map.Comp.Biome, map.Comp.Seed, map.Comp.MapLightColor);
        // End Quantum Blue
    }

    // Quantum Blue - Random biomes
    private void OnStationPostInit(Entity<StationRandomBiomeComponent> map, ref StationPostInitEvent args)
    {
        var biome = SharedRandomExtensions.Pick(_random, map.Comp.BiomeWeights);
        Color? mapLight = null;
        if (map.Comp.MapLightColors.TryGetValue(biome, out var lightValue))
            mapLight = lightValue;
        
        MakePlanet(map, biome, map.Comp.Seed, mapLight);
    }
    // End Quantum Blue

    // Quantum Blue - Consolidate behaviour between Biome and RandomBiome to one function
    private void MakePlanet(EntityUid map, ProtoId<BiomeTemplatePrototype> biome, int? seed, Color? mapLight)
    {
        var station = _station.GetLargestGrid(map);
        if (station == null)
            return;

        var mapId = Transform(station.Value).MapID;
        var mapUid = _map.GetMapOrInvalid(mapId);

        _biome.EnsurePlanet(mapUid, _proto.Index(biome), seed, mapLight: mapLight);
    }
    // End Quantum Blue
}
