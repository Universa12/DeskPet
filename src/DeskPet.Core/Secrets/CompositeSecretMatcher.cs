using DeskPet.Core.Abstractions;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Secrets;

public sealed class CompositeSecretMatcher : ISecretMatcher
{
    private readonly KeyEntry[] _entries;
    private readonly byte[] _window = new byte[SecretKeyCodes.WindowCapacity];
    private int _head;
    private int _length;

    public CompositeSecretMatcher(IContentCatalog catalog)
        : this(catalog.Secrets)
    {
    }

    public static CompositeSecretMatcher FromSecrets(IEnumerable<SecretDefinition> secrets) =>
        new(secrets);

    private CompositeSecretMatcher(IEnumerable<SecretDefinition> secrets)
    {
        _entries = secrets
            .SelectMany(Expand)
            .OrderByDescending(e => e.Sequence.Length)
            .ToArray();
    }

    public bool TryPushKey(byte virtualKey, in SecretMatchContext context, out SecretMatch match)
    {
        match = default!;
        if (_entries.Length == 0) return false;
        if (context.IsQuiet) return false;
        if (!SecretKeyCodes.IsTrackable(virtualKey))
            return false;

        _window[_head] = virtualKey;
        _head = (_head + 1) % SecretKeyCodes.WindowCapacity;
        if (_length < SecretKeyCodes.WindowCapacity)
            _length++;

        foreach (var entry in _entries)
        {
            if (!SecretConditionGate.ConditionsMet(entry.Conditions, context))
                continue;
            if (!EndsWith(entry.Sequence))
                continue;

            _length = 0;
            _head = 0;
            match = new SecretMatch(entry.SecretId);
            return true;
        }

        return false;
    }

    private static IEnumerable<KeyEntry> Expand(SecretDefinition secret)
    {
        var repeats = ResolveRepeatCount(secret);
        foreach (var seq in secret.Sequences ?? Array.Empty<IReadOnlyList<byte>>())
        {
            if (seq is null || seq.Count == 0) continue;
            var expanded = ExpandSequence(seq, repeats);
            if (expanded.Length == 0 || expanded.Length > SecretKeyCodes.WindowCapacity)
                continue;
            yield return new KeyEntry(secret.Id, expanded, secret.Conditions);
        }
    }

    public static int ResolveRepeatCount(SecretDefinition secret)
    {
        if (secret.Kind != SecretKind.Ritual)
            return 1;
        return secret.Conditions.RepeatCount is >= 2 and { } n
            ? n
            : SimConstants.DefaultRitualRepeatCount;
    }

    private static byte[] ExpandSequence(IReadOnlyList<byte> seq, int repeats)
    {
        if (repeats <= 1)
            return seq.ToArray();

        var result = new byte[seq.Count * repeats];
        for (var r = 0; r < repeats; r++)
        {
            for (var i = 0; i < seq.Count; i++)
                result[r * seq.Count + i] = seq[i];
        }

        return result;
    }

    private bool EndsWith(byte[] sequence)
    {
        if (sequence.Length == 0 || sequence.Length > _length) return false;
        for (var i = 0; i < sequence.Length; i++)
        {
            var idx = (_head - sequence.Length + i + SecretKeyCodes.WindowCapacity) % SecretKeyCodes.WindowCapacity;
            if (_window[idx] != sequence[i])
                return false;
        }

        return true;
    }

    private readonly record struct KeyEntry(
        string SecretId,
        byte[] Sequence,
        SecretConditions Conditions);
}
