using DeskPet.Core.Economy;
using DeskPet.Core.Persistence;

namespace DeskPet.Core.Tests;

public class SaveSchemaTests
{
    [Fact]
    public void Current_save_version_is_11()
    {
        var save = new PetSaveData();
        Assert.Equal(PetSaveVersions.Current, save.SaveVersion);
        Assert.Equal(11, PetSaveVersions.Current);
    }

    [Fact]
    public void Migrate_v1_zero_window_to_unset()
    {
        var migrator = new SaveMigrator();
        var migrated = migrator.Migrate(new PetSaveData
        {
            SaveVersion = 1,
            Window = new WindowSave { Left = 0, Top = 0 }
        });

        Assert.Equal(11, migrated.SaveVersion);
        Assert.Null(migrated.Window.Left);
        Assert.Null(migrated.Window.Top);
    }

    [Fact]
    public void Migrate_v2_builds_discovery_entries_from_ids()
    {
        var stamp = DateTimeOffset.Parse("2026-08-01T10:00:00Z");
        var migrator = new SaveMigrator();
        var migrated = migrator.Migrate(new PetSaveData
        {
            SaveVersion = 2,
            SavedAtUtc = stamp,
            Progress = new ProgressSave
            {
                DiscoveredSecretIds = ["secret.hungry"],
                UnlockedLoreIds = ["lore.first-word"]
            }
        });

        Assert.Equal(11, migrated.SaveVersion);
        Assert.Contains(migrated.Progress.SecretDiscoveries,
            d => d.Id == "secret.hungry" && d.DiscoveredAtUtc == stamp);
        Assert.Contains(migrated.Progress.LoreDiscoveries,
            d => d.Id == "lore.first-word" && d.DiscoveredAtUtc == stamp);
        Assert.Contains("secret.hungry", migrated.Progress.DiscoveredSecretIds);
        Assert.Contains("lore.first-word", migrated.Progress.UnlockedLoreIds);
    }

    [Fact]
    public void Migrate_v3_to_v4_keeps_resources_and_owned_lists()
    {
        var migrator = new SaveMigrator();
        var migrated = migrator.Migrate(new PetSaveData
        {
            SaveVersion = 3,
            Progress = new ProgressSave
            {
                Resources = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    [ResourceIds.Coins] = 3
                }
            }
        });

        Assert.Equal(11, migrated.SaveVersion);
        Assert.Equal(3, migrated.Progress.Resources[ResourceIds.Coins]);
        Assert.Empty(migrated.Progress.OwnedItemIds);
        Assert.Empty(migrated.Progress.UnlockedBlueprintIds);
    }

    [Fact]
    public void Migrate_v4_to_v5_keeps_settings_defaults()
    {
        var migrator = new SaveMigrator();
        var migrated = migrator.Migrate(new PetSaveData
        {
            SaveVersion = 4,
            Settings = new SettingsSave { SoundEnabled = true, Autostart = true }
        });

        Assert.Equal(11, migrated.SaveVersion);
        Assert.True(migrated.Settings.SoundEnabled);
        Assert.True(migrated.Settings.Autostart);
        Assert.True(migrated.Settings.ToggleVisibilityHotkeyEnabled);
        Assert.False(migrated.Settings.OnboardingCompleted);
    }

    [Fact]
    public void Migrate_v5_to_v6_adds_dream_discoveries()
    {
        var migrator = new SaveMigrator();
        var migrated = migrator.Migrate(new PetSaveData { SaveVersion = 5 });
        Assert.Equal(11, migrated.SaveVersion);
        Assert.Empty(migrated.Progress.DreamDiscoveries);
        Assert.Empty(migrated.Progress.UnlockedDreamIds);
    }

    [Fact]
    public void Migrate_v6_to_v7_seeds_activity_from_lifetime()
    {
        var migrator = new SaveMigrator();
        var migrated = migrator.Migrate(new PetSaveData
        {
            SaveVersion = 6,
            Progress = new ProgressSave { LifetimeClicks = 42, LifetimeKeys = 7 }
        });

        Assert.Equal(11, migrated.SaveVersion);
        Assert.Equal(42, migrated.Progress.Activity.LifetimeClicks);
        Assert.Equal(7, migrated.Progress.Activity.LifetimeKeys);
        Assert.Equal(0, migrated.Progress.Activity.LifetimeWords);
    }

    [Fact]
    public void Migrate_v7_to_v8_seeds_thirst_default()
    {
        var migrator = new SaveMigrator();
        var migrated = migrator.Migrate(new PetSaveData
        {
            SaveVersion = 7,
            Needs = new NeedsSave { Hunger = 0.5f, Mood = 0.6f, Energy = 0.4f, Thirst = 0f, Trust = 0.2f }
        });

        Assert.Equal(11, migrated.SaveVersion);
        Assert.Equal(0.7f, migrated.Needs.Thirst);
        Assert.Equal(0.5f, migrated.Needs.Hunger);
    }

    [Fact]
    public void Migrate_v8_to_v9_keeps_quiet_hours_defaults()
    {
        var migrator = new SaveMigrator();
        var migrated = migrator.Migrate(new PetSaveData { SaveVersion = 8 });
        Assert.Equal(11, migrated.SaveVersion);
        Assert.False(migrated.Settings.QuietHoursEnabled);
        Assert.Equal(22, migrated.Settings.QuietHoursStartHour);
        Assert.Equal(8, migrated.Settings.QuietHoursEndHour);
        Assert.Equal(0.55, migrated.Settings.QuietOpacity);
    }

    [Fact]
    public void Migrate_v9_to_v10_keeps_secrets_enabled_default()
    {
        var migrator = new SaveMigrator();
        var migrated = migrator.Migrate(new PetSaveData { SaveVersion = 9 });
        Assert.Equal(11, migrated.SaveVersion);
        Assert.True(migrated.Settings.SecretsEnabled);
    }

    [Fact]
    public void Migrate_v10_to_v11_seeds_secret_entry_counts()
    {
        var migrator = new SaveMigrator();
        var migrated = migrator.Migrate(new PetSaveData
        {
            SaveVersion = 10,
            Progress = new ProgressSave
            {
                DiscoveredSecretIds = ["secret.hungry", "secret.walk"],
                SecretDiscoveries =
                [
                    new DiscoveryEntry("secret.hungry", DateTimeOffset.Parse("2026-08-01T10:00:00Z"))
                ]
            }
        });

        Assert.Equal(11, migrated.SaveVersion);
        Assert.Equal(1, migrated.Progress.SecretEntryCounts["secret.hungry"]);
        Assert.Equal(1, migrated.Progress.SecretEntryCounts["secret.walk"]);
    }

    [Fact]
    public void Default_needs_are_within_0_1()
    {
        var needs = new NeedsSave();
        Assert.InRange(needs.Hunger, 0f, 1f);
        Assert.InRange(needs.Mood, 0f, 1f);
        Assert.InRange(needs.Energy, 0f, 1f);
        Assert.InRange(needs.Thirst, 0f, 1f);
        Assert.InRange(needs.Trust, 0f, 1f);
    }
}
