// SPDX-FileCopyrightText: 2020 DamianX <DamianX@users.noreply.github.com>
// SPDX-FileCopyrightText: 2020 DrSmugleaf <DrSmugleaf@users.noreply.github.com>
// SPDX-FileCopyrightText: 2020 Pieter-Jan Briers <pieterjan.briers+git@gmail.com>
// SPDX-FileCopyrightText: 2021 Leo <lzimann@users.noreply.github.com>
// SPDX-FileCopyrightText: 2021 Visne <39844191+Visne@users.noreply.github.com>
// SPDX-FileCopyrightText: 2022 wrexbe <81056464+wrexbe@users.noreply.github.com>
// SPDX-FileCopyrightText: 2025 taydeo <td12233a@gmail.com>
//
// SPDX-License-Identifier: MIT

//Funky - Queue
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Shared.Preferences;

public sealed partial class PlayerPreferences
{
    public Dictionary<ProtoId<JobPrototype>, JobPriority> JobPrioritiesFiltered()
    {
        var allCharacterJobs = new HashSet<ProtoId<JobPrototype>>();
        foreach (var profile in Characters.Values)
        {
            if (profile is not HumanoidCharacterProfile { Enabled: true } humanoid)
                continue;

            allCharacterJobs.UnionWith(humanoid.JobPreferences);
        }

        var filteredPlayerJobs = new Dictionary<ProtoId<JobPrototype>, JobPriority>();
        foreach (var (job, priority) in JobPriorities)
        {
            if (!allCharacterJobs.Contains(job))
                continue;

            filteredPlayerJobs.Add(job, priority);
        }

        return filteredPlayerJobs;
    }

    public HumanoidCharacterProfile? SelectProfileForJob(ProtoId<JobPrototype> job)
    {
        List<HumanoidCharacterProfile> pool = [];
        foreach (var profile in Characters.Values)
        {
            if (profile is not HumanoidCharacterProfile { Enabled: true } humanoid)
                continue;
            if (!humanoid.JobPreferences.Contains(job))
                continue;
            pool.Add(humanoid);
        }

        var random = IoCManager.Resolve<IRobustRandom>(); // QB
        return pool.Count == 0 ? null : random.Pick(pool);
    }

    /// <summary>
    /// Get all enabled profiles asking for a job
    /// </summary>
    public Dictionary<int, HumanoidCharacterProfile> GetAllEnabledProfilesForJob(ProtoId<JobPrototype> job)
    {
        return GetAllProfilesForJobInternal(job, onlyEnabled: true);
    }

    /// <summary>
    /// Get all profiles asking for a job
    /// </summary>
    public Dictionary<int, HumanoidCharacterProfile> GetAllProfilesForJob(ProtoId<JobPrototype> job)
    {
        return GetAllProfilesForJobInternal(job, onlyEnabled: false);
    }

    private Dictionary<int, HumanoidCharacterProfile> GetAllProfilesForJobInternal(ProtoId<JobPrototype> job, bool onlyEnabled)
    {
        var result = new Dictionary<int, HumanoidCharacterProfile>();
        foreach (var (slot, profile) in Characters)
        {
            if (profile is not HumanoidCharacterProfile humanoid)
                continue;
            if (onlyEnabled && !humanoid.Enabled)
                continue;
            if (humanoid.JobPreferences.Contains(job))
                result.Add(slot, humanoid);
        }

        return result;
    }

    /// <summary>
    /// Get any random enabled profile
    /// </summary>
    public HumanoidCharacterProfile? GetRandomEnabledProfile()
    {
        var random = IoCManager.Resolve<IRobustRandom>();
        var pool = Characters.Values.Where(p => p is HumanoidCharacterProfile { Enabled: true }).ToList();
        return pool.Count == 0 ? null : random.Pick(pool) as HumanoidCharacterProfile;
    }

    /// <summary>
    /// Given an antag, return a random enabled character asking for this antag
    /// </summary>
    public HumanoidCharacterProfile? SelectProfileForAntag(ICollection<ProtoId<AntagPrototype>> antags)
    {
        var pool = new HashSet<HumanoidCharacterProfile>();
        foreach (var profile in Characters.Values)
        {
            if (profile is not HumanoidCharacterProfile { Enabled: true } humanoid)
                continue;
            if (antags.Any(humanoid.AntagPreferences.Contains)) // QB - One entry per matching character.
                pool.Add(humanoid);
        }

        var random = IoCManager.Resolve<IRobustRandom>();
        return pool.Count == 0 ? null : random.Pick(pool);
    }

    /// <summary>
    /// Return true if the profile in the slot exists and is a HumanoidCharacterProfile
    /// </summary>
    public bool TryGetHumanoidInSlot(int slot, [NotNullWhen(true)] out HumanoidCharacterProfile? humanoid)
    {
        humanoid = null;
        if (!Characters.TryGetValue(slot, out var profile))
            return false;
        humanoid = profile as HumanoidCharacterProfile;
        return humanoid != null;
    }
}
