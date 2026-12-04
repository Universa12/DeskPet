namespace DeskPet.Core.Persistence;

public static class PetSaveVersions
{
    public const int Current = 11;
}

public sealed record PetSaveData
{
    public int SaveVersion { get; init; } = PetSaveVersions.Current;
    public string PetId { get; init; } = "default";
    public string DisplayName { get; init; } = Simulation.SimConstants.DefaultDisplayName;
    public DateTimeOffset SavedAtUtc { get; init; }

    public NeedsSave Needs { get; init; } = new();
    public PresenceSave Presence { get; init; } = new();
    public WindowSave Window { get; init; } = new();
    public SettingsSave Settings { get; init; } = new();
    public ProgressSave Progress { get; init; } = new();
}

public sealed record NeedsSave
{
    public float Hunger { get; init; } = 0.7f;
    public float Mood { get; init; } = 0.7f;
    public float Energy { get; init; } = 0.5f;
    public float Thirst { get; init; } = 0.7f;
    public float Trust { get; init; } = 0.1f;
}

public sealed record PresenceSave
{
    public DateTimeOffset LastTickUtc { get; init; }
    public DateTimeOffset? SleepStartedUtc { get; init; }
    public DateTimeOffset LastWakeUtc { get; init; }
    public double SessionUptimeSeconds { get; init; }
}

public sealed record WindowSave
{
    public double? Left { get; init; }
    public double? Top { get; init; }
    public string? MonitorDeviceName { get; init; }
    public bool IsVisible { get; init; } = true;
}

public sealed record SettingsSave
{
    public bool DoNotDisturb { get; init; }
    public bool AutoDndOnFullscreen { get; init; } = true;
    public bool SoundEnabled { get; init; }
    public bool Autostart { get; init; }
    public bool AccumulateActivityInDnd { get; init; } = true;

    public bool ToggleVisibilityHotkeyEnabled { get; init; } = true;
    public bool OnboardingCompleted { get; init; }

    public bool SecretsEnabled { get; init; } = true;
    public bool ShowDiscoveryToasts { get; init; } = true;
    public bool ShowSecretHints { get; init; }

    public bool QuietHoursEnabled { get; init; }

    public int QuietHoursStartHour { get; init; } = 22;

    public int QuietHoursEndHour { get; init; } = 8;

    public double QuietOpacity { get; init; } = 0.55;
    public string CoatId { get; init; } = PetPreferences.DefaultCoat;
    public int PetScalePercent { get; init; } = 100;
    public bool ReduceMotion { get; init; }
    public bool ShowReactionGlyphs { get; init; } = true;
    public bool ShowAccessories { get; init; } = true;
    public int NightTintPercent { get; init; } = 100;
    public int SoundVolumePercent { get; init; } = 45;
    public string VisibilityHotkey { get; init; } = PetPreferences.DefaultHotkey;
}

public sealed record ProgressSave
{

    public long LifetimeClicks { get; init; }

    public long LifetimeKeys { get; init; }
    public ActivityStatsSave Activity { get; init; } = new();
    public double HourlyClickBudgetUsed { get; init; }
    public double HourlyResourceBudgetUsed { get; init; }
    public DateTimeOffset HourlyBudgetUtcHour { get; init; }
    public List<string> DiscoveredSecretIds { get; init; } = [];
    public List<string> UnlockedCosmeticIds { get; init; } = [];
    public List<string> UnlockedLoreIds { get; init; } = [];
    public List<string> OwnedItemIds { get; init; } = [];
    public List<string> UnlockedBlueprintIds { get; init; } = [];
    public List<DiscoveryEntry> SecretDiscoveries { get; init; } = [];
    public Dictionary<string, int> SecretEntryCounts { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public List<DiscoveryEntry> LoreDiscoveries { get; init; } = [];
    public List<DiscoveryEntry> DreamDiscoveries { get; init; } = [];
    public List<string> UnlockedDreamIds { get; init; } = [];
    public Dictionary<string, int> Resources { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public string? EquippedCosmeticId { get; init; }
}

public sealed record ActivityStatsSave
{

    public string DayLocal { get; init; } = "";

    public string MonthLocal { get; init; } = "";
    public long DayClicks { get; init; }
    public long DayKeys { get; init; }
    public long DayWords { get; init; }
    public long MonthClicks { get; init; }
    public long MonthKeys { get; init; }
    public long MonthWords { get; init; }
    public long LifetimeClicks { get; init; }
    public long LifetimeKeys { get; init; }
    public long LifetimeWords { get; init; }
}
