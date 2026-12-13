using System;

// Infinite rotating encounters with finite per-wave work and a strict live-actor budget.
public sealed class EndlessWavePlan
{
    public const int MaximumAlive = 12, MaximumBosses = 3, MaximumWaveSize = 24;
    public int Wave { get; }
    public int Count { get; }
    public int AliveLimit { get; }
    public int BossCount { get; }
    public bool HasElite => BossCount > 0;
    public float HealthMultiplier { get; }
    public float ExperienceMultiplier { get; }
    public long CompletionExperience { get; }
    public string Theme { get; }
    readonly int pattern;
    private static readonly string[] ThemesKeys = {
        "gameplay.ground_advance", "gameplay.mixed_patrol", "gameplay.aerial_hunt", "gameplay.siege", "gameplay.vanguard",
        "gameplay.ground_assault", "gameplay.air_squadron", "gameplay.clash", "gameplay.reinforcements", "gameplay.guardians"
    };
    private static string[] Themes => RiftText.List(ThemesKeys);
    public static int ConcurrentLimit(int wave) => wave < 20 ? 6 : wave < 40 ? 8 : wave < 60 ? 10 : MaximumAlive;

    public EndlessWavePlan(int wave, float playerPower = 1)
    {
        if (wave < 1) throw new ArgumentOutOfRangeException(nameof(wave));
        Wave = wave; pattern = (wave - 1) % 10 + 1;
        Count = Math.Min(MaximumWaveSize, Math.Min(pattern + 1, 10) + Math.Min(8, (wave - 1) / 10) * 2);
        AliveLimit = ConcurrentLimit(wave);
        BossCount = pattern == 10 ? Math.Min(MaximumBosses, wave / 10) : pattern == 5 && wave >= 25 ? 1 : 0;
        Theme = BossCount > 0 && pattern != 10 ? RiftText.Get("gameplay.elite_and_escort") : Themes[pattern - 1];
        if (float.IsNaN(playerPower) || float.IsInfinity(playerPower)) playerPower = 1;
        // Only part of the build's power is matched. Investing points remains a net advantage.
        double adaptation = 1 + .35 * (Math.Sqrt(Math.Max(1, Math.Min(1000, playerPower))) - 1);
        double pressure = 1 + Math.Min(wave - 1, 10000) * .075;
        HealthMultiplier = (float)Math.Min(1000, pressure * adaptation * (pattern == 9 ? 1.12 : 1));
        ExperienceMultiplier = 1 + Math.Min(8, (wave - 1) * .035f);
        CompletionExperience = (long)Math.Round((40 + 8 * Math.Min(wave, 100)) * ExperienceMultiplier, MidpointRounding.AwayFromZero);
    }
    // 0 crawler, 1 sentinel, 2 guardian. Bosses are interleaved with their escorts.
    public int Kind(int index)
    {
        if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
        if (BossCount > 0 && index >= Count - (BossCount * 2 - 1) && (Count - 1 - index) % 2 == 0) return 2;
        if (pattern == 1 || pattern == 6) return 0;
        if (pattern == 3 || pattern == 7) return index % 3 == 0 ? 0 : 1;
        if (pattern == 4 || pattern == 9) return index % 4 == 3 ? 1 : 0;
        return index % 2;
    }
    public int ExperienceFor(int kind)
    {
        if (kind < 0 || kind > 2) throw new ArgumentOutOfRangeException(nameof(kind));
        return (int)Math.Round((kind == 0 ? 60 : kind == 1 ? 75 : 300) * ExperienceMultiplier, MidpointRounding.AwayFromZero);
    }
}
