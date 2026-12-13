// SPDX-FileCopyrightText: 2020 DamianX <DamianX@users.noreply.github.com>
// SPDX-FileCopyrightText: 2020 Víctor Aguilera Puerto <zddm@outlook.es>
// SPDX-FileCopyrightText: 2021 Acruid <shatter66@gmail.com>
// SPDX-FileCopyrightText: 2021 DrSmugleaf <DrSmugleaf@users.noreply.github.com>
// SPDX-FileCopyrightText: 2021 Leo <lzimann@users.noreply.github.com>
// SPDX-FileCopyrightText: 2021 Metal Gear Sloth <metalgearsloth@gmail.com>
// SPDX-FileCopyrightText: 2021 mirrorcult <notzombiedude@gmail.com>
// SPDX-FileCopyrightText: 2022 metalgearsloth <metalgearsloth@gmail.com>
// SPDX-FileCopyrightText: 2022 mirrorcult <lunarautomaton6@gmail.com>
// SPDX-FileCopyrightText: 2024 Pieter-Jan Briers <pieterjan.briers+git@gmail.com>
// SPDX-FileCopyrightText: 2024 metalgearsloth <31366439+metalgearsloth@users.noreply.github.com>
// SPDX-FileCopyrightText: 2025 taydeo <td12233a@gmail.com>
// SPDX-FileCopyrightText: 2025 Quantum-cross <7065792+Quantum-cross@users.noreply.github.com>
//
// SPDX-License-Identifier: MIT

//Funky - Queue
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Client.Lobby;

public sealed partial class ClientPreferencesManager
{
    public void SetCharacterEnable(int slot, bool enable = true)
    {
        if (!Preferences.Characters.TryGetValue(slot, out var characterProfile))
            return;
        if (characterProfile is not HumanoidCharacterProfile profile)
            return;

        var characters = new Dictionary<int, ICharacterProfile>(Preferences.Characters)
        {
            [slot] = new HumanoidCharacterProfile(profile) {Enabled = enable},
        };
        Preferences = new PlayerPreferences(characters, Preferences.SelectedCharacterIndex, Preferences.AdminOOCColor, Preferences.JobPriorities, Preferences.ConstructionFavorites); // QB

        var msg = new MsgSetCharacterEnable
        {
            CharacterIndex = slot,
            EnabledValue = enable,
        };
        _netManager.ClientSendMessage(msg);
    }

    public void UpdateJobPriorities(Dictionary<ProtoId<JobPrototype>, JobPriority> jobPriorities)
    {
        Preferences = new PlayerPreferences(Preferences.Characters,
            Preferences.SelectedCharacterIndex,
            Preferences.AdminOOCColor,
            jobPriorities,
            Preferences.ConstructionFavorites); // QB
        var msg = new MsgUpdateJobPriorities
        {
            JobPriorities = jobPriorities,
        };
        _netManager.ClientSendMessage(msg);
    }
}
