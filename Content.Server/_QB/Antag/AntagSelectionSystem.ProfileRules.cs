// QB - Translate the current rule and job APIs into character preference groups.
using System.Linq;
using Content.Server.Antag.Components;
using Content.Shared.GameTicking.Components;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.Antag;

public sealed partial class AntagSelectionSystem
{
    // QB start - The event supplies primary and fallback preferences separately.
    internal HumanoidCharacterProfile? GetSpawnProfile(in AntagSelectEntityEvent args)
    {
        if (args.Session is not { } session)
            return HumanoidCharacterProfile.RandomWithSpecies();

        var profile = PickAntagProfile(session, args.AntagRoles)
                      ?? PickAntagProfile(session, args.FallbackRoles);
        if (profile == null && args.AllowSelectedProfile)
            return _pref.GetPreferencesOrNull(session.UserId)?.SelectedCharacter as HumanoidCharacterProfile;

        return profile;
    }

    /// <summary>
    /// Checks preferences only. Assignment also checks bans and role requirements.
    /// </summary>
    public bool IsProfileEligibleForAntags(
        HumanoidCharacterProfile profile,
        List<AntagSelectionDefinition> definitions,
        ProtoId<JobPrototype> job)
    {
        if (!profile.Enabled || !profile.JobPreferences.Contains(job))
            return false;

        return GetRoleGroups(definitions).All(group => group.Any(profile.AntagPreferences.Contains));
    }

    /// <summary> QB
    /// Gets all enabled character profiles that can take every preselected antag
    /// definition while requesting the specified job.
    /// </summary>
    public IEnumerable<HumanoidCharacterProfile> GetEligibleAntagProfiles(
        ICommonSession session,
        List<AntagSelectionDefinition> definitions,
        ProtoId<JobPrototype> job)
    {
        return GetQueuedProfiles(session, job, GetRoleGroups(definitions));
    }

    private bool AllowsQueuedJob(ProtoId<JobPrototype> job, bool hasAssignments)
    {
        return !hasAssignments || _jobs.CanBeAntag(job);
    }

    private static List<HashSet<ProtoId<AntagPrototype>>> GetRoleGroups(IEnumerable<AntagSelectionDefinition> definitions)
    {
        return definitions.Select(def => def.PrefRoles.Union(def.FallbackRoles).ToHashSet()).ToList();
    }

    private bool CanAssignToCharacter(EntityUid mob, AntagSelectionDefinition def)
    {
        if (!_playerManager.TryGetSessionByEntity(mob, out var session))
            return true;

        var roles = def.PrefRoles.Concat(def.FallbackRoles);
        // QB - Prefer the queued opt-ins over randomized appearances. Admin spawns only have a base profile.
        if (_spawnProfiles.TryGetValue(mob, out var spawned))
            return HasEligibleRole(session, spawned, roles);

        if (TryComp<Content.Shared.Humanoid.HumanoidAppearanceComponent>(mob, out var body) &&
            body.BaseProfile is { } profile)
            return HasEligibleRole(session, profile, roles);

        return !_pref.TryGetCachedPreferences(session.UserId, out var prefs) ||
               HasEligibleProfile(session, mob, prefs, roles);
    }
    // QB end

    //Funky add
    /// <summary>
    /// Returns a list of AntagSelectionDefinitions that this session has been preselected for
    /// </summary>
    public List<AntagSelectionDefinition> GetPreSelectedAntagDefinitions(ICommonSession session)
    {
        var result = new List<AntagSelectionDefinition>();
        var query = QueryAllRules();
        while (query.MoveNext(out var uid, out var comp, out _))
        {
            if (HasComp<EndedGameRuleComponent>(uid))
                continue;

            foreach (var def in comp.Definitions)
            {
                if (comp.PreSelectedSessions.TryGetValue(def, out var set) && set.Contains(session))
                    result.Add(def);
            }
        }

        return result;
    }

    //Funky add
    /// <summary>
    /// Returns a list, each item being a set of AntagPrototype IDs for each Antag definition the session has been
    /// preselected for. These entries can be compared to a HumanoidCharacterProfile's AntagPreferences.
    /// </summary>
    public List<HashSet<ProtoId<AntagPrototype>>> GetPreSelectedAntags(ICommonSession session)
    {
        return GetRoleGroups(GetPreSelectedAntagDefinitions(session)); // QB
    }
}
