using UnityEngine;

public enum RaceMode { SinglePlayer, VsAI, Online }
public enum AIDifficulty { Easy, Medium, Hard }

public static class GameConfig
{
    public const string HomeScene = "MainMenu";
    public const string RaceScene = "Assets/Scenes/R33Ridge.unity";

    public static RaceMode SelectedMode { get; private set; }
    public static bool Online => SelectedMode == RaceMode.Online;
    public static AIDifficulty SelectedDifficulty { get; private set; } = AIDifficulty.Medium;
    public static bool HasMenuSelection { get; private set; }
    public static void SelectRace(RaceMode mode, AIDifficulty difficulty = AIDifficulty.Medium)
    {
        SelectedMode = mode;
        SelectedDifficulty = difficulty;
        HasMenuSelection = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        SelectedMode = RaceMode.SinglePlayer;
        SelectedDifficulty = AIDifficulty.Medium;
        HasMenuSelection = false;
    }
}
