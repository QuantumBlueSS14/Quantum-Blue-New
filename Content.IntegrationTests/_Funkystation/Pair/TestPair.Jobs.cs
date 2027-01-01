// SPDX-FileCopyrightText: 2025 Quantum-cross <7065792+Quantum-cross@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

//Funky #1290 - Job and antagonist helpers
#nullable enable
using System.Collections.Generic;
using Content.Server.GameTicking;
using Content.Server.Preferences.Managers;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Robust.Shared.GameObjects;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Pair;

public sealed partial class TestPair
{
    public Task SetAntagPreferences(HashSet<ProtoId<AntagPrototype>> antagPreferences)
    {
        return SetAntagPreferences(Player!, antagPreferences);
    }

    public async Task SetAntagPreferences(ICommonSession player, HashSet<ProtoId<AntagPrototype>> antagPreferences)
    {
        var prefMan = Server.ResolveDependency<IServerPreferencesManager>();
        await Server.WaitPost(() =>
        {
            var profile = prefMan.GetPreferences(player.UserId).Characters[0] as HumanoidCharacterProfile;
            // QB start - Enable the slot before saving it.
            var updated = profile!.WithAntagPreferences(antagPreferences);
            updated.Enabled = true;
            prefMan.SetProfile(player.UserId, 0, updated).Wait();
            // QB end
        });
        await RunTicksSync(5); // QB
    }

    public async Task SetJobPriorities(ICommonSession player, Dictionary<ProtoId<JobPrototype>, JobPriority> jobPriorities)
    {
        var prefMan = Server.ResolveDependency<IServerPreferencesManager>();
        await Server.WaitPost(() => prefMan.SetJobPriorities(player.UserId, jobPriorities).Wait()); // QB
        await RunTicksSync(5); // QB
    }

    public Task SetJobPriorities(Dictionary<ProtoId<JobPrototype>, JobPriority> jobPriorities)
    {
        return SetJobPriorities(Player!, jobPriorities);
    }

    public async Task SetJobPreferences(HashSet<ProtoId<JobPrototype>> jobPreferences)
    {
        var prefMan = Server.ResolveDependency<IServerPreferencesManager>();
        await Server.WaitPost(() =>
        {
            var profile = prefMan.GetPreferences(Player!.UserId).Characters[0] as HumanoidCharacterProfile;
            // QB start - Enable the slot before saving it.
            var updated = profile!.WithJobPreferences(jobPreferences);
            updated.Enabled = true;
            prefMan.SetProfile(Player!.UserId, 0, updated).Wait();
            // QB end
        });
        await RunTicksSync(5); // QB
    }

    public void AssertJob(
        ProtoId<JobPrototype> job,
        ICommonSession session,
        bool isAntag = false)
    {
        AssertJob(job, session.UserId, isAntag);
    }

    public void AssertJob(ProtoId<JobPrototype> job, NetUserId? user = null, bool isAntag = false)
    {
        var jobSys = Server.System<SharedJobSystem>();
        var mindSys = Server.System<SharedMindSystem>();
        var roleSys = Server.System<SharedRoleSystem>();
        var ticker = Server.System<GameTicker>();

        user ??= Client.User!.Value;

        Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
        Assert.That(ticker.PlayerGameStatuses[user.Value], Is.EqualTo(PlayerGameStatus.JoinedGame));

        var uid = Server.PlayerMan.SessionsDict.GetValueOrDefault(user.Value)?.AttachedEntity;
        Assert.That(Server.EntMan.EntityExists(uid));
        var mind = mindSys.GetMind(uid!.Value);
        Assert.That(Server.EntMan.EntityExists(mind));
        Assert.That(jobSys.MindTryGetJobId(mind, out var actualJob));
        Assert.That(actualJob, Is.EqualTo(job));
        Assert.That(roleSys.MindIsAntagonist(mind), Is.EqualTo(isAntag));
    }
}
