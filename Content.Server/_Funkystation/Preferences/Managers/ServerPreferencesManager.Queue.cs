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

//Funky - Queue
using System.Linq;
using System.Threading.Tasks;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Server.Player;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server.Preferences.Managers;

public sealed partial class ServerPreferencesManager
{
    public async Task DeleteProfile(NetUserId userId, int slot)
    {
        if (!_cachedPlayerPrefs.TryGetValue(userId, out var prefsData) || !prefsData.PrefsLoaded)
        {
            Logger.WarningS("prefs", $"User {userId} tried to modify preferences before they loaded.");
            return;
        }

        if (slot < 0 || slot >= MaxCharacterSlots)
            return;

        var curPrefs = prefsData.Prefs!;
        var session = _playerManager.GetSessionById(userId);

        // If they try to delete the slot they have selected then we switch to another one.
        // Of course, that's only if they HAVE another slot.
        int? nextSlot = null;
        if (curPrefs.SelectedCharacterIndex == slot)
        {
            // That ! on the end is because Rider doesn't like .NET 5.
            var (ns, profile) = curPrefs.Characters.FirstOrDefault(p => p.Key != slot)!;
            if (profile == null)
                return;

            nextSlot = ns;
        }

        var profiles = new Dictionary<int, ICharacterProfile>(curPrefs.Characters);
        profiles.Remove(slot);

        prefsData.Prefs = new PlayerPreferences(profiles, nextSlot ?? curPrefs.SelectedCharacterIndex, curPrefs.AdminOOCColor, curPrefs.JobPriorities, curPrefs.ConstructionFavorites); // QB
        NotifyQueueChanged(session, curPrefs, prefsData.Prefs); // QB

        if (!ShouldStorePrefs(session.Channel.AuthType))
            return;

        if (nextSlot != null)
            await _db.DeleteSlotAndSetSelectedIndex(userId, slot, nextSlot.Value);
        else
            await _db.SaveCharacterSlotAsync(userId, null, slot);
    }

    private async void HandleSetCharacterEnableMessage(MsgSetCharacterEnable message)
    {
        var slot = message.CharacterIndex;
        var val = message.EnabledValue;

        var userId = message.MsgChannel.UserId;

        if (!_cachedPlayerPrefs.TryGetValue(userId, out var prefsData) || !prefsData.PrefsLoaded)
        {
            Logger.WarningS("prefs", $"User {userId} tried to modify preferences before they loaded.");
            return;
        }

        var curPrefs = prefsData.Prefs!;
        var session = _playerManager.GetSessionById(userId);

        if (!curPrefs.Characters.TryGetValue(slot, out var characterProfile))
        {
            // Non-existent slot.
            return;
        }

        if (characterProfile is not HumanoidCharacterProfile profile)
            return;

        // QB start - Queue membership does not change the character selected in the editor.
        profile = new HumanoidCharacterProfile(profile) { Enabled = val };
        var profiles = new Dictionary<int, ICharacterProfile>(curPrefs.Characters)
        {
            [slot] = profile,
        };

        prefsData.Prefs = new PlayerPreferences(profiles, curPrefs.SelectedCharacterIndex, curPrefs.AdminOOCColor, curPrefs.JobPriorities, curPrefs.ConstructionFavorites);
        NotifyQueueChanged(session, curPrefs, prefsData.Prefs);
        // QB end

        if (ShouldStorePrefs(session.Channel.AuthType))
            await _db.SaveCharacterSlotAsync(userId, profile, slot);
    }

    private async void HandleUpdateJobPrioritiesMessage(MsgUpdateJobPriorities message)
    {
        // QB start - Ignore missing data but allow an empty dictionary to clear priorities.
        if (message.JobPriorities is null)
            return;
        // QB end

        await SetJobPriorities(message.MsgChannel.UserId, message.JobPriorities);
    }

    public async Task SetJobPriorities(NetUserId userId, Dictionary<ProtoId<JobPrototype>, JobPriority> jobPriorities)
    {
        if (!_cachedPlayerPrefs.TryGetValue(userId, out var prefsData) || !prefsData.PrefsLoaded)
        {
            Logger.WarningS("prefs", $"User {userId} tried to modify preferences before they loaded.");
            return;
        }

        var curPrefs = prefsData.Prefs!;
        var session = _playerManager.GetSessionById(userId);

        // QB - Share the validated priorities between the cache, ready manifest and database.
        jobPriorities = SanitizeJobPriorities(jobPriorities, _dependencies.Resolve<IPrototypeManager>());
        prefsData.Prefs = new PlayerPreferences(curPrefs.Characters,
            curPrefs.SelectedCharacterIndex,
            curPrefs.AdminOOCColor,
            jobPriorities,
            curPrefs.ConstructionFavorites); // QB

        NotifyQueueChanged(session, curPrefs, prefsData.Prefs); // QB
        if (ShouldStorePrefs(session.Channel.AuthType))
            await _db.SaveJobPrioritiesAsync(userId, jobPriorities);
    }
}
