namespace DeskPet.Core.Persistence;

public static class PetPreferences
{
    public const string DefaultCoat = "ginger";
    public const string DefaultHotkey = "Ctrl+Shift+P";
    public const int MinimumPetScalePercent = 50;
    public const int MaximumPetScalePercent = 150;

    public static SettingsSave Normalize(SettingsSave value) => value with
    {
        CoatId = string.IsNullOrWhiteSpace(value.CoatId) ? DefaultCoat : value.CoatId.Trim().ToLowerInvariant(),
        PetScalePercent = Math.Clamp(value.PetScalePercent, MinimumPetScalePercent, MaximumPetScalePercent),
        NightTintPercent = Math.Clamp(value.NightTintPercent, 0, 100),
        SoundVolumePercent = Math.Clamp(value.SoundVolumePercent, 0, 100),
        VisibilityHotkey = PetHotkey.TryParse(value.VisibilityHotkey, out var key) ? key.Label : DefaultHotkey
    };
}

public readonly record struct PetHotkey(uint Modifiers, uint VirtualKey, string Label)
{
    public static bool TryParse(string? value, out PetHotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(value)) return false;

        var parts = value.Split('+', StringSplitOptions.TrimEntries);
        if (parts.Length < 2 || parts.Length > 4) return false;
        uint mods = 0;
        foreach (var part in parts[..^1])
        {
            uint bit = part.ToUpperInvariant() switch { "ALT" => 1, "CTRL" or "CONTROL" => 2, "SHIFT" => 4, _ => 0 };
            if (bit == 0 || (mods & bit) != 0) return false;
            mods |= bit;
        }
        // Never capture unmodified or Shift-only typing.
        if ((mods & 3) == 0) return false;

        var key = parts[^1].ToUpperInvariant();
        uint vk;
        if (key.Length == 1 && (char.IsAsciiLetterUpper(key[0]) || char.IsAsciiDigit(key[0])))
            vk = key[0];
        else if (key.Length >= 2 && key[0] == 'F' && int.TryParse(key.AsSpan(1), out var n) &&
                 n is >= 1 and <= 11 && key == $"F{n}")
            vk = (uint)(0x6F + n);
        else
            return false;

        var label = ((mods & 2) != 0 ? "Ctrl+" : "") +
                    ((mods & 1) != 0 ? "Alt+" : "") +
                    ((mods & 4) != 0 ? "Shift+" : "") + key;
        hotkey = new PetHotkey(mods, vk, label);
        return true;
    }
}
