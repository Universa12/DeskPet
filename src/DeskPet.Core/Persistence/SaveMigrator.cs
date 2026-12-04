using DeskPet.Core.Abstractions;

namespace DeskPet.Core.Persistence;

public sealed class SaveMigrator : ISaveMigrator
{
    public PetSaveData Migrate(PetSaveData data)
    {
        var version = data.SaveVersion;
        if (version <= 0)
            version = 1;

        if (version < 2)
        {
            var window = data.Window;
            if (window.Left is 0 && window.Top is 0)
                window = window with { Left = null, Top = null };

            data = data with
            {
                Window = window,
                Progress = data.Progress with
                {
                    Resources = data.Progress.Resources.Count == 0
                        ? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                        : data.Progress.Resources
                },
                SaveVersion = 2
            };
            version = 2;
        }

        if (version < 3)
        {
            var stamp = data.SavedAtUtc == default
                ? DateTimeOffset.UnixEpoch
                : data.SavedAtUtc;
            var progress = data.Progress;
            var secretDiscoveries = MergeDiscoveries(progress.SecretDiscoveries, progress.DiscoveredSecretIds, stamp);
            var loreDiscoveries = MergeDiscoveries(progress.LoreDiscoveries, progress.UnlockedLoreIds, stamp);

            data = data with
            {
                Progress = progress with
                {
                    SecretDiscoveries = secretDiscoveries,
                    LoreDiscoveries = loreDiscoveries,
                    DiscoveredSecretIds = secretDiscoveries
                        .Select(d => d.Id)
                        .OrderBy(x => x, StringComparer.Ordinal)
                        .ToList(),
                    UnlockedLoreIds = loreDiscoveries
                        .Select(d => d.Id)
                        .OrderBy(x => x, StringComparer.Ordinal)
                        .ToList()
                },
                SaveVersion = 3
            };
            version = 3;
        }

        if (version < 4)
        {
            var progress = data.Progress;
            data = data with
            {
                Progress = progress with
                {
                    OwnedItemIds = progress.OwnedItemIds ?? [],
                    UnlockedBlueprintIds = progress.UnlockedBlueprintIds ?? [],
                    Resources = progress.Resources.Count == 0
                        ? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                        : new Dictionary<string, int>(progress.Resources, StringComparer.OrdinalIgnoreCase),
                    HourlyResourceBudgetUsed = progress.HourlyResourceBudgetUsed
                },
                SaveVersion = 4
            };
            version = 4;
        }

        if (version < 5)
        {

            data = data with { SaveVersion = 5 };
            version = 5;
        }

        if (version < 6)
        {
            var progress = data.Progress;
            data = data with
            {
                Progress = progress with
                {
                    DreamDiscoveries = progress.DreamDiscoveries ?? [],
                    UnlockedDreamIds = progress.UnlockedDreamIds ?? []
                },
                SaveVersion = 6
            };
            version = 6;
        }

        if (version < 7)
        {
            var progress = data.Progress;
            var activity = progress.Activity;

            if (activity.LifetimeClicks == 0 && activity.LifetimeKeys == 0 && activity.LifetimeWords == 0)
            {
                activity = activity with
                {
                    LifetimeClicks = progress.LifetimeClicks,
                    LifetimeKeys = progress.LifetimeKeys
                };
            }

            data = data with
            {
                Progress = progress with { Activity = activity },
                SaveVersion = 7
            };
            version = 7;
        }

        if (version < 8)
        {

            var needs = data.Needs;
            var thirst = needs.Thirst > 0f ? needs.Thirst : 0.7f;
            data = data with
            {
                Needs = needs with { Thirst = thirst },
                SaveVersion = 8
            };
            version = 8;
        }

        if (version < 9)
        {

            data = data with { SaveVersion = 9 };
            version = 9;
        }

        if (version < 10)
        {

            data = data with { SaveVersion = 10 };
            version = 10;
        }

        if (version < 11)
        {
            var progress = data.Progress;
            var counts = progress.SecretEntryCounts is { Count: > 0 }
                ? new Dictionary<string, int>(progress.SecretEntryCounts, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var discovery in progress.SecretDiscoveries)
            {
                if (string.IsNullOrWhiteSpace(discovery.Id)) continue;
                counts.TryAdd(discovery.Id, 1);
            }

            foreach (var id in progress.DiscoveredSecretIds)
            {
                if (string.IsNullOrWhiteSpace(id)) continue;
                counts.TryAdd(id, 1);
            }

            data = data with
            {
                Progress = progress with { SecretEntryCounts = counts },
                SaveVersion = 11
            };
            version = 11;
        }

        return data.SaveVersion > PetSaveVersions.Current
            ? data
            : data with { SaveVersion = PetSaveVersions.Current };
    }

    private static List<DiscoveryEntry> MergeDiscoveries(
        IReadOnlyList<DiscoveryEntry>? existing,
        IReadOnlyList<string>? ids,
        DateTimeOffset fallbackUtc)
    {
        var byId = new Dictionary<string, DiscoveryEntry>(StringComparer.OrdinalIgnoreCase);
        if (existing is not null)
        {
            foreach (var entry in existing)
            {
                if (string.IsNullOrWhiteSpace(entry.Id)) continue;
                byId[entry.Id] = entry;
            }
        }

        if (ids is not null)
        {
            foreach (var id in ids)
            {
                if (string.IsNullOrWhiteSpace(id)) continue;
                if (!byId.ContainsKey(id))
                    byId[id] = new DiscoveryEntry(id, fallbackUtc);
            }
        }

        return byId.Values
            .OrderBy(d => d.DiscoveredAtUtc)
            .ThenBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
