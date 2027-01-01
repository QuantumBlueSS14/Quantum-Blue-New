// QB - Round-start job candidates for multi-character queueing.
using System.Linq;
using Content.Server.Station.Events;
using Content.Shared.Preferences;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Server.Station.Systems;

public sealed partial class StationJobsSystem
{
    private List<string>? GetQueuedJobs(NetUserId player, int? weight, JobPriority? selectedPriority, bool onlyAntags)
    {
        if (!_player.TryGetSessionById(player, out var session) ||
            !_serverPreferences.TryGetCachedPreferences(player, out var prefs) ||
            _banManager.GetJobBans(player) is not { } bans)
            return null;

        var groups = _antag.GetPreSelectedAntags(session);
        if (onlyAntags && groups.Count == 0)
            return null;

        var priorities = prefs.JobPrioritiesFiltered();
        var jobs = priorities.Keys.ToList();
        var ev = new StationJobsGetCandidatesEvent(player, jobs);
        RaiseLocalEvent(ref ev);

        List<string>? available = null;
        foreach (var id in jobs)
        {
            if (!priorities.TryGetValue(id, out var priority) ||
                (selectedPriority != null && selectedPriority != priority) ||
                bans.Contains(id) ||
                !_prototypeManager.Resolve(id, out var job) ||
                (weight != null && job.Weight != weight) ||
                !_antag.GetQueuedProfiles(session, id, groups).Any())
                continue;

            available ??= new List<string>(jobs.Count);
            available.Add(id);
        }

        return available;
    }
}
