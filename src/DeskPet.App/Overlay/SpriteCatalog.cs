using System.Windows.Media;
using System.Windows.Media.Imaging;
using DeskPet.Core.Abstractions;
using DeskPet.Core.Behavior;

namespace DeskPet.App.Overlay;

internal sealed record SpriteFrame(BitmapSource Image, byte[] Alpha, SpriteBounds Bounds);
internal readonly record struct SpriteBounds(int Left, int Top, int Width, int Height);
internal sealed record SpriteClip(string Id, SpriteFrame[] Frames, bool Loop, int Stride, string? Overlay);
internal readonly record struct BehaviorPlayback(string ClipId, int Stride, string? Overlay);

internal sealed class SpriteCatalog
{
    private readonly IContentCatalog _content;
    private readonly Dictionary<string, SpriteClip> _clips = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(string Clip, string Coat), SpriteClip> _variants = new();
    public SpriteAppearanceCatalog Appearance { get; }
    public int FrameWidth => _content.FrameWidth;
    public int FrameHeight => _content.FrameHeight;
    public double PixelScale => _content.PixelScale;
    public double Fps => _content.Fps;
    public double CanvasWidth => FrameWidth * PixelScale;
    public double CanvasHeight => FrameHeight * PixelScale;

    public SpriteCatalog(IContentCatalog content, SpriteAppearanceCatalog appearance)
    {
        _content = content;
        Appearance = appearance;
        foreach (var clipId in content.AllClipIds)
        {
            if (!content.TryGetClip(clipId, out var definition)) continue;
            var folder = Path.Combine(content.SpritesRoot, definition.Folder.Replace('/', Path.DirectorySeparatorChar));
            var paths = Directory.GetFiles(folder, "*.png")
                .OrderBy(ExtractFrameSortKey).ThenBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();
            if (paths.Length == 0)
                throw new InvalidDataException($"Clip '{clipId}' has no PNG frames in '{folder}'.");
            var frames = paths.Select(LoadFrame).ToArray();
            _clips.Add(clipId, new SpriteClip(clipId, frames, definition.Loop,
                Math.Max(1, definition.Stride), definition.Overlay));
        }
        if (!_clips.ContainsKey(ClipIds.Idle))
            throw new InvalidDataException("Content catalog must provide an 'idle' clip.");
        foreach (var id in content.AllBehaviorIds)
            if (content.TryGetBehavior(id, out var behavior) && !_clips.ContainsKey(behavior.ClipId))
                throw new InvalidDataException($"Behavior '{id}' references missing clip '{behavior.ClipId}'.");
    }

    public SpriteClip GetClip(string id, string? coatId = null)
    {
        if (!_clips.TryGetValue(id, out var clip))
            throw new InvalidDataException($"Unknown sprite clip '{id}'.");
        var coat = Appearance.Resolve(coatId);
        if (!coat.HasPalette) return clip;

        var key = (clip.Id, coat.Id);
        if (_variants.TryGetValue(key, out var variant)) return variant;
        var frames = clip.Frames.Select(frame => frame with { Image = Recolor(frame.Image, coat) }).ToArray();
        return _variants[key] = clip with { Frames = frames };
    }

    public BehaviorPlayback GetPlayback(in PetBehaviorRef behavior)
    {
        if (_content.TryGetBehavior(behavior.Id, out var definition))
        {
            var clip = _clips[definition.ClipId];
            return new BehaviorPlayback(clip.Id, Math.Max(definition.Stride, clip.Stride), definition.Overlay);
        }

        var fallback = GetClip(behavior.ClipId);
        return new BehaviorPlayback(fallback.Id, fallback.Stride, fallback.Overlay);
    }

    private SpriteFrame LoadFrame(string path)
    {
        using var input = File.OpenRead(path);
        var source = BitmapFrame.Create(input, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
        if (source.PixelWidth != FrameWidth || source.PixelHeight != FrameHeight)
            throw new InvalidDataException($"Frame '{path}' is {source.PixelWidth}×{source.PixelHeight}; expected {FrameWidth}×{FrameHeight}.");

        var bitmap = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        bitmap.Freeze();
        var pixels = ReadPixels(bitmap);
        var alpha = new byte[FrameWidth * FrameHeight];
        int left = FrameWidth, top = FrameHeight, right = -1, bottom = -1;
        for (var i = 0; i < alpha.Length; i++)
        {
            alpha[i] = pixels[4 * i + 3];
            if (alpha[i] < OverlayConstants.PetHitAlphaThreshold) continue;
            var x = i % FrameWidth;
            var y = i / FrameWidth;
            left = Math.Min(x, left); top = Math.Min(y, top);
            right = Math.Max(x, right); bottom = Math.Max(y, bottom);
        }

        var bounds = right < 0
            ? new SpriteBounds(0, 0, FrameWidth, FrameHeight)
            : new SpriteBounds(left, top, right - left + 1, bottom - top + 1);
        return new SpriteFrame(bitmap, alpha, bounds);
    }

    internal static byte[] ReadPixels(BitmapSource bitmap)
    {
        var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
        bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
        return pixels;
    }

    private static BitmapSource Recolor(BitmapSource source, CoatStyle coat)
    {
        var pixels = ReadPixels(source);
        for (var i = 0; i < pixels.Length; i += 4)
        {
            if (pixels[i + 3] == 0) continue;
            var rgb = pixels[i + 2] << 16 | pixels[i + 1] << 8 | pixels[i];
            var color = coat.Map(rgb, (i / 4) % source.PixelWidth, i / (4 * source.PixelWidth));
            pixels[i] = (byte)(color & 255);
            pixels[i + 1] = (byte)((color >> 8) & 255);
            pixels[i + 2] = (byte)(color >> 16);
        }

        var result = BitmapSource.Create(source.PixelWidth, source.PixelHeight, 96, 96,
            PixelFormats.Bgra32, null, pixels, source.PixelWidth * 4);
        result.Freeze();
        return result;
    }

    private static int ExtractFrameSortKey(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        var i = name.Length - 1;
        while (i >= 0 && char.IsAsciiDigit(name[i])) i--;
        return int.TryParse(name.AsSpan(i + 1), out var n) ? n : int.MaxValue;
    }
}
