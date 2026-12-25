// SPDX-FileCopyrightText: 2025 Quantum-cross <7065792+Quantum-cross@users.noreply.github.com>

//Funky - Ready
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client.Lobby;

public sealed partial class LobbyState
{
    private Control GetReadyButtonTooltip(Control sender)
    {
        if (!Lobby!.ReadyButton.ToggleMode)
            return new Tooltip { Text = Loc.GetString("ui-lobby-ready-button-tooltip-join-state") };
        if (!_preferences.ServerDataLoaded)
            return new Tooltip { Text = Loc.GetString("ui-lobby-ready-button-tooltip-not-loaded") };
        if (!_readyPossibleWithCharacters)
            return new Tooltip { Text = Loc.GetString("ui-lobby-ready-button-tooltip-no-possible-characters") };
        if (Lobby.ReadyButton.Pressed)
            return new Tooltip { Text = Loc.GetString("ui-lobby-ready-button-tooltip-is-ready") };
        return new Tooltip { Text = Loc.GetString("ui-lobby-ready-button-tooltip-is-not-ready") };
    }

    // QB start
    private void OnPrioritiesUpdated()
    {
        UpdateReadyAllowed();
        _userInterfaceManager.GetUIController<LobbyUIController>().ReloadCharacterSetup();
    }
    // QB end

    private void UpdateReadyAllowed()
    {
        if (!_preferences.ServerDataLoaded)
            return;

        _readyPossibleWithCharacters = (_preferences.Preferences?.JobPrioritiesFiltered().Count ?? 0) != 0;

        if (Lobby == null || !Lobby.ReadyButton.ToggleMode)
            return;

        Lobby.ReadyButton.Disabled = !_readyPossibleWithCharacters;
    }
}
