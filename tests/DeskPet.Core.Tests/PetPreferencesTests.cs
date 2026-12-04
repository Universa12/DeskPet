using System.Text.Json;
using DeskPet.Core.Persistence;

namespace DeskPet.Core.Tests;

public class PetPreferencesTests
{
    [Theory]
    [InlineData(" shift + ctrl + p ", 6u, 80u, "Ctrl+Shift+P")]
    [InlineData("ALT+F11", 1u, 122u, "Alt+F11")]
    [InlineData("Ctrl+Alt+9", 3u, 57u, "Ctrl+Alt+9")]
    public void NormalizesShortcut(string input, uint modifiers, uint key, string label)
    {
        Assert.True(PetHotkey.TryParse(input, out var hotkey));
        Assert.Equal(new PetHotkey(modifiers, key, label), hotkey);
    }

    [Theory]
    [InlineData("")]
    [InlineData("K")]
    [InlineData("Shift+K")]
    [InlineData("Ctrl+Ctrl+K")]
    [InlineData("Ctrl+F12")]
    [InlineData("Alt+F01")]
    [InlineData("Win+P")]
    public void RejectsUnsupportedShortcut(string input) => Assert.False(PetHotkey.TryParse(input, out _));

    [Fact]
    public void LegacySaveKeepsDefaultsAndPreferencesSurviveJsonRoundtrip()
    {
        var old = JsonSerializer.Deserialize<SettingsSave>("{}")!;
        Assert.Equal("ginger", old.CoatId);
        Assert.True(old.ShowReactionGlyphs);
        var saved = old with { CoatId = "CALICO", ReduceMotion = true, PetScalePercent = 150,
            SoundVolumePercent = 25, VisibilityHotkey = "Alt+P" };
        var loaded = PetPreferences.Normalize(JsonSerializer.Deserialize<SettingsSave>(JsonSerializer.Serialize(saved))!);
        Assert.Equal(saved with { CoatId = "calico" }, loaded);
    }

    [Fact]
    public void BrokenValuesFallbackWithoutAffectingOtherSettings()
    {
        var prefs = PetPreferences.Normalize(new SettingsSave { CoatId = "  ", PetScalePercent = 500,
            NightTintPercent = -1, SoundVolumePercent = 110, VisibilityHotkey = "Ctrl++Q", DoNotDisturb = true });
        Assert.Equal("ginger", prefs.CoatId);
        Assert.Equal(150, prefs.PetScalePercent);
        Assert.Equal(0, prefs.NightTintPercent);
        Assert.Equal(100, prefs.SoundVolumePercent);
        Assert.Equal("Ctrl+Shift+P", prefs.VisibilityHotkey);
        Assert.True(prefs.DoNotDisturb);
    }
}
