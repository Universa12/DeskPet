using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using DeskPet.Core.Abstractions;
using DeskPet.Core.Behavior;
using DeskPet.Core.Model;
using DeskPet.Core.Persistence;

namespace DeskPet.App.Overlay;

public sealed class PixelPetAnimator
{
    private const string OverlaySleepZ = OverlayIds.SleepZ;
    private const string OverlayHearts = OverlayIds.Hearts;
    private const string OverlayAsk = OverlayIds.Ask;

    private readonly Canvas _canvas;
    private readonly Canvas _overlayLayer;
    private readonly Image _accessory;
    private SettingsSave _settings = new();
    private bool _restyle;
    private string? _lastAccessory;
    private SpriteClip? _accessoryClip;
    private int _accessoryFrame = -1;
    private readonly Image _sprite;
    private readonly Rectangle _nightVeil;
    private readonly ImageBrush _nightMask;
    private readonly SpriteCatalog _catalog;
    private readonly Dictionary<Color, SolidColorBrush> _brushes = new();

    private readonly TextBlock _glyphSleepZ;
    private readonly TextBlock _glyphHeartLeft;
    private readonly TextBlock _glyphHeartRight;
    private readonly TextBlock _glyphAsk;

    private SpriteClip _clip = null!;
    private string _lastClipId = "";
    private string _lastBehaviorId = "";
    private string? _activeOverlay;
    private (string? Overlay, int Frame, bool Quiet) _paintedOverlay = (null, -1, false);
    private int _frameIndex;
    private int _tickGate;
    private int _stride = 1;
    private readonly Dictionary<string, Action<bool>> _overlayPainters;

    public double Fps => _catalog.Fps;
    public double CanvasWidth => _catalog.CanvasWidth;
    public double CanvasHeight => _catalog.CanvasHeight;

    public PixelPetAnimator(Canvas canvas, IContentCatalog content, SpriteAppearanceCatalog appearance)
    {
        _catalog = new SpriteCatalog(content, appearance);
        _canvas = canvas;
        _canvas.Width = CanvasWidth;
        _canvas.Height = CanvasHeight;
        _overlayPainters = BuildOverlayPainters();

        _sprite = new Image
        {
            Width = CanvasWidth,
            Height = CanvasHeight,
            Stretch = Stretch.Fill,
            IsHitTestVisible = false,
            SnapsToDevicePixels = true
        };
        RenderOptions.SetBitmapScalingMode(_sprite, BitmapScalingMode.NearestNeighbor);
        RenderOptions.SetEdgeMode(_sprite, EdgeMode.Aliased);
        _canvas.Children.Add(_sprite);

        _nightMask = new ImageBrush { Stretch = Stretch.Fill };
        _nightVeil = new Rectangle
        {
            Width = CanvasWidth,
            Height = CanvasHeight,
            Fill = BrushFor(AnimatorConstants.NightVeil),
            Opacity = 0,
            OpacityMask = _nightMask,
            IsHitTestVisible = false
        };
        _canvas.Children.Add(_nightVeil);
        _accessory = new Image { IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        RenderOptions.SetBitmapScalingMode(_accessory, BitmapScalingMode.NearestNeighbor);
        _canvas.Children.Add(_accessory);

        _overlayLayer = new Canvas
        {
            Width = CanvasWidth,
            Height = CanvasHeight,
            IsHitTestVisible = false
        };
        _canvas.Children.Add(_overlayLayer);

        _glyphSleepZ = CreateGlyph(AnimatorConstants.SleepZGlyph, AnimatorConstants.SleepZFontSize, AnimatorConstants.Outline);
        _glyphHeartLeft = CreateGlyph(AnimatorConstants.HeartGlyph, AnimatorConstants.HeartFontSize, AnimatorConstants.Heart);
        _glyphHeartRight = CreateGlyph(AnimatorConstants.HeartGlyph, AnimatorConstants.HeartFontSize, AnimatorConstants.Heart);
        _glyphAsk = CreateGlyph(AnimatorConstants.AskGlyph, AnimatorConstants.AskFontSize, AnimatorConstants.Cheek);

        _overlayLayer.Children.Add(_glyphSleepZ);
        _overlayLayer.Children.Add(_glyphHeartLeft);
        _overlayLayer.Children.Add(_glyphHeartRight);
        _overlayLayer.Children.Add(_glyphAsk);
        HideAllOverlays();

        ApplyBehavior(BehaviorCatalog.Idle);
    }

    public void FaceLeft(bool left)
    {
        if (_canvas.RenderTransform is ScaleTransform facing && facing.ScaleX == (left ? -1 : 1)) return;
        _canvas.RenderTransformOrigin = new Point(0.5, 0.5);
        _canvas.RenderTransform = new ScaleTransform(left ? -1 : 1, 1);
    }

    public void ApplySettings(SettingsSave value)
    {
        if (_settings.CoatId != value.CoatId || _settings.ReduceMotion != value.ReduceMotion)
            _restyle = true;
        _settings = value;
    }

    public void Tick(PetSnapshot snapshot)
    {
        var behavior = snapshot.Behavior;
        if (_restyle || behavior.Id != _lastBehaviorId || behavior.ClipId != _lastClipId)
            ApplyBehavior(behavior);

        var stride = snapshot.IsQuiet ? Math.Max(_stride, OverlayConstants.QuietMinStride) : _stride;
        if (!_settings.ReduceMotion && ++_tickGate >= stride)
        {
            _tickGate = 0;
            if (_clip.Loop || _frameIndex < _clip.Frames.Length - 1)
            {
                _frameIndex = _clip.Loop
                    ? (_frameIndex + 1) % _clip.Frames.Length
                    : _frameIndex + 1;
                ApplyFrame(_clip.Frames[_frameIndex].Image);
            }
        }

        _nightVeil.Opacity = snapshot.Phase == DayPhase.Night
            ? AnimatorConstants.NightVeilOpacity * _settings.NightTintPercent / 100.0
            : 0;

        UpdateAccessory(_settings.ShowAccessories ? snapshot.EquippedCosmeticId : null);
        UpdateOverlays(snapshot.IsQuiet);
    }

    public bool HitsPet(Point canvasLocal, byte alphaThreshold = OverlayConstants.PetHitAlphaThreshold)
    {
        var scale = _catalog.PixelScale;
        if (canvasLocal.X < 0 || canvasLocal.Y < 0 ||
            canvasLocal.X >= CanvasWidth || canvasLocal.Y >= CanvasHeight) return false;

        var px = (int)(canvasLocal.X / scale);
        var py = (int)(canvasLocal.Y / scale);
        return _clip.Frames[_frameIndex].Alpha[py * _catalog.FrameWidth + px] >= alphaThreshold;
    }

    private void ApplyBehavior(in PetBehaviorRef behavior)
    {
        _restyle = false;
        _lastBehaviorId = behavior.Id;
        _lastClipId = behavior.ClipId;

        var playback = _catalog.GetPlayback(behavior);
        _clip = _catalog.GetClip(playback.ClipId, _settings.CoatId);
        _stride = Math.Max(1, playback.Stride);

        _activeOverlay = playback.Overlay;
        _frameIndex = _settings.ReduceMotion ? _clip.Frames.Length / 2 : 0;
        _tickGate = 0;
        ApplyFrame(_clip.Frames[_frameIndex].Image);
    }

    private void ApplyFrame(ImageSource frame)
    {
        if (!ReferenceEquals(_sprite.Source, frame))
            _sprite.Source = frame;
        if (!ReferenceEquals(_nightMask.ImageSource, frame))
            _nightMask.ImageSource = frame;
    }

    private void UpdateAccessory(string? id)
    {
        if (id == _lastAccessory && ReferenceEquals(_accessoryClip, _clip) && _accessoryFrame == _frameIndex)
            return;

        var art = _catalog.Appearance.GetAccessory(id);
        _lastAccessory = id;
        _accessoryClip = _clip;
        _accessoryFrame = _frameIndex;
        _accessory.Source = art?.Image;
        if (art is null)
        {
            _accessory.Visibility = Visibility.Collapsed;
            return;
        }

        var bounds = _clip.Frames[_frameIndex].Bounds;
        var referenceHeight = _catalog.Appearance.OutlineReferenceHeight;
        // The reference sprite rig is side-on when the silhouette is both low and wide.
        var prone = bounds.Width > bounds.Height * 1.15 && bounds.Height < referenceHeight;
        var headCenter = bounds.Left + bounds.Width * (prone ? 0.35 : 0.50);
        var artWidth = art.Image.PixelWidth;
        var artHeight = art.Image.PixelHeight;
        var x = Math.Clamp(Math.Round(headCenter + art.X - artWidth / 2.0), 0, _catalog.FrameWidth - artWidth);
        var y = Math.Clamp(bounds.Top + Math.Round(art.Y * bounds.Height / referenceHeight), 0, _catalog.FrameHeight - artHeight);
        var scale = _catalog.PixelScale;
        Canvas.SetLeft(_accessory, x * scale);
        Canvas.SetTop(_accessory, y * scale);
        _accessory.Width = artWidth * scale;
        _accessory.Height = artHeight * scale;
        _accessory.Visibility = Visibility.Visible;
    }

    private void UpdateOverlays(bool quiet)
    {
        var overlay = _settings.ShowReactionGlyphs ? _activeOverlay : null;
        var state = (overlay, overlay is null ? 0 : _frameIndex, quiet);
        if (state == _paintedOverlay) return;
        if (overlay != _paintedOverlay.Overlay || quiet != _paintedOverlay.Quiet) HideAllOverlays();
        _paintedOverlay = state;
        if (overlay is not null && _overlayPainters.TryGetValue(overlay, out var paint)) paint(quiet);
    }

    private Dictionary<string, Action<bool>> BuildOverlayPainters() => new(StringComparer.OrdinalIgnoreCase)
    {
        [OverlaySleepZ] = _ => ShowGlyph(_glyphSleepZ,
            AnimatorConstants.SleepZPos.X,
            AnimatorConstants.SleepZPos.Y + ((_frameIndex / 4) % 2) * 2),
        [OverlayHearts] = _ =>
        {
            var floatY = (_frameIndex / 2) % 3;
            ShowGlyph(_glyphHeartLeft,
                AnimatorConstants.HeartLeft.X,
                AnimatorConstants.HeartLeft.Y + floatY);
            ShowGlyph(_glyphHeartRight,
                AnimatorConstants.HeartRight.X,
                AnimatorConstants.HeartRight.Y + (2 - floatY));
        },
        [OverlayAsk] = q =>
        {
            if (q) return;
            ShowGlyph(_glyphAsk,
                AnimatorConstants.AskPos.X,
                AnimatorConstants.AskPos.Y + ((_frameIndex / 3) % 2));
        }
    };

    private TextBlock CreateGlyph(string text, double fontSize, Color color) =>
        new()
        {
            Text = text,
            FontFamily = new FontFamily(OverlayConstants.PixelFontFamily),
            FontSize = fontSize,
            Foreground = BrushFor(color),
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed
        };

    private static void ShowGlyph(TextBlock block, double left, double top)
    {
        Canvas.SetLeft(block, left);
        Canvas.SetTop(block, top);
        block.Visibility = Visibility.Visible;
    }

    private void HideAllOverlays()
    {
        _glyphSleepZ.Visibility = Visibility.Collapsed;
        _glyphHeartLeft.Visibility = Visibility.Collapsed;
        _glyphHeartRight.Visibility = Visibility.Collapsed;
        _glyphAsk.Visibility = Visibility.Collapsed;
    }

    private SolidColorBrush BrushFor(Color c)
    {
        if (_brushes.TryGetValue(c, out var brush))
            return brush;
        brush = new SolidColorBrush(c);
        brush.Freeze();
        _brushes[c] = brush;
        return brush;
    }
}
