using System;
using UnityEngine;

public enum MageTimeOfDay { Day, Night }

// Presentation preference only. No XP, input, difficulty or progress is stored here.
public static class MageWorldTimeState
{
    public const string PreferenceKey = "Mage.World.TimeOfDay.v1";
    public static MageTimeOfDay Preferred => PlayerPrefs.GetInt(PreferenceKey, 0) == 1 ? MageTimeOfDay.Night : MageTimeOfDay.Day;
    public static MageTimeOfDay CurrentRun { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() => CurrentRun = Preferred;

    public static void Select(MageTimeOfDay value)
    {
        if(value != MageTimeOfDay.Day && value != MageTimeOfDay.Night) throw new ArgumentOutOfRangeException(nameof(value));
        PlayerPrefs.SetInt(PreferenceKey, (int)value);
        PlayerPrefs.Save();
    }

    // Capture once before scene loading; restarts and arena transitions retain this run's choice.
    public static void BeginRun() => CurrentRun = Preferred;
    internal static void RestoreRun(MageTimeOfDay value) => CurrentRun = value;
}
