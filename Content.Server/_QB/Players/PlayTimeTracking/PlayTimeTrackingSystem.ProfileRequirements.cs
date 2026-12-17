// SPDX-FileCopyrightText: 2022 Pieter-Jan Briers <pieterjan.briers+git@gmail.com>
// SPDX-FileCopyrightText: 2022 Veritius <veritiusgaming@gmail.com>
// SPDX-FileCopyrightText: 2023 DrSmugleaf <DrSmugleaf@users.noreply.github.com>
// SPDX-FileCopyrightText: 2023 ElectroJr <leonsfriedrich@gmail.com>
// SPDX-FileCopyrightText: 2023 Jezithyr <jezithyr@gmail.com>
// SPDX-FileCopyrightText: 2023 Moony <moony@hellomouse.net>
// SPDX-FileCopyrightText: 2023 ShadowCommander <10494922+ShadowCommander@users.noreply.github.com>
// SPDX-FileCopyrightText: 2023 Skye <22365940+Skyedra@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 Aiden <aiden@djkraz.com>
// SPDX-FileCopyrightText: 2024 Cojoke <83733158+Cojoke-dot@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 DrSmugleaf <10968691+DrSmugleaf@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 Ed <96445749+TheShuEd@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 Leon Friedrich <60421075+ElectroJr@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 PJBot <pieterjan.briers+bot@gmail.com>
// SPDX-FileCopyrightText: 2024 Repo <47093363+Titian3@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 Tadeo <td12233a@gmail.com>
// SPDX-FileCopyrightText: 2024 metalgearsloth <31366439+metalgearsloth@users.noreply.github.com>
// SPDX-FileCopyrightText: 2025 Tay <td12233a@gmail.com>
// SPDX-FileCopyrightText: 2025 slarticodefast <161409025+slarticodefast@users.noreply.github.com>
// SPDX-FileCopyrightText: 2025 taydeo <td12233a@gmail.com>
//
// SPDX-License-Identifier: MIT

// QB - Profile Requirements
using System.Linq;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.Players.PlayTimeTracking;

public sealed partial class PlayTimeTrackingSystem
{
    // QB - Reuse the enabled profiles across all jobs in one eligibility check.
    private bool HasEligibleJobProfile(List<HumanoidCharacterProfile> profiles, JobPrototype job,
        Dictionary<string, TimeSpan>? playTimes)
    {
        foreach (var profile in profiles)
        {
            if (profile.JobPreferences.Contains(job.ID) &&
                JobRequirements.TryRequirementsMet(job, playTimes, out _, EntityManager, _prototypes, profile))
                return true;
        }

        return false;
    }

    private List<HumanoidCharacterProfile> GetProfilesForRoleChecks(NetUserId userId)
    {
        var prefs = _preferencesManager.GetPreferences(userId);
        return prefs.Characters.Values.OfType<HumanoidCharacterProfile>().Where(profile => profile.Enabled).ToList(); // QB
    }

    // QB start - Check requirements against the same profile that will spawn.
    public bool MeetsJobRequirements(ICommonSession player, ProtoId<JobPrototype> job, HumanoidCharacterProfile profile)
    {
        return _prototypes.TryIndex(job, out var prototype) &&
               JobRequirements.TryRequirementsMet(prototype, GetPlayTimesIfEnabled(player), out _, EntityManager, _prototypes, profile);
    }

    public bool MeetsAntagRequirements(ICommonSession player, ProtoId<AntagPrototype> role, HumanoidCharacterProfile profile)
    {
        return _prototypes.TryIndex(role, out var prototype) &&
               JobRequirements.TryRequirementsMet(_roles.GetRoleRequirements(prototype), GetPlayTimesIfEnabled(player), out _, EntityManager, _prototypes, profile);
    }
    // QB end
}
