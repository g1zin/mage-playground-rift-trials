using System;

// Per-player, in-memory progression. No scene references, input or persistent save data.
public sealed class PlayerExperienceState
{
    public const int MaximumLevel = 99;
    private readonly int firstLevelCost;
    private readonly int costIncreasePerLevel;
    public int Level { get; private set; } = 1;
    public long TotalExperience { get; private set; }
    public int AvailableTalentPoints { get; private set; }
    public int TotalTalentPointsEarned { get; private set; }
    public int TotalTalentPointsSpent { get; private set; }
    public bool IsAtLevelCap => Level == MaximumLevel;
    public long MaximumExperience => ExperienceRequiredForLevel(MaximumLevel);
    public long ExperienceInLevel => IsAtLevelCap ? 0 : TotalExperience - ExperienceRequiredForLevel(Level);
    public long ExperienceToNextLevel => IsAtLevelCap ? 0 : CostForLevel(Level);

    public PlayerExperienceState(int firstLevelCost = 100, int costIncreasePerLevel = 25)
    {
        if (firstLevelCost <= 0) throw new ArgumentOutOfRangeException(nameof(firstLevelCost));
        if (costIncreasePerLevel < 0) throw new ArgumentOutOfRangeException(nameof(costIncreasePerLevel));
        this.firstLevelCost = firstLevelCost;
        this.costIncreasePerLevel = costIncreasePerLevel;
    }

    public long ExperienceRequiredForLevel(int level)
    {
        if (level < 1 || level > MaximumLevel) throw new ArgumentOutOfRangeException(nameof(level));
        long acquiredLevels = level - 1;
        return acquiredLevels * firstLevelCost + acquiredLevels * (acquiredLevels - 1) / 2 * costIncreasePerLevel;
    }

    private long CostForLevel(int level) => firstLevelCost + (long)(level - 1) * costIncreasePerLevel;

    // Returns the number of levels acquired. Excess XP is discarded at the cap.
    public int GrantExperience(long amount)
    {
        if (amount <= 0 || IsAtLevelCap) return 0;
        TotalExperience += Math.Min(amount, MaximumExperience - TotalExperience);
        int previousLevel = Level;
        while (Level < MaximumLevel && TotalExperience >= ExperienceRequiredForLevel(Level + 1)) Level++;
        int gained = Level - previousLevel;
        AvailableTalentPoints += gained;
        TotalTalentPointsEarned += gained;
        return gained;
    }

    public bool TrySpendTalentPoint()
    {
        if (AvailableTalentPoints <= 0) return false;
        AvailableTalentPoints--;
        TotalTalentPointsSpent++;
        return true;
    }
}
