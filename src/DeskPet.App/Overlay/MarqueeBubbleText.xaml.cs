using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DeskPet.App.Overlay;

public partial class MarqueeBubbleText : System.Windows.Controls.UserControl
{
    public static readonly DependencyProperty ViewportWidthProperty =
        DependencyProperty.Register(
            nameof(ViewportWidth),
            typeof(double),
            typeof(MarqueeBubbleText),
            new PropertyMetadata(OverlayConstants.BubbleViewportWidth, OnViewportWidthChanged));

    private TranslateTransform? _transform;
    private bool _isScrolling;
    private bool _motionEnabled = true;
    private TimeSpan _cycleDuration;
    public bool HasText => !string.IsNullOrEmpty(Label.Text);

    public MarqueeBubbleText()
    {
        InitializeComponent();
        Loaded += (_, _) => ApplyMarquee();
    }

    public double ViewportWidth
    {
        get => (double)GetValue(ViewportWidthProperty);
        set => SetValue(ViewportWidthProperty, value);
    }

    public bool IsScrolling => _isScrolling;

    public TimeSpan EstimatedCycleDuration => _cycleDuration;

    public void SetMotionEnabled(bool enabled)
    {
        if (_motionEnabled == enabled) return;
        _motionEnabled = enabled;
        ApplyMarquee();
    }

    public void SetText(string text)
    {
        if (string.Equals(Label.Text, text, StringComparison.Ordinal)) return;
        Label.Text = text;
        ApplyMarquee();
    }

    public void Stop()
    {
        SetText(string.Empty);
    }

    private static void OnViewportWidthChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is MarqueeBubbleText marquee)
            marquee.ApplyMarquee();
    }

    private void ApplyMarquee()
    {
        ClearAnimation();
        _isScrolling = false;

        _cycleDuration = TimeSpan.Zero;
        Label.TextWrapping = TextWrapping.NoWrap;
        Label.TextTrimming = TextTrimming.None;
        Label.Width = double.NaN;
        var text = Label.Text;
        if (string.IsNullOrEmpty(text))
        {
            Width = double.NaN;
            Height = double.NaN;
            Viewport.Width = 0;
            return;
        }

        var viewport = Math.Max(1, ViewportWidth);
        var textWidth = MeasureRenderedTextWidth(text);
        var textHeight = Math.Max(14, MeasureTextHeight(text));

        Width = viewport;
        Height = textHeight;
        Viewport.Width = viewport;
        Viewport.Height = textHeight;

        if (textWidth <= viewport + 1)
        {
            System.Windows.Controls.Canvas.SetLeft(Label, Math.Max(0, (viewport - textWidth) / 2));
            return;
        }

        if (!_motionEnabled)
        {
            // Fit the static text in the window rather than silently clipping an instruction.
            Label.Width = viewport;
            Label.TextWrapping = TextWrapping.Wrap;
            Label.Measure(new System.Windows.Size(viewport, double.PositiveInfinity));
            Height = Viewport.Height = Math.Max(textHeight, Label.DesiredSize.Height);
            return;
        }

        _isScrolling = true;
        System.Windows.Controls.Canvas.SetLeft(Label, 0);
        _transform = new TranslateTransform(0, 0);
        Label.RenderTransform = _transform;

        var scroll = textWidth - viewport + OverlayConstants.MarqueeEndPadding;
        var scrollSec = Math.Max(0.8, scroll / OverlayConstants.MarqueePixelsPerSecond);
        var hold = OverlayConstants.MarqueeHoldSec;
        _cycleDuration = TimeSpan.FromSeconds(hold + scrollSec + hold);

        var timeline = new DoubleAnimationUsingKeyFrames
        {
            RepeatBehavior = RepeatBehavior.Forever
        };
        timeline.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        timeline.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(hold))));
        timeline.KeyFrames.Add(new LinearDoubleKeyFrame(
            -scroll,
            KeyTime.FromTimeSpan(TimeSpan.FromSeconds(hold + scrollSec))));
        timeline.KeyFrames.Add(new LinearDoubleKeyFrame(
            -scroll,
            KeyTime.FromTimeSpan(TimeSpan.FromSeconds(hold + scrollSec + hold))));

        _transform.BeginAnimation(TranslateTransform.XProperty, timeline);
    }

    private void ClearAnimation()
    {
        _transform?.BeginAnimation(TranslateTransform.XProperty, null);
        _transform = null;
        Label.RenderTransform = null;
        System.Windows.Controls.Canvas.SetLeft(Label, 0);
    }

    private double MeasureRenderedTextWidth(string text)
    {
        Label.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        var blockWidth = Math.Ceiling(Label.DesiredSize.Width);
        var formattedWidth = MeasureFormattedTextWidth(text);
        return Math.Max(blockWidth, formattedWidth) + OverlayConstants.MarqueeWidthFudge;
    }

    private double MeasureFormattedTextWidth(string text)
    {
        var formatted = CreateFormattedText(text);
        return Math.Ceiling(Math.Max(formatted.Width, formatted.WidthIncludingTrailingWhitespace));
    }

    private double MeasureTextHeight(string text)
    {
        var formatted = CreateFormattedText(text);
        return Math.Ceiling(formatted.Height);
    }

    private FormattedText CreateFormattedText(string text)
    {
        var typeface = new Typeface(
            Label.FontFamily,
            Label.FontStyle,
            Label.FontWeight,
            Label.FontStretch);

        return new FormattedText(
            text,
            CultureInfo.CurrentUICulture,
            System.Windows.FlowDirection.LeftToRight,
            typeface,
            Label.FontSize,
            Label.Foreground,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }
}
