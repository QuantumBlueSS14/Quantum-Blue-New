namespace Content.Server.QB.Slasher.Components;

/// <summary>
/// Configuration for Slasher victory-sequence presentation and round end timing.
/// </summary>
[RegisterComponent, Access(typeof(Content.Server.QB.Slasher.SlasherVictorySystem))]
public sealed partial class SlasherVictoryConfigComponent : Component
{
    /// <summary>
    /// Delay before the round ends after Slasher victory sequence fires.
    /// </summary>
    [DataField]
    public TimeSpan VictoryRoundEndDelay = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Lobby music collection used for Slasher victory round end.
    /// </summary>
    [DataField]
    public string VictoryLobbyMusicCollection = "SlasherVictoryRoundEnd";
}
