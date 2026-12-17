// QB - Multi-character queue and late-join checks.
using System.Linq;
using Content.Server.GameTicking.Events;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.GameTicking;

public sealed partial class GameTicker
{
    // QB start - Automatic selection only draws from eligible active characters.
    private HumanoidCharacterProfile? PickQueuedProfile(ICommonSession player, ProtoId<JobPrototype> job)
    {
        var groups = _antagSelection.GetPreSelectedAntags(player);
        var candidates = _antagSelection.GetQueuedProfiles(player, job, groups).ToList();
        return candidates.Count == 0 ? null : _robustRandom.Pick(candidates);
    }

    private bool CanJoinJob(ICommonSession player, string jobId, HumanoidCharacterProfile profile)
    {
        var bans = _banManager.GetJobBans(player.UserId);
        if (bans == null || bans.Contains(jobId))
            return false;

        var ev = new IsRoleAllowedEvent(player, [new ProtoId<JobPrototype>(jobId)], null)
        {
            Profile = profile,
        };
        RaiseLocalEvent(ref ev);
        return !ev.Cancelled;
    }
    // QB end
}
