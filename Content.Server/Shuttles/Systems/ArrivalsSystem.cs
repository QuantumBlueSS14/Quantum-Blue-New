using System.Linq;
using System.Numerics;
using Content.Server.Administration;
using Content.Server.Antag;
using Content.Server.Chat.Managers;
using Content.Server.DeviceNetwork.Systems;
using Content.Server.GameTicking;
using Content.Server.Parallax;
using Content.Server.Screens.Components;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Events;
using Content.Server.Spawners.Components;
using Content.Server.Spawners.EntitySystems;
using Content.Server.Station.Events;
using Content.Server.Station.Systems;
using Content.Shared.Administration;
using Content.Shared.CCVar;
using Content.Shared.Damage.Components;
using Content.Shared.DeviceNetwork;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.GameTicking;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Salvage;
using Content.Shared.Shuttles.Components;
using Content.Shared.Tiles;
using Robust.Shared.Collections;
using Robust.Shared.Configuration;
using Robust.Shared.Console;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Spawners;
using Robust.Shared.Timing;

namespace Content.Server.Shuttles.Systems;

/// <summary>
/// If enabled spawns players on a separate arrivals station before they can transfer to the main station.
/// </summary>
public sealed class ArrivalsSystem : EntitySystem
{
    [Dependency] private readonly IChatManager _chat = default!;
    [Dependency] private readonly IComponentFactory _componentFactory = default!; // Quantum Blue
    [Dependency] private readonly IConfigurationManager _cfgManager = default!;
    [Dependency] private readonly IConsoleHost _console = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IPrototypeManager _protoManager = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly ActorSystem _actor = default!;
    [Dependency] private readonly BiomeSystem _biomes = default!;
    [Dependency] private readonly DeviceNetworkSystem _deviceNetworkSystem = default!;
    [Dependency] private readonly GameTicker _ticker = default!;
    [Dependency] private readonly MapLoaderSystem _loader = default!;
    [Dependency] private readonly MetaDataSystem _metaData = default!;
    [Dependency] private readonly SharedMapSystem _mapSystem = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly ShuttleSystem _shuttles = default!;
    [Dependency] private readonly StationSpawningSystem _stationSpawning = default!;
    [Dependency] private readonly StationSystem _station = default!;
    [Dependency] private readonly AntagSelectionSystem _antag = default!;

    private EntityQuery<PendingClockInComponent> _pendingQuery;
    private EntityQuery<ArrivalsBlacklistComponent> _blacklistQuery;
    private EntityQuery<MobStateComponent> _mobQuery;

    /// <summary>
    /// If enabled then spawns players on an alternate map so they can take a shuttle to the station.
    /// </summary>
    public bool Enabled { get; private set; }

    /// <summary>
    /// Flags if all players spawning at the departure terminal have godmode until they leave the terminal.
    /// </summary>
    public bool ArrivalsGodmode { get; private set; }

    /// <summary>
    ///     The first arrival is a little early, to save everyone 10s
    /// </summary>
    private const float RoundStartFTLDuration = 10f;

    // Quantum Blue - Remove biome options hardcode; it's part of the StationArrivalsComponent now
    // private readonly List<ProtoId<BiomeTemplatePrototype>> _arrivalsBiomeOptions = new()
    // {
    //     "Grasslands",
    //     "LowDesert",
    //     "Snow",
    // };
    // End Quantum Blue

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PlayerSpawningEvent>(HandlePlayerSpawning, before: new []{ typeof(SpawnPointSystem)}, after: new [] { typeof(ContainerSpawnPointSystem)});

        SubscribeLocalEvent<StationArrivalsComponent, StationPostInitEvent>(OnStationPostInit);
        SubscribeLocalEvent<ArrivalsSourceComponent, StationPostInitEvent>(OnArrivalsPostInit);

        SubscribeLocalEvent<ArrivalsShuttleComponent, ComponentStartup>(OnShuttleStartup);
        // SubscribeLocalEvent<ArrivalsShuttleComponent, FTLTagEvent>(OnShuttleTag); Quantum Blue - Remove this because it doesn't actually do anything, and we want to support custom priority tags

        // SubscribeLocalEvent<RoundStartingEvent>(OnRoundStarting); Quantum Blue - Removed RoundStart arrivals setup, moved to station post init
        SubscribeLocalEvent<ArrivalsShuttleComponent, FTLStartedEvent>(OnArrivalsFTL);
        SubscribeLocalEvent<ArrivalsShuttleComponent, FTLCompletedEvent>(OnArrivalsDocked);

        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(SendDirections);

        _pendingQuery = GetEntityQuery<PendingClockInComponent>();
        _blacklistQuery = GetEntityQuery<ArrivalsBlacklistComponent>();
        _mobQuery = GetEntityQuery<MobStateComponent>();

        // Don't invoke immediately as it will get set in the natural course of things.
        Enabled = _cfgManager.GetCVar(CCVars.ArrivalsShuttles);
        ArrivalsGodmode = _cfgManager.GetCVar(CCVars.GodmodeArrivals);

        _cfgManager.OnValueChanged(CCVars.ArrivalsShuttles, SetArrivals);
        _cfgManager.OnValueChanged(CCVars.GodmodeArrivals, b => ArrivalsGodmode = b);

        // Command so admins can set these for funsies
        _console.RegisterCommand("arrivals", ArrivalsCommand, ArrivalsCompletion);
    }

    // Quantum Blue - Remove this because it doesn't actually do anything, and we want to support custom priority tags
    // private void OnShuttleTag(EntityUid uid, ArrivalsShuttleComponent component, ref FTLTagEvent args)
    // {
    //     if (args.Handled)
    //         return;

    //     // Just saves mappers forgetting. (v2 boogaloo)
    //     args.Handled = true;
    //     args.Tag = "DockArrivals";
    // }
    // end Quantum Blue

    private CompletionResult ArrivalsCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length != 1)
            return CompletionResult.Empty;

        return new CompletionResult(new CompletionOption[]
        {
            // Enables and disable are separate comms in case you don't want to accidentally toggle it, compared to
            // returns which doesn't have an immediate effect
            new("enable", Loc.GetString("cmd-arrivals-enable-hint")),
            new("disable", Loc.GetString("cmd-arrivals-disable-hint")),
            new("returns", Loc.GetString("cmd-arrivals-returns-hint")),
            new ("force", Loc.GetString("cmd-arrivals-force-hint"))
        }, "Option");
    }

    [AdminCommand(AdminFlags.Fun)]
    private void ArrivalsCommand(IConsoleShell shell, string argstr, string[] args)
    {
        if (args.Length != 1)
        {
            shell.WriteError(Loc.GetString("cmd-arrivals-invalid"));
            return;
        }

        switch (args[0])
        {
            case "enable":
                _cfgManager.SetCVar(CCVars.ArrivalsShuttles, true);
                break;
            case "disable":
                _cfgManager.SetCVar(CCVars.ArrivalsShuttles, false);
                break;
            case "returns":
                var existing = _cfgManager.GetCVar(CCVars.ArrivalsReturns);
                _cfgManager.SetCVar(CCVars.ArrivalsReturns, !existing);
                shell.WriteLine(Loc.GetString("cmd-arrivals-returns", ("value", !existing)));
                break;
            case "force":
                var query = AllEntityQuery<PendingClockInComponent, TransformComponent>();
                var spawnPoints = EntityQuery<SpawnPointComponent, TransformComponent>().ToList();

                TryGetArrivals(out var arrivals); // Quantum Blue - arrivalsUid > arrivals

                while (query.MoveNext(out var uid, out _, out var pendingXform))
                {
                    _random.Shuffle(spawnPoints);

                    foreach (var (point, xform) in spawnPoints)
                    {
                        if (point.SpawnType != SpawnPointType.LateJoin
                            || !xform.MapUid.HasValue || !arrivals.Contains(xform.MapUid.Value)) // Quantum Blue - "xform.GridUid == arrivalsUid" changed to "!xform.MapUid.HasValue || !arrivals.Contains(xform.MapUid.Value)"
                            continue;

                        _transform.SetCoordinates(uid, pendingXform, xform.Coordinates);
                        break;
                    }

                    RemCompDeferred<AutoOrientComponent>(uid);
                    RemCompDeferred<PendingClockInComponent>(uid);
                    shell.WriteLine(Loc.GetString("cmd-arrivals-forced", ("uid", ToPrettyString(uid))));
                }
                break;
            default:
                shell.WriteError(Loc.GetString($"cmd-arrivals-invalid"));
                break;
        }
    }

    /// <summary>
    ///     First sends shuttle timer data, then kicks people off the shuttle if it isn't leaving the arrivals terminal
    /// </summary>
    private void OnArrivalsFTL(EntityUid shuttleUid, ArrivalsShuttleComponent component, ref FTLStartedEvent args)
    {
        if (!TryGetArrivals(out var arrivals) || arrivals.Count == 0) // Quantum Blue - Modified to check list of arrivals instead of one arrivals map
            return;

        if (TryComp<DeviceNetworkComponent>(shuttleUid, out var netComp))
        {
            TryComp<FTLComponent>(shuttleUid, out var ftlComp);
            var ftlTime = TimeSpan.FromSeconds(ftlComp?.TravelTime ?? _shuttles.DefaultTravelTime);

            var payload = new NetworkPayload
            {
                [ShuttleTimerMasks.ShuttleMap] = shuttleUid,
                [ShuttleTimerMasks.ShuttleTime] = ftlTime
            };

            // unfortunate levels of spaghetti due to roundstart arrivals ftl behavior
            EntityUid? sourceMap;
            var arrivalsDelay = _cfgManager.GetCVar(CCVars.ArrivalsCooldown);

            if (component.FirstRun)
            {
                var station = _station.GetLargestGrid(component.DestinationStation); // QuantumBlue - Station > DestinationStation
                sourceMap = station == null ? null : Transform(station.Value)?.MapUid;
                arrivalsDelay += RoundStartFTLDuration;
                component.FirstRun = false;
                payload.Add(ShuttleTimerMasks.DestMap, Transform(args.TargetCoordinates.EntityId).MapUid);
                payload.Add(ShuttleTimerMasks.DestTime, ftlTime);
            }
            else
                sourceMap = args.FromMapUid;

            payload.Add(ShuttleTimerMasks.SourceMap, sourceMap);
            payload.Add(ShuttleTimerMasks.SourceTime, ftlTime + TimeSpan.FromSeconds(arrivalsDelay));

            _deviceNetworkSystem.QueuePacket(shuttleUid, null, payload, netComp.TransmitFrequency);
        }

        // Don't do anything here when leaving arrivals.
        // Quantum Blue - Use station comp to determine if we are leaving the arrivals map
        if (TryComp<StationArrivalsComponent>(component.DestinationStation, out var stationComp)
            && args.FromMapUid == stationComp.Arrivals)
            return;

        // Any mob then yeet them off the shuttle.
        if (!_cfgManager.GetCVar(CCVars.ArrivalsReturns) && args.FromMapUid != null)
            DumpChildren(shuttleUid, ref args);

        var pendingQuery = AllEntityQuery<PendingClockInComponent, TransformComponent>();

        // We're heading from the station back to arrivals (if leaving arrivals, would have returned above).
        // Process everyone who holds a PendingClockInComponent
        // Note, due to way DumpChildren works, anyone who doesn't have a PendingClockInComponent gets left in space
        // and will not warp. This is intended behavior.
        while (pendingQuery.MoveNext(out var pUid, out _, out var xform))
        {

            if (xform.GridUid == shuttleUid)
            {
                // Warp all players who are still on an arrivals shuttle to a spawn point. This doesn't let them return to
                // arrivals. It also ensures noobs, slow players or AFK players safely leave the shuttle.
                TryTeleportToMapSpawn(pUid, component.DestinationStation, xform); // QuantumBlue - Station > DestinationStation
            }

            // Players who have remained at arrivals keep their warp coupon (PendingClockInComponent) for now.
            if (xform.MapUid.HasValue && arrivals.Contains(xform.MapUid.Value) // Quantum Blue - check full arrivals list instead of one arrivals
                || HasComp<ArrivalsShuttleComponent>(xform.GridUid)) // Quantum Blue - Check if current grid has arrivals shuttle component, so we aren't kicked out of any other shuttles
                continue;

            // The player has successfully left arrivals and is also not on the shuttle. Remove their warp coupon.
            RemCompDeferred<PendingClockInComponent>(pUid);
            RemCompDeferred<AutoOrientComponent>(pUid);

            if (ArrivalsGodmode)
                RemCompDeferred<GodmodeComponent>(pUid);

            if (_actor.TryGetSession(pUid, out var session) && session is not null)
                _antag.TryMakeLateJoinAntag(session);
        }
    }

    private void OnArrivalsDocked(EntityUid uid, ArrivalsShuttleComponent component, ref FTLCompletedEvent args)
    {
        var dockTime = component.NextTransfer - _timing.CurTime + TimeSpan.FromSeconds(_shuttles.DefaultStartupTime);

        if (TryComp<DeviceNetworkComponent>(uid, out var netComp))
        {
            var payload = new NetworkPayload
            {
                [ShuttleTimerMasks.ShuttleMap] = uid,
                [ShuttleTimerMasks.ShuttleTime] = dockTime,
                [ShuttleTimerMasks.SourceMap] = args.MapUid,
                [ShuttleTimerMasks.SourceTime] = dockTime,
                [ShuttleTimerMasks.Docked] = true
            };
            _deviceNetworkSystem.QueuePacket(uid, null, payload, netComp.TransmitFrequency);
        }
    }

    private void DumpChildren(EntityUid uid, ref FTLStartedEvent args)
    {
        var toDump = new List<Entity<TransformComponent>>();
        FindDumpChildren(uid, toDump);
        foreach (var (ent, xform) in toDump)
        {
            var rotation = xform.LocalRotation;
            _transform.SetCoordinates(ent, new EntityCoordinates(args.FromMapUid!.Value, Vector2.Transform(xform.LocalPosition, args.FTLFrom)));
            _transform.SetWorldRotation(ent, args.FromRotation + rotation);
            if (_actor.TryGetSession(ent, out var session))
            {
                _chat.DispatchServerMessage(session!, Loc.GetString("latejoin-arrivals-dumped-from-shuttle"));
            }
        }
    }

    private void FindDumpChildren(EntityUid uid, List<Entity<TransformComponent>> toDump)
    {
        if (_pendingQuery.HasComponent(uid))
            return;

        var xform = Transform(uid);

        if (_mobQuery.HasComponent(uid) || _blacklistQuery.HasComponent(uid))
        {
            toDump.Add((uid, xform));
            return;
        }

        var children = xform.ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            FindDumpChildren(child, toDump);
        }
    }

    public void HandlePlayerSpawning(PlayerSpawningEvent ev)
    {
        if (ev.SpawnResult != null)
            return;

        // Quantum Blue - We do check for job prio; we may want to use a different shuttle or even location entirely 

        // Only works on latejoin even if enabled.
        if (!Enabled || _ticker.RunLevel != GameRunLevel.InRound)
            return;

        if (!HasComp<StationArrivalsComponent>(ev.Station))
            return;

        TryGetArrivals(out var arrivals);

        var arrivalsXForms = arrivals.Select(uid => CompOrNull<TransformComponent>(uid)).OfType<TransformComponent>().ToHashSet(); // Quantum Blue - convert to list of arrivals maps transforms
        if (arrivalsXForms.Count() == 0) // Quantum Blue - rather than TryComp one arrivals station for TransformComponent, check the list has any non-nulls
            return;

        var mapIds = arrivalsXForms.Select(xform => xform.MapID).ToHashSet(); // Quantum Blue - Get mapIds for all arrivals stations instead of just one

        var points = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();
        var possiblePositions = new List<EntityCoordinates>();
        while (points.MoveNext(out var uid, out var spawnPoint, out var xform))
        {
            if (spawnPoint.SpawnType != SpawnPointType.LateJoin || !mapIds.Contains(xform.MapID)) // Quantum Blue - xform.MapID != mapId changed to !mapIds.Contains(xform.MapID) 
                continue;

            possiblePositions.Add(xform.Coordinates);
        }

        if (possiblePositions.Count <= 0)
            return;

        var spawnLoc = _random.Pick(possiblePositions);
        ev.SpawnResult = _stationSpawning.SpawnPlayerMob(
            spawnLoc,
            ev.Job,
            ev.HumanoidCharacterProfile,
            ev.Station);

        EnsureComp<PendingClockInComponent>(ev.SpawnResult.Value);
        EnsureComp<AutoOrientComponent>(ev.SpawnResult.Value);

        // If you're forced to spawn, you're invincible until you leave wherever you were forced to spawn.
        if (ArrivalsGodmode)
            EnsureComp<GodmodeComponent>(ev.SpawnResult.Value);
    }

    private void SendDirections(PlayerSpawnCompleteEvent ev)
    {
        if (!Enabled || !ev.LateJoin || ev.Silent || !_pendingQuery.HasComp(ev.Mob)
        || !TryComp(ev.Mob, out TransformComponent? playerXform) || !playerXform.MapUid.HasValue) // Quantum Blue - Get player transform
            return;

        var arrival = NextShuttleArrival(playerXform.MapUid.Value); // Quantum Blue - Send player mapUid to NextShuttleArrival() so we know which time to get.

        var message = arrival is not null
            ? Loc.GetString("latejoin-arrivals-direction-time", ("time", $"{arrival:mm\\:ss}"))
            : Loc.GetString("latejoin-arrivals-direction");

        _chat.DispatchServerMessage(ev.Player, message);
    }

    private bool TryTeleportToMapSpawn(EntityUid player, EntityUid stationId, TransformComponent? transform = null)
    {
        if (!Resolve(player, ref transform))
            return false;

        var points = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();
        var possiblePositions = new ValueList<EntityCoordinates>(32);

        // Find a spawnpoint on the same map as the player is already docked with now.
        while (points.MoveNext(out var uid, out var spawnPoint, out var xform))
        {
            if (spawnPoint.SpawnType == SpawnPointType.LateJoin &&
                _station.GetOwningStation(uid, xform) == stationId)
            {
                // Add to list of possible spawn locations
                possiblePositions.Add(xform.Coordinates);
            }
        }

        if (possiblePositions.Count > 0)
        {
            // Move the player to a random late-join spawnpoint.
            _transform.SetCoordinates(player, transform, _random.Pick(possiblePositions));
            if (_actor.TryGetSession(player, out var session))
            {
                _chat.DispatchServerMessage(session!, Loc.GetString("latejoin-arrivals-teleport-to-spawn"));
            }
            return true;
        }

        return false;
    }

    private void OnShuttleStartup(EntityUid uid, ArrivalsShuttleComponent component, ComponentStartup args)
    {
        EnsureComp<PreventPilotComponent>(uid);
    }

    private bool TryGetArrivals(out HashSet<EntityUid> arrivalsList) // Quantum Blue - Now returns list of arrivals stations
    {
        var arrivalsQuery = EntityQueryEnumerator<ArrivalsSourceComponent>();

        arrivalsList = new HashSet<EntityUid>(); // Quantum Blue - add arrivals list

        while (arrivalsQuery.MoveNext(out var uid, out _))
        {
            arrivalsList.Add(uid); // Quantum Blue - add uid to list instead of returning
        }

        return arrivalsList.Count > 0; // Quantum Blue - return whether list has any items
    }

    // Quantum Blue - Get an arrivals station using its ID
    private bool TryGetArrivalsByID(string arrivalsId, out EntityUid station)
    {
        var arrivalsQuery = EntityQueryEnumerator<ArrivalsSourceComponent>();

        while (arrivalsQuery.MoveNext(out station, out var comp))
        {
            if (comp.ArrivalsID == arrivalsId)
            {
                return true;
            }
        }
        return false;
    }
    // End Quantum Blue

    /// <summary>
    /// Check if an entity is on the arrivals map.
    /// </summary>
    /// <param name="entity">Entity to check.</param>
    /// <returns>True if the entity is on the arrivals map. Returns false if not on arrivals, or there is no arrivals map.</returns>
    public bool IsOnArrivals(Entity<TransformComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp))
            return false;

        if (!TryGetArrivals(out var arrivals))
            return false;

        // Quantum Blue - GridUid > MapUid, and use list rather than single station
        var arrivalsMapUids = arrivals.Select(arrivalStation => Transform(arrivalStation).MapUid).OfType<EntityUid>().ToHashSet();
        if (arrivalsMapUids.Count() == 0)
            return false;

        return entity.Comp.MapUid != null && arrivalsMapUids.Contains(entity.Comp.MapUid.Value);
        // End Quantum Blue
    }

    public TimeSpan? NextShuttleArrival(EntityUid mapUid) // Quantum Blue - MapUid arg
    {
        var query = EntityQueryEnumerator<ArrivalsShuttleComponent>();
        var time = TimeSpan.MaxValue;
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.NextArrivalsTime < time
                // Quantum Blue - require that the displayed arrival time is for the map that we are in.
                && TryComp<StationArrivalsComponent>(comp.DestinationStation, out var stationComp)
                && stationComp.Arrivals == mapUid)
                // End Quantum Blue
                time = comp.NextArrivalsTime;
        }

        var duration = _timing.CurTime;
        return (time < duration) ? null : time - duration;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<ArrivalsShuttleComponent, ShuttleComponent, TransformComponent>();
        var curTime = _timing.CurTime;
        // TryGetArrivals(out var arrivals); Quantum Blue - Don't get arrivals, as we can use the shuttle and station components to determine location

        // Quantum Blue - Remove getting transform component of arrivals
        while (query.MoveNext(out var uid, out var comp, out var shuttle, out var xform))
        {
            if (comp.NextTransfer > curTime)
                continue;

            var tripTime = _shuttles.DefaultTravelTime + _shuttles.DefaultStartupTime;

            // Go back to arrivals source
            if (TryComp<StationArrivalsComponent>(comp.DestinationStation, out var stationComp) // Quantum Blue - Get StationArrivalsComponent from shuttle's station
                && xform.MapUid != stationComp.Arrivals) // Quantum Blue - arrivalsXform.MapUid > stationComp.Arrivals
            {
                if (stationComp.Arrivals.HasValue && !Deleted(stationComp.Arrivals)) // Quantum Blue - check stationComp.Arrivals exists, previous was arrivals.IsValid()
                    _shuttles.FTLToDock(uid, shuttle, stationComp.Arrivals.Value); // Quantum Blue - arrivals > stationComp.Arrivals.Value

                comp.NextArrivalsTime = _timing.CurTime + TimeSpan.FromSeconds(tripTime);
            }
            // Go to station
            else
            {
                var targetGrid = _station.GetLargestGrid(comp.DestinationStation); // QuantumBlue - Station > DestinationStation

                if (targetGrid != null)
                    _shuttles.FTLToDock(uid, shuttle, targetGrid.Value);

                // The ArrivalsCooldown includes the trip there, so we only need to add the time taken for
                // the trip back.
                comp.NextArrivalsTime = _timing.CurTime + TimeSpan.FromSeconds(
                    _cfgManager.GetCVar(CCVars.ArrivalsCooldown) + tripTime);
            }

            comp.NextTransfer += TimeSpan.FromSeconds(_cfgManager.GetCVar(CCVars.ArrivalsCooldown));
        }
    }

    // Quantum Blue - Arrivals is now setup on station init
    // private void OnRoundStarting(RoundStartingEvent ev)
    // {
    //     // Setup arrivals station
    //     if (!Enabled)
    //         return;

    //     SetupArrivalsStation();
    // }
    // End Quantum Blue

    private void SetupArrivalsStation(EntityUid ent, ArrivalsDefinition def) // Quantum Blue - specify station we are setting up arrivals for, and the specific arrivals
    {
        // Quantum Blue - Check if this arrivals station already exists. If it does, get da fuck outta here
        var arrivalsID = def.ArrivalsID ?? def.ArrivalsProto;
        if (arrivalsID == null)
            return;

        if (TryGetArrivalsByID(arrivalsID, out _))
            return;

        if (!_protoManager.TryIndex(def.ArrivalsProto, out var prototype)
            || prototype.Stations.Count == 0)
            return;

        // Quantum Blue - If the arrivals map has more than one station, we need to make sure the arrivalsID is set to one of them so we know where to send the shuttle
        // If there is just one station, we can infer that we're sending the shuttles there
        if (prototype.Stations.Count > 1)
        {
            var found = false;
            foreach (var station in prototype.Stations.Values)
            {
                if (station.StationComponentOverrides.TryGetComponent<ArrivalsSourceComponent>(_componentFactory, out var comp)
                    && comp.ArrivalsID == arrivalsID)
                {
                    found = true;
                    break;
                }
            }
            if (!found)
                return;
        }

        // Quantum Blue - Set up arrivals as a gamemap, rather than spawning the grid in a blank spacemap
        _ticker.LoadGameMap(prototype, out var mapId);
        // var path = new ResPath(_cfgManager.GetCVar(CCVars.ArrivalsMap));
        // _mapSystem.CreateMap(out var mapId, runMapInit: false);
        // End Quantum Blue
        var mapUid = _mapSystem.GetMap(mapId);

        // Quantum Blue - No grid loading, name handled by LoadGameMap
        // if (!_loader.TryLoadGrid(mapId, path, out var grid))
        //     return;

        // _metaData.SetEntityName(mapUid, Loc.GetString("map-name-terminal"));
        // End Quantum Blue

        // Quantum Blue - If we have only one station, ensure that it has the ID specified
        // TODO: Get the station data component and set the ID??
        EnsureComp<ArrivalsSourceComponent>(grid.Value);
        EnsureComp<ProtectedGridComponent>(grid.Value);
        EnsureComp<PreventPilotComponent>(grid.Value);

        // Quantum Blue - Biomes now handled by station/gamemap prototypes
        // // Setup planet arrivals if relevant
        // if (_cfgManager.GetCVar(CCVars.ArrivalsPlanet))
        // {
        //     var template = _random.Pick(_arrivalsBiomeOptions);
        //     _biomes.EnsurePlanet(mapUid, _protoManager.Index(template));
        //     var restricted = new RestrictedRangeComponent
        //     {
        //         Range = 32f
        //     };
        //     AddComp(mapUid, restricted);
        // }
        // End Quantum Blue

        _mapSystem.InitializeMap(mapId);

        // Quantum Blue - Stations handled individually and shuttles elsewhere
        // // Handle roundstart stations.
        // var query = AllEntityQuery<StationArrivalsComponent>();

        // while (query.MoveNext(out var uid, out var comp))
        // {
        //     SetupShuttle(uid, comp);
        // }
        // End Quantum Blue
    }

    private void SetArrivals(bool obj)
    {
        Enabled = obj;

        if (Enabled)
        {
            // SetupArrivalsStation(); Quantum Blue - this is now run per station * number of arrivals definitions
            var query = AllEntityQuery<StationArrivalsComponent>();

            while (query.MoveNext(out var sUid, out var comp))
            {
                // Quantum Blue - Rather than just setting up a shuttle for each station, we set up each specified arrivals station and shuttle in the component
                foreach (var arrivalsDef in comp.Arrivals)
                {
                    SetupArrivalsStation(sUid, arrivalsDef);
                    SetupShuttle(sUid, arrivalsDef);
                }
                // End Quantum Blue
            }
        }
        // Quantum Blue - Don't delete the arrivals maps; they may be used for other things, and we can reuse them if they are re-enabled.
        // else
        // {
        //     var sourceQuery = AllEntityQuery<ArrivalsSourceComponent>();

        //     while (sourceQuery.MoveNext(out var uid, out _))
        //     {
        //         QueueDel(uid);
        //     }

        //     var shuttleQuery = AllEntityQuery<ArrivalsShuttleComponent>();

        //     while (shuttleQuery.MoveNext(out var uid, out _))
        //     {
        //         QueueDel(uid);
        //     }
        // }
        // End Quantum Blue
    }

    private void OnStationPostInit(EntityUid uid, StationArrivalsComponent component, ref StationPostInitEvent args)
    {
        if (!Enabled)
            return;

        // If it's a latespawn station then this will QUANTUM BLUE SUCCEED BECAUSE I DID IT BETTER! :D
        // Quantum Blue - Instead of just setting up a shuttle to The arrivals station, set up each arrivals station and shuttle defined in the component
        foreach (var arrivalsDef in component.Arrivals)
        {
            SetupArrivalsStation(uid, arrivalsDef);
            SetupShuttle(uid, arrivalsDef);
        }
        // End Quantum Blue
    }

    // Quantum Blue - Prevent multiple Arrivals stations sharing the same id.
    private void OnArrivalsPostInit(EntityUid uid, ArrivalsSourceComponent component, ref StationPostInitEvent args)
    {
        var arrivalsQuery = EntityQueryEnumerator<ArrivalsSourceComponent>();

        while (arrivalsQuery.MoveNext(out var stationUid, out var comp))
        {
            if (comp.ArrivalsID == component.ArrivalsID
                && stationUid != uid)
            {
                RemComp<ArrivalsSourceComponent>(uid);
            }
        }
    }
    // End Quantum Blue

    private void SetupShuttle(EntityUid uid, ArrivalsDefinition def) // Quantum Blue - instead of using the StationArrivalsComponent, use an ArrivalsDefinition
    {
        if (!Deleted(def.Shuttle)) // Quantum Blue - component > def
            return;

        // Spawn arrivals on a dummy map then dock it to the source.
        var dummpMapEntity = _mapSystem.CreateMap(out var dummyMapId);

        var arrivalsID = def.ArrivalsID ?? def.ArrivalsProto.ToString(); // Quantum Blue - Get the arrivalsID, or default to ProtoId if one isn't specified.

        if (TryGetArrivalsByID(arrivalsID, out var arrivals) && // Quantum Blue - use TryGetArrivalsById instead of TryGetArrivals
            _loader.TryLoadGrid(dummyMapId, def.ShuttlePath, out var shuttle))
        {
            def.Shuttle = shuttle.Value; // Quantum Blue - component > def
            var shuttleComp = Comp<ShuttleComponent>(def.Shuttle); // Quantum Blue - component > def
            var arrivalsComp = EnsureComp<ArrivalsShuttleComponent>(def.Shuttle); // Quantum Blue - component > def
            arrivalsComp.DestinationStation = uid; // Quantum Blue - Station > DestinationStation
            arrivalsComp.ArrivalsStation = arrivals; // Quantum Blue - The shuttle knows where it is because it knows where it isn't.
            EnsureComp<ProtectedGridComponent>(uid);
            _shuttles.FTLToDock(def.Shuttle, shuttleComp, arrivals, hyperspaceTime: RoundStartFTLDuration); // Quantum Blue - component > def
            arrivalsComp.NextTransfer = _timing.CurTime + TimeSpan.FromSeconds(_cfgManager.GetCVar(CCVars.ArrivalsCooldown));
        }

        // Don't start the arrivals shuttle immediately docked so power has a time to stabilise?
        var timer = AddComp<TimedDespawnComponent>(dummpMapEntity);
        timer.Lifetime = 15f;
    }
}
