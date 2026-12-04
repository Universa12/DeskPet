using DeskPet.Core.Abstractions;

namespace DeskPet.Core.Secrets;

public interface ISecretMatcher
{

    bool TryPushKey(byte virtualKey, in SecretMatchContext context, out SecretMatch match);
}

public readonly record struct SecretMatchContext(
    DateTimeOffset LocalNow,
    DayPhase Phase,
    bool JustWokeFromSleep,
    float Trust,
    bool IsQuiet);

public sealed record SecretMatch(
    string SecretId);

public sealed record SecretDefinition(
    string Id,
    string DisplayName,
    IReadOnlyList<IReadOnlyList<byte>> Sequences,
    SecretKind Kind,
    SecretConditions Conditions,
    SecretReward Reward);

public enum SecretKind
{
    Keys = 0,
    Ritual = 1,
    Contextual = 2,
    Joke = 3
}

public sealed record SecretConditions(
    DayPhase[]? Phases,
    bool? RequiresAfterSleep,
    float? MinTrust,
    int? RepeatCount = null);

public sealed record SecretReward(
    string? LoreId,
    string? CosmeticId,
    string? ResourceId,
    int? Coins,
    string? ReactionId,
    string? ClipId,
    double? ReactionDurationSec,
    string? BlueprintId = null);

public static class SecretKeyCodes
{
    public const int WindowCapacity = 64;

    public static bool IsTrackable(int virtualKey) =>
        virtualKey is (>= 0x30 and <= 0x39) or (>= 0x41 and <= 0x5A);

    public static bool TryParse(string token, out byte vk)
    {
        vk = 0;
        if (string.IsNullOrWhiteSpace(token))
            return false;

        var t = token.Trim();
        if (t.Length == 1)
        {
            var c = char.ToUpperInvariant(t[0]);
            if (c is >= 'A' and <= 'Z')
            {
                vk = (byte)c;
                return true;
            }

            if (c is >= '0' and <= '9')
            {
                vk = (byte)c;
                return true;
            }

            return false;
        }

        if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
            byte.TryParse(t.AsSpan(2), System.Globalization.NumberStyles.HexNumber, null, out vk))
            return IsTrackable(vk);

        if (byte.TryParse(t, out vk))
            return IsTrackable(vk);

        return false;
    }
}
