using System.Globalization;
using System.Text.Json;
using System.Windows.Media.Imaging;
using DeskPet.Core.Abstractions;
using DeskPet.Core.Persistence;

namespace DeskPet.App.Overlay;

public sealed class SpriteAppearanceCatalog
{
    private readonly Dictionary<string, CoatStyle> _coats;
    private readonly Dictionary<string, AccessoryArt> _accessories;
    public IReadOnlyList<CoatStyle> Coats { get; }
    internal double OutlineReferenceHeight { get; }

    public SpriteAppearanceCatalog(IContentCatalog content)
    {
        var root = Path.GetFullPath(Path.Combine(content.SpritesRoot, "..", "appearance"));
        var file = Path.Combine(root, "appearance.json");
        var data = JsonSerializer.Deserialize<Description>(File.ReadAllText(file),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException($"Missing appearance metadata: {file}");
        if (data.OutlineReferenceHeight <= 0 || !double.IsFinite(data.OutlineReferenceHeight))
            throw new InvalidDataException("Appearance requires a positive outline reference height.");

        OutlineReferenceHeight = data.OutlineReferenceHeight;
        Coats = Array.AsReadOnly(data.Coats.Select(x =>
        {
            if (string.IsNullOrWhiteSpace(x.Id) || string.IsNullOrWhiteSpace(x.Label))
                throw new InvalidDataException("Coats need a stable ID and display label.");
            return new CoatStyle(x.Id, x.Label, ParseColors(x.Colors),
                x.Patches.Select(p =>
                {
                    if (p.RadiusX <= 0 || p.RadiusY <= 0)
                        throw new InvalidDataException($"Coat '{x.Id}' has a patch with no area.");
                    return new CoatPatch(p.X, p.Y, p.RadiusX, p.RadiusY, ParseColors(p.Colors));
                }).ToArray());
        }).ToArray());
        _coats = Coats.ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);
        if (!_coats.TryGetValue(PetPreferences.DefaultCoat, out var defaultCoat) || defaultCoat.HasPalette)
            throw new InvalidDataException("Appearance must declare the original cat as the default coat.");

        _accessories = data.Accessories.ToDictionary(x => x.Id,
            x => LoadAccessory(root, x, content.FrameWidth, content.FrameHeight),
            StringComparer.OrdinalIgnoreCase);
        foreach (var item in content.Cosmetics)
            if (!_accessories.ContainsKey(item.Id))
                throw new InvalidDataException($"Cosmetic '{item.Id}' has no accessory artwork.");
        foreach (var id in _accessories.Keys)
            if (!content.TryGetCosmetic(id, out _))
                throw new InvalidDataException($"Accessory '{id}' has no cosmetic definition.");
    }

    public CoatStyle Resolve(string? id) =>
        id is not null && _coats.TryGetValue(id, out var item) ? item : _coats[PetPreferences.DefaultCoat];

    internal AccessoryArt? GetAccessory(string? id) =>
        id is not null && _accessories.TryGetValue(id, out var item) ? item : null;

    private static AccessoryArt LoadAccessory(string root, AccessoryDescription item, int frameWidth, int frameHeight)
    {
        var path = Path.GetFullPath(Path.Combine(root, item.File));
        if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(Path.GetExtension(path), ".png", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Invalid file for accessory '{item.Id}'.");

        using var input = File.OpenRead(path);
        var image = BitmapFrame.Create(input, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
        if (image.PixelWidth > frameWidth || image.PixelHeight > frameHeight)
            throw new InvalidDataException($"Accessory '{item.Id}' is larger than its sprite canvas.");
        image.Freeze();
        return new AccessoryArt(image, item.X, item.Y);
    }

    private static IReadOnlyDictionary<int, int> ParseColors(Dictionary<string, string> input) =>
        input.ToDictionary(x => ParseColor(x.Key), x => ParseColor(x.Value));

    private static int ParseColor(string rgb) =>
        rgb.Length == 6 && int.TryParse(rgb, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new InvalidDataException($"Invalid RGB '{rgb}' in appearance data.");

    private sealed record Description
    {
        public double OutlineReferenceHeight { get; init; }
        public List<CoatDescription> Coats { get; init; } = [];
        public List<AccessoryDescription> Accessories { get; init; } = [];
    }
    private sealed record CoatDescription(string Id, string Label, Dictionary<string, string> Colors)
    {
        public List<PatchDescription> Patches { get; init; } = [];
    }
    private sealed record PatchDescription(double X, double Y, double RadiusX, double RadiusY, Dictionary<string, string> Colors);
    private sealed record AccessoryDescription(string Id, string File, int X, int Y);
}

public sealed class CoatStyle
{
    public string Id { get; }
    public string Label { get; }
    private readonly IReadOnlyDictionary<int, int> _colors;
    private readonly IReadOnlyList<CoatPatch> _patches;
    internal bool HasPalette => _colors.Count != 0 || _patches.Count != 0;

    internal CoatStyle(string id, string label, IReadOnlyDictionary<int, int> colors, IReadOnlyList<CoatPatch> patches)
        => (Id, Label, _colors, _patches) = (id, label, colors, patches);

    internal int Map(int rgb, int x, int y)
    {
        foreach (var patch in _patches)
            if (patch.Colors.TryGetValue(rgb, out var color) && patch.Covers(x, y))
                return color;

        return _colors.GetValueOrDefault(rgb, rgb);
    }
}

internal sealed record CoatPatch(double X, double Y, double RadiusX, double RadiusY, IReadOnlyDictionary<int, int> Colors)
{
    internal bool Covers(int x, int y)
    {
        var dx = (x - X) / RadiusX;
        var dy = (y - Y) / RadiusY;
        return dx * dx + dy * dy < 1;
    }
}

internal sealed record AccessoryArt(BitmapSource Image, int X, int Y);
