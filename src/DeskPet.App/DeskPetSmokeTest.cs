using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DeskPet.App.Overlay;
using DeskPet.Core.Abstractions;
using DeskPet.Core.Behavior;
using DeskPet.Core.Model;
using DeskPet.Core.Persistence;
using DeskPet.Infrastructure.Content;

namespace DeskPet.App;

internal static class DeskPetSmokeTest
{
    // Tests the packaged app/content without installing hooks, loading a save, or touching the registry.
    public static void Run()
    {
        var content = new JsonFileContentCatalog();
        var appearance = new SpriteAppearanceCatalog(content);
        var sprites = new SpriteCatalog(content, appearance);
        if (appearance.Resolve("unknown-coat").Id != PetPreferences.DefaultCoat)
            throw new InvalidOperationException("Unknown coat selection did not fall back.");
        if (!content.TryGetCareAction("play.toy", out var play) || play.ReactionId != "play.toy")
            throw new InvalidOperationException("Toy play is not wired to its animation.");

        var canvas = new Canvas();
        var animator = new PixelPetAnimator(canvas, content, appearance);
        var snapshot = new PetSnapshot("test", "DeskPet", BehaviorCatalog.Idle, new PetNeeds(.7f, .7f, .5f, .7f, .1f),
            DayPhase.Night, false, false, false, true, null, null, new Dictionary<string, int>(),
            DateTimeOffset.UtcNow);

        var coats = new HashSet<string>();
        foreach (var coat in appearance.Coats)
        {
            var idle = sprites.GetClip(ClipIds.Idle, coat.Id).Frames[0];
            var pixels = SpriteCatalog.ReadPixels(idle.Image);
            coats.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(pixels)));
            var baseAlpha = sprites.GetClip(ClipIds.Idle).Frames[0].Alpha;
            if (!idle.Alpha.SequenceEqual(baseAlpha) ||
                !Enumerable.Range(0, baseAlpha.Length).All(i => pixels[i * 4 + 3] == baseAlpha[i]))
                throw new InvalidOperationException($"Coat '{coat.Id}' changed the hit mask.");
            animator.ApplySettings(new SettingsSave { CoatId = coat.Id, NightTintPercent = 65 });
            foreach (var id in content.AllBehaviorIds)
            {
                if (!content.TryGetBehavior(id, out var behavior))
                    throw new InvalidOperationException($"Missing behavior: {id}");
                var clip = sprites.GetClip(behavior.ClipId, coat.Id);
                for (var i = 0; i <= clip.Frames.Length * Math.Max(behavior.Stride, clip.Stride); i++)
                    animator.Tick(snapshot with { Behavior = new PetBehaviorRef(id, behavior.ClipId) });
            }
        }
        if (coats.Count != appearance.Coats.Count)
            throw new InvalidOperationException("The selected coats are not visually distinct.");

        var last = snapshot with { EquippedCosmeticId = "cosmetic.flower.ear" };
        animator.ApplySettings(new SettingsSave { ReduceMotion = true });
        animator.Tick(last);
        var image = canvas.Children.OfType<Image>().First();
        var frame = image.Source;
        for (var i = 0; i < 40; i++) animator.Tick(last);
        if (!ReferenceEquals(frame, image.Source)) throw new InvalidOperationException("Reduce motion advances frames.");
        var accessoryDigests = new HashSet<string>();
        foreach (var cosmetic in content.Cosmetics)
        {
            animator.Tick(snapshot with { EquippedCosmeticId = cosmetic.Id });
            var accessory = canvas.Children.OfType<Image>().Skip(1).Single();
            if (accessory.Visibility != Visibility.Visible || accessory.Source is not BitmapSource art)
                throw new InvalidOperationException($"Accessory '{cosmetic.Id}' was not composed.");
            var bgra = new FormatConvertedBitmap(art, PixelFormats.Bgra32, null, 0);
            var artPixels = SpriteCatalog.ReadPixels(bgra);
            if (!Enumerable.Range(0, artPixels.Length / 4).Any(i => artPixels[i * 4 + 3] > 0) ||
                !accessoryDigests.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(artPixels))))
                throw new InvalidOperationException($"Accessory '{cosmetic.Id}' is empty or a duplicate.");
        }
        animator.ApplySettings(new SettingsSave { ShowAccessories = false });
        animator.Tick(last);
        if (canvas.Children.OfType<Image>().Count(x => x.Visibility == Visibility.Visible) != 1)
            throw new InvalidOperationException("The accessory layer did not turn off.");

        var size = new System.Windows.Size(canvas.Width, canvas.Height);
        canvas.Measure(size);
        canvas.Arrange(new Rect(size));
        var target = new RenderTargetBitmap((int)canvas.Width, (int)canvas.Height, 96, 96, PixelFormats.Pbgra32);
        target.Render(canvas);
        var output = new byte[target.PixelWidth * target.PixelHeight * 4];
        target.CopyPixels(output, target.PixelWidth * 4, 0);
        if (!Enumerable.Range(0, output.Length / 4).Any(i => output[4 * i + 3] != 0))
            throw new InvalidOperationException("The WPF rendering produced a fully transparent cat.");
    }
}
