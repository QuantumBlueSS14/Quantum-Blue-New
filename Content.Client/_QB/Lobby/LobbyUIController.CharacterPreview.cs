// QB - Character Preview
using System.Linq;
using Content.Shared.Clothing;
using Content.Shared.GameTicking;
using Content.Shared.Preferences;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Client.Lobby;

public sealed partial class LobbyUIController
{
    /// <summary>
    /// Gets the highest priority job for the profile.
    /// </summary>
    public JobPrototype GetPreferredJob(HumanoidCharacterProfile profile)
    {
        // QB - A sole job still supplies the preview when global priorities are unset.
        if (profile.JobPreferences.Count == 1)
            return _prototypeManager.Index<JobPrototype>(profile.JobPreferences.First());

        ProtoId<JobPrototype> preferred = SharedGameTicker.FallbackOverflowJob;
        var best = JobPriority.Never;
        if (_preferencesManager.Preferences?.JobPriorities is { } priorities)
        {
            foreach (var job in profile.JobPreferences)
            {
                if (!priorities.TryGetValue(job, out var priority) || priority <= best || priority > JobPriority.High)
                    continue;

                preferred = job;
                best = priority;
                if (best == JobPriority.High)
                    break;
            }
        }

        return _prototypeManager.Index<JobPrototype>(preferred);
    }

    public AntagPrototype? GetPreferredAntag(HumanoidCharacterProfile profile)
    {
        foreach (var antag in _prototypeManager.EnumeratePrototypes<AntagPrototype>())
        {
            if (!profile.AntagPreferences.Contains(antag.ID))
                continue;

            return antag;
        }

        return null;
    }

    public string? GetPreferredLoadoutName(HumanoidCharacterProfile profile, JobPrototype? jobProto = null)
    {
        var job = jobProto ?? GetPreferredJob(profile);
        var role = LoadoutSystem.GetJobPrototype(job.ID);
        if (!_prototypeManager.HasIndex<RoleLoadoutPrototype>(role))
            return null;

        var loadout = profile.GetLoadoutOrDefault(role, _playerManager.LocalSession, profile.Species, EntityManager, _prototypeManager);
        if (_prototypeManager.TryIndex(loadout.Role, out var roleProto) && roleProto.CanCustomizeName)
            return loadout.EntityName;

        return null;
    }
}
