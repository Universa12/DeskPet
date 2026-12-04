namespace DeskPet.Core.Persistence;

internal static class DiscoveryLog
{
    public static void Load(
        Dictionary<string, DateTimeOffset> target,
        IReadOnlyList<DiscoveryEntry>? entries,
        IReadOnlyList<string>? legacyIds,
        DateTimeOffset savedAtUtc)
    {
        var fallback = savedAtUtc == default ? DateTimeOffset.UnixEpoch : savedAtUtc;
        if (entries is not null)
        {
            foreach (var entry in entries)
            {
                if (string.IsNullOrWhiteSpace(entry.Id)) continue;
                target[entry.Id] = entry.DiscoveredAtUtc;
            }
        }

        if (legacyIds is null) return;
        foreach (var id in legacyIds)
        {
            if (string.IsNullOrWhiteSpace(id)) continue;
            if (!target.ContainsKey(id))
                target[id] = fallback;
        }
    }

    public static List<DiscoveryEntry> Capture(Dictionary<string, DateTimeOffset> source) =>
        source
            .OrderBy(kv => kv.Value)
            .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .Select(kv => new DiscoveryEntry(kv.Key, kv.Value))
            .ToList();

    public static List<string> SortedIds(Dictionary<string, DateTimeOffset> source) =>
        source.Keys.OrderBy(x => x, StringComparer.Ordinal).ToList();
}
