namespace DeskPet.Core.Economy;

public static class ResourceLedger
{
    public static Dictionary<string, int> Copy(IReadOnlyDictionary<string, int>? source) =>
        source is null || source.Count == 0
            ? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, int>(source, StringComparer.OrdinalIgnoreCase);

    public static int Get(IReadOnlyDictionary<string, int> bag, string resourceId)
    {
        if (string.IsNullOrWhiteSpace(resourceId)) return 0;
        return bag.TryGetValue(resourceId, out var have) ? have : 0;
    }

    public static void Gain(Dictionary<string, int> bag, string resourceId, int amount)
    {
        if (amount <= 0 || string.IsNullOrWhiteSpace(resourceId)) return;
        bag.TryGetValue(resourceId, out var have);
        bag[resourceId] = have + amount;
    }

    public static bool CanAfford(
        IReadOnlyDictionary<string, int> bag,
        IReadOnlyDictionary<string, int> costs)
    {
        foreach (var (id, need) in costs)
        {
            if (need <= 0) continue;
            if (Get(bag, id) < need) return false;
        }

        return true;
    }

    public static bool TrySpend(
        Dictionary<string, int> bag,
        IReadOnlyDictionary<string, int> costs)
    {
        if (!CanAfford(bag, costs)) return false;

        foreach (var (id, need) in costs)
        {
            if (need <= 0) continue;
            bag[id] = bag[id] - need;
            if (bag[id] <= 0)
                bag.Remove(id);
        }

        return true;
    }

    public static string FormatCosts(IReadOnlyDictionary<string, int> costs) =>
        costs.Count == 0
            ? "free"
            : string.Join(" · ", costs.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .Select(kv => $"{kv.Value} {kv.Key}"));
}
