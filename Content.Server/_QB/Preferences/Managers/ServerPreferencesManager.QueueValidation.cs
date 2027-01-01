// SPDX-FileCopyrightText: 2020 DamianX <DamianX@users.noreply.github.com>
// SPDX-FileCopyrightText: 2021 Acruid <shatter66@gmail.com>
// SPDX-FileCopyrightText: 2021 DrSmugleaf <DrSmugleaf@users.noreply.github.com>
// SPDX-FileCopyrightText: 2021 Leo <lzimann@users.noreply.github.com>
// SPDX-FileCopyrightText: 2021 Metal Gear Sloth <metalgearsloth@gmail.com>
// SPDX-FileCopyrightText: 2021 Visne <39844191+Visne@users.noreply.github.com>
// SPDX-FileCopyrightText: 2021 mirrorcult <notzombiedude@gmail.com>
// SPDX-FileCopyrightText: 2022 Flipp Syder <76629141+vulppine@users.noreply.github.com>
// SPDX-FileCopyrightText: 2022 Moony <moonheart08@users.noreply.github.com>
// SPDX-FileCopyrightText: 2022 Veritius <veritiusgaming@gmail.com>
// SPDX-FileCopyrightText: 2022 mirrorcult <lunarautomaton6@gmail.com>
// SPDX-FileCopyrightText: 2022 wrexbe <81056464+wrexbe@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 Aidenkrz <aiden@djkraz.com>
// SPDX-FileCopyrightText: 2024 DrSmugleaf <10968691+DrSmugleaf@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 Kara <lunarautomaton6@gmail.com>
// SPDX-FileCopyrightText: 2024 Leon Friedrich <60421075+ElectroJr@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 LordCarve <27449516+LordCarve@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 Nemanja <98561806+EmoGarbage404@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 Pieter-Jan Briers <pieterjan.briers+git@gmail.com>
// SPDX-FileCopyrightText: 2024 deltanedas <39013340+deltanedas@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 metalgearsloth <31366439+metalgearsloth@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 nikthechampiongr <32041239+nikthechampiongr@users.noreply.github.com>
// SPDX-FileCopyrightText: 2025 Quantum-cross <7065792+Quantum-cross@users.noreply.github.com>
// SPDX-FileCopyrightText: 2025 taydeo <td12233a@gmail.com>
//
// SPDX-License-Identifier: MIT

// QB - Queue Validation
using System.Linq;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.Preferences.Managers;

public sealed partial class ServerPreferencesManager
{
    // QB start - A slot edit can change the queue without changing global priorities.
    private void NotifyQueueChanged(Robust.Shared.Player.ICommonSession session, PlayerPreferences previous, PlayerPreferences current)
    {
        var oldJobs = previous.JobPrioritiesFiltered();
        var newJobs = current.JobPrioritiesFiltered();
        if (oldJobs.Count == newJobs.Count && oldJobs.All(pair => newJobs.GetValueOrDefault(pair.Key) == pair.Value))
            return;

        _entityManager.EventBus.QueueEvent(EventSource.Local, new PlayerJobPriorityChangedEvent(session, oldJobs, newJobs));
    }
    // QB end

    // QB start - Never is implicit. The database permits one high priority per account.
    private static Dictionary<ProtoId<JobPrototype>, JobPriority> SanitizeJobPriorities(
        IReadOnlyDictionary<ProtoId<JobPrototype>, JobPriority> requested,
        IPrototypeManager prototypes)
    {
        var result = new Dictionary<ProtoId<JobPrototype>, JobPriority>();
        var hasHigh = false;
        foreach (var (id, priority) in requested)
        {
            if (priority is not (JobPriority.Low or JobPriority.Medium or JobPriority.High) ||
                string.IsNullOrWhiteSpace(id.Id) || !prototypes.TryIndex(id, out var job) || !job.SetPreference)
                continue;

            result[id] = hasHigh && priority == JobPriority.High ? JobPriority.Medium : priority;
            hasHigh |= priority == JobPriority.High;
        }

        return result;
    }
    // QB end
}
