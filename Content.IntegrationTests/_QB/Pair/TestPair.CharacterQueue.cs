// SPDX-FileCopyrightText: 2023 DrSmugleaf <DrSmugleaf@users.noreply.github.com>
// SPDX-FileCopyrightText: 2023 metalgearsloth <31366439+metalgearsloth@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 Aidenkrz <aiden@djkraz.com>
// SPDX-FileCopyrightText: 2024 ElectroJr <leonsfriedrich@gmail.com>
// SPDX-FileCopyrightText: 2024 Leon Friedrich <60421075+ElectroJr@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 MilenVolf <63782763+MilenVolf@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 Tadeo <td12233a@gmail.com>
// SPDX-FileCopyrightText: 2024 Vasilis <vasilis@pikachu.systems>
// SPDX-FileCopyrightText: 2024 deltanedas <39013340+deltanedas@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 slarticodefast <161409025+slarticodefast@users.noreply.github.com>
// SPDX-FileCopyrightText: 2025 taydeo <td12233a@gmail.com>
// SPDX-FileCopyrightText: 2025 Quantum-cross <7065792+Quantum-cross@users.noreply.github.com>
//
// SPDX-License-Identifier: MIT

//Funky #1290 - Dummy player setup
#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.Server.Database;
using Content.Server.Preferences.Managers;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Pair;

public sealed partial class TestPair
{
    public Task<IEnumerable<ICommonSession>> AddDummyPlayers(Dictionary<ProtoId<JobPrototype>, JobPriority> jobPriorities, int count = 1)
    {
        return AddDummyPlayers(jobPriorities, jobPriorities.Keys, count);
    }

    public async Task<IEnumerable<ICommonSession>> AddDummyPlayers(
        Dictionary<ProtoId<JobPrototype>, JobPriority> jobPriorities,
        IEnumerable<ProtoId<JobPrototype>> jobPreferences,
        int count = 1)
    {
        var prefMan = Server.ResolveDependency<IServerPreferencesManager>();
        var dbMan = Server.ResolveDependency<UserDbDataManager>();

        var sessions = await Server.AddDummySessions(count);
        await RunTicksSync(5);
        // QB start - Configure dummy sessions on the server thread.
        await Server.WaitPost(() =>
        {
            var tasks = sessions.Select(s =>
            {
                dbMan.WaitLoadComplete(s).Wait();
                var newProfile = HumanoidCharacterProfile.Random().WithJobPreferences(jobPreferences); // QB
                newProfile.Enabled = true; // QB edit
                return Task.WhenAll(
                    prefMan.SetJobPriorities(s.UserId, jobPriorities),
                    prefMan.SetProfile(s.UserId, 0, newProfile));
            });
            Task.WhenAll(tasks).Wait();
        });
        await RunTicksSync(5);

        // QB end
        return sessions;
    }
}
