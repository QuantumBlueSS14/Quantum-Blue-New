//Funky - Preferences
using System.Linq;
using Content.Server.Antag.Components;
using Content.Shared.Antag;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.Antag;

public sealed partial class AntagSelectionSystem
{
    /// <summary>
    /// Return true if a player has any character that could take any antagonist in antagList.
    /// </summary>
    private bool HasAntagPreference(ICommonSession? session, ICollection<ProtoId<AntagPrototype>> antagList, AntagSelectionTime selectionTime)
    {
        if (session == null)
            return true;

        // QB start - Before job assignment, the same character must qualify for a compatible job and role.
        if (selectionTime == AntagSelectionTime.IntraPlayerSpawn)
        {
            return _pref.TryGetCachedPreferences(session.UserId, out var prefs) &&
                   prefs.JobPriorities.Keys.Any(job => HasAntagPreferenceWithJob(session, antagList, selectionTime, job));
        }
        // QB end

        return ValidAntagPreference(session, antagList.ToList()); // QB
    }

    /// <summary>
    /// Return true if a player has any antag-compatible character that also requests the given job.
    /// </summary>
    private bool HasAntagPreferenceWithJob(
        ICommonSession? session,
        ICollection<ProtoId<AntagPrototype>> antagList,
        AntagSelectionTime selectionTime,
        ProtoId<JobPrototype> job)
    {
        if (session == null)
            return true;

        var pref = _pref.GetPreferences(session.UserId);
        // QB start - One character must meet both sets of requirements.
        if (pref.JobPriorities.GetValueOrDefault(job) == JobPriority.Never ||
            selectionTime == AntagSelectionTime.IntraPlayerSpawn && !_jobs.CanBeAntag(job))
            return false;

        return pref.GetAllEnabledProfilesForJob(job).Values.Any(profile =>
            _playTime.MeetsJobRequirements(session, job, profile) && HasEligibleRole(session, profile, antagList));
        // QB end
    }

    /// <summary>
    /// Check if a player's session has any character that can become a primary antag in <paramref name="def"/>.
    /// </summary>
    public bool HasPrimaryAntagPreference(
        ICommonSession? session,
        AntagSelectionDefinition def,
        AntagSelectionTime selectionTime,
        ProtoId<JobPrototype>? job = null)
    {
        if (session == null)
            return true;

        if (def.PrefRoles.Count == 0)
            return false;

        return job is null
            ? HasAntagPreference(session, def.PrefRoles, selectionTime)
            : HasAntagPreferenceWithJob(session, def.PrefRoles, selectionTime, job.Value);
    }

    /// <summary>
    /// Check if a player's session has any character that can become a fallback antag in <paramref name="def"/>.
    /// </summary>
    public bool HasFallbackAntagPreference(ICommonSession? session, AntagSelectionDefinition def, AntagSelectionTime selectionTime)
    {
        if (session == null)
            return true;

        if (def.FallbackRoles.Count == 0)
            return false;

        return HasAntagPreference(session, def.FallbackRoles, selectionTime);
    }
}
