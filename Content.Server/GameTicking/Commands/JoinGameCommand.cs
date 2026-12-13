using Content.Server.Administration.Managers;
using Content.Server.Preferences.Managers;
using Content.Server.Station.Systems;
using Content.Shared.Administration;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Roles;
using Robust.Shared.Configuration;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;

//Funky rewrite

namespace Content.Server.GameTicking.Commands
{
    [AnyCommand]
    sealed class JoinGameCommand : IConsoleCommand
    {
        [Dependency] private readonly IEntityManager _entManager = default!;
        [Dependency] private readonly IPrototypeManager _prototypeManager = default!;
        [Dependency] private readonly IAdminManager _adminManager = default!;
        [Dependency] private readonly IConfigurationManager _cfg = default!;
        [Dependency] private readonly ILogManager _logManager = default!;
        [Dependency] private readonly IServerPreferencesManager _preferencesManager = default!;

        private readonly ISawmill _sawmill;

        public string Command => "joingame";
        public string Description => "";
        public string Help => "";

        public JoinGameCommand()
        {
            IoCManager.InjectDependencies(this);

            _sawmill = _logManager.GetSawmill("security");
        }

        public void Execute(IConsoleShell shell, string argStr, string[] args)
        {
            if (args.Length is not (2 or 3))
            {
                shell.WriteError(Loc.GetString("shell-wrong-arguments-number"));
                return;
            }

            var player = shell.Player;

            if (player == null)
            {
                return;
            }

            var ticker = _entManager.System<GameTicker>();
            var stationJobs = _entManager.System<StationJobsSystem>();

            if (ticker.PlayerGameStatuses.TryGetValue(player.UserId, out var status) && status == PlayerGameStatus.JoinedGame)
            {
                _sawmill.Info($"{player.Name} ({player.UserId}) attempted to latejoin while in-game.");
                shell.WriteError($"{player.Name} is not in the lobby. This incident will be reported.");
                return;
            }

            if (ticker.RunLevel == GameRunLevel.PreRoundLobby)
            {
                shell.WriteLine("Round has not started.");
                return;
            }
            else if (ticker.RunLevel == GameRunLevel.InRound)
            {
                var id = args.Length == 3 ? args[1] : args[0];

                if (!int.TryParse(args[^1], out var sid))
                {
                    shell.WriteError(Loc.GetString("shell-argument-must-be-number"));
                    return;
                }

                var station = _entManager.GetEntity(new NetEntity(sid));
                // QB start - Reject unknown jobs before checking station slots.
                if (!_prototypeManager.TryIndex<JobPrototype>(id, out var jobPrototype))
                {
                    shell.WriteError(Loc.GetString("game-ticker-player-no-jobs-available-when-joining"));
                    return;
                }

                if (!stationJobs.TryGetJobSlot(station, jobPrototype, out var slots) || slots == 0)
                {
                    shell.WriteLine($"{jobPrototype.LocalizedName} has no available slots.");
                    return;
                }
                // QB end

                if (args.Length == 3)
                {
                    if (!int.TryParse(args[0], out var charSlot))
                    {
                        shell.WriteError(Loc.GetString("shell-argument-must-be-number"));
                        return;
                    }

                    // QB start - Only resolve slots owned by the joining player.
                    if (!_preferencesManager.TryGetCachedPreferences(player.UserId, out var preferences) ||
                        !preferences.TryGetHumanoidInSlot(charSlot, out var humanoid))
                    {
                        shell.WriteError(Loc.GetString("game-ticker-player-no-character-for-job-available-when-joining", ("job", jobPrototype.LocalizedName)));
                        return;
                    }

                    ticker.MakeJoinGame(player, humanoid, station, id);
                }
                else
                {
                    ticker.MakeJoinGame(player, station, id);
                }

                if (ticker.UserHasJoinedGame(player) && _adminManager.IsAdmin(player) && _cfg.GetCVar(CCVars.AdminDeadminOnJoin))
                    _adminManager.DeAdmin(player);
                // QB end
                return;
            }

            ticker.MakeJoinGame(player, EntityUid.Invalid);
        }
    }
}
