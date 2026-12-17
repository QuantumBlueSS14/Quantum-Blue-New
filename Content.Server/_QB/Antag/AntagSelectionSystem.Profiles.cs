// QB - Multi-character queueing. Keep rule definitions and assignment counts out of profile selection.
using System.Linq;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Antag;

public sealed partial class AntagSelectionSystem
{
    // Arrivals can defer selection until the shuttle docks. Keep the original opt-ins across randomization.
    private readonly Dictionary<EntityUid, HumanoidCharacterProfile> _spawnProfiles = new();

    public void SetSpawnProfile(EntityUid mob, HumanoidCharacterProfile profile)
    {
        _spawnProfiles[mob] = profile;
    }

    private bool HasEligibleProfile(ICommonSession session, EntityUid? mob, PlayerPreferences prefs,
        IEnumerable<ProtoId<AntagPrototype>> roles)
    {
        if (mob is { } uid && _spawnProfiles.TryGetValue(uid, out var spawned))
            return HasEligibleRole(session, spawned, roles);

        return prefs.Characters.Values.OfType<HumanoidCharacterProfile>()
            .Any(profile => profile.Enabled && HasEligibleRole(session, profile, roles));
    }

    // Each group represents one assignment. A character must qualify for at least one role in every group.
    internal IEnumerable<HumanoidCharacterProfile> GetQueuedProfiles(
        ICommonSession session,
        ProtoId<JobPrototype> job,
        IReadOnlyList<HashSet<ProtoId<AntagPrototype>>> roleGroups)
    {
        if (!_pref.TryGetCachedPreferences(session.UserId, out var prefs) ||
            !AllowsQueuedJob(job, roleGroups.Count != 0))
            yield break;

        foreach (var character in prefs.Characters.Values)
        {
            if (character is not HumanoidCharacterProfile { Enabled: true } profile ||
                !profile.JobPreferences.Contains(job) || !_playTime.MeetsJobRequirements(session, job, profile))
                continue;

            if (roleGroups.All(roles => HasEligibleRole(session, profile, roles)))
                yield return profile;
        }
    }

    public HumanoidCharacterProfile? PickAntagProfile(ICommonSession session, List<ProtoId<AntagPrototype>> roles)
    {
        if (roles.Count == 0 || !_pref.TryGetCachedPreferences(session.UserId, out var prefs))
            return null;

        var candidates = prefs.Characters.Values.OfType<HumanoidCharacterProfile>()
            .Where(profile => profile.Enabled && HasEligibleRole(session, profile, roles))
            .ToList();
        return candidates.Count == 0 ? null : RobustRandom.Pick(candidates);
    }

    private bool HasEligibleRole(ICommonSession session, HumanoidCharacterProfile profile, IEnumerable<ProtoId<AntagPrototype>> roles)
    {
        return roles.Any(role =>
            profile.AntagPreferences.Contains(role) &&
            !_ban.IsRoleBanned(session, new List<ProtoId<AntagPrototype>> { role }) &&
            _playTime.MeetsAntagRequirements(session, role, profile));
    }
}
