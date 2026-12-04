using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DeskPet.Core.Abstractions;
using DeskPet.Core.Actions;
using DeskPet.Core.Behavior;
using DeskPet.Core.Model;
using DeskPet.Core.Persistence;
using DeskPet.Core.Presence;
using Microsoft.Win32;

namespace DeskPet.App.Overlay;

public partial class PetOverlayWindow : Window
{
    private readonly IPetSession _session;
    private readonly IContentCatalog _content;
    private readonly PixelPetAnimator _animator;
    private readonly DispatcherTimer _renderTimer;
    private readonly DispatcherTimer _toastTimer;
    private readonly DispatcherTimer _hitPollTimer;
    private Point? _dragStart;
    private bool _suppressClose;
    private bool _clickThrough;
    private SettingsSave _appearance = new();
    private long _walkStarted;
    private double _walkHome;
    private double _walkDistance;
    private double _walkDuration;
    private int _appliedScalePercent;

    public PetOverlayWindow(IPetSession session, IContentCatalog content, SpriteAppearanceCatalog appearance)
    {
        _session = session;
        _content = content;
        InitializeComponent();

        PetCanvas.Background = Brushes.Transparent;
        PetCanvas.IsHitTestVisible = true;

        _animator = new PixelPetAnimator(PetCanvas, content, appearance);
        ApplySettings(_session.CaptureSave().Settings);

        _renderTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(1000.0 / _animator.Fps)
        };
        _renderTimer.Tick += (_, _) =>
        {
            var snap = _session.Snapshot;
            var behavior = _session.PeekBehavior(DateTimeOffset.UtcNow);
            if (behavior.Id != snap.Behavior.Id || behavior.ClipId != snap.Behavior.ClipId)
                snap = snap with { Behavior = behavior };
            UpdateWalk(behavior.Id);
            _animator.Tick(snap);
        };

        _toastTimer = new DispatcherTimer { Interval = OverlayConstants.ToastDuration };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            ToastMarquee.Stop();
            ToastBubble.Visibility = Visibility.Collapsed;
        };

        _hitPollTimer = new DispatcherTimer { Interval = OverlayConstants.HitPollInterval };
        _hitPollTimer.Tick += (_, _) => UpdateClickThroughFromCursor();

        _session.SnapshotChanged += OnSnapshotChanged;
        Loaded += OnLoaded;
        IsVisibleChanged += OnIsVisibleChanged;

        Closing += OnClosing;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    public void ShowToast(string text)
    {
        void Show()
        {
            if (!IsVisible || _session.Snapshot.IsQuiet) return;
            ToastBubble.Visibility = Visibility.Visible;
            ToastMarquee.SetText(text);

            var duration = ToastMarquee.IsScrolling
                ? TimeSpan.FromSeconds(Math.Max(
                    OverlayConstants.ToastMarqueeMinDuration.TotalSeconds,
                    ToastMarquee.EstimatedCycleDuration.TotalSeconds + OverlayConstants.ToastMarqueeEndGraceSeconds))
                : OverlayConstants.ToastDuration;

            _toastTimer.Stop();
            _toastTimer.Interval = duration;
            _toastTimer.Start();
        }

        if (Dispatcher.CheckAccess())
            Show();
        else
            Dispatcher.BeginInvoke(Show);
    }

    public void ApplySettings(SettingsSave settings)
    {
        _appearance = PetPreferences.Normalize(settings);
        _animator.ApplySettings(_appearance);
        ToastMarquee.SetMotionEnabled(!_appearance.ReduceMotion);
        PromptMarquee.SetMotionEnabled(!_appearance.ReduceMotion);
        if (_appearance.ReduceMotion) EndWalk();
        if (_appliedScalePercent != _appearance.PetScalePercent)
        {
            EndWalk();
            _appliedScalePercent = _appearance.PetScalePercent;
            var scale = _appliedScalePercent / 100.0;
            PetCanvas.LayoutTransform = new ScaleTransform(scale, scale);
            Width = Math.Max(OverlayConstants.MinWindowWidthDip, _animator.CanvasWidth * scale + OverlayConstants.WindowWidthPadding);
            Height = _animator.CanvasHeight * scale + OverlayConstants.WindowHeightPadding;
            if (IsLoaded && IsVisible) ClampAndSave();
        }
        OnSnapshotChanged(_session.Snapshot);
    }

    public void TakeAWalk()
    {
        if (_dragStart is not null || _session.Snapshot.IsQuiet ||
            !_content.TryGetBehavior(BehaviorIds.Walk, out var walk) || walk.Duration is not { TotalSeconds: > 0 } duration)
            return;

        ShowPet();
        _session.PreviewAnimation(BehaviorIds.Walk);
        if (_appearance.ReduceMotion ||
            !OverlayMonitorBounds.TryGetWorkAreaDip(this, OverlayMonitorBounds.ResolveDeviceName(this), out var work))
            return;

        _walkHome = Left;
        var right = Math.Clamp(work.Right - Width - Left, 0, OverlayConstants.MaxWalkDistanceDip);
        var left = Math.Clamp(Left - work.Left, 0, OverlayConstants.MaxWalkDistanceDip);
        _walkDistance = right >= left ? right : -left;
        if (Math.Abs(_walkDistance) < OverlayConstants.MinWalkDistanceDip) return;
        _walkDuration = duration.TotalSeconds;
        _walkStarted = System.Diagnostics.Stopwatch.GetTimestamp();
    }

    private void UpdateWalk(string behaviorId)
    {
        if (_walkStarted == 0) return;
        var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(_walkStarted).TotalSeconds;
        if (_appearance.ReduceMotion || _session.Snapshot.IsQuiet || behaviorId != BehaviorIds.Walk || elapsed >= _walkDuration)
        {
            EndWalk();
            return;
        }

        // Ease at both turns; always stay on the original monitor and never change the saved position.
        var progress = elapsed / _walkDuration;
        Left = _walkHome + _walkDistance * (1 - Math.Cos(progress * Math.Tau)) / 2;
        _animator.FaceLeft(progress < 0.5 ? _walkDistance < 0 : _walkDistance > 0);
    }

    private void EndWalk()
    {
        if (_walkStarted == 0) return;
        _walkStarted = 0;
        Left = _walkHome;
        _animator.FaceLeft(false);
    }

    public void ShowPet()
    {
        Show();
        Visibility = Visibility.Visible;
        Topmost = true;
        EnsureVisibleTimers();
        ClampAndSave();
    }

    public void HidePet()
    {
        EndWalk();
        Visibility = Visibility.Hidden;
        StopVisibleTimers();
        OverlayClickThrough.SetClickThrough(this, false);
        _clickThrough = false;
        if (IsLoaded) PersistWindowBounds();
    }

    public void PrepareExit()
    {
        _suppressClose = true;
        EndWalk();
        StopVisibleTimers();
        _toastTimer.Stop();
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _session.SnapshotChanged -= OnSnapshotChanged;
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        void Reclamp()
        {
            if (!IsVisible) return;
            ClampAndSave();
        }

        if (Dispatcher.CheckAccess())
            Reclamp();
        else
            Dispatcher.BeginInvoke(Reclamp);
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
            EnsureVisibleTimers();
        else
            StopVisibleTimers();
    }

    private void EnsureVisibleTimers()
    {
        if (!IsVisible) return;
        if (!_renderTimer.IsEnabled)
            _renderTimer.Start();
        if (!_hitPollTimer.IsEnabled)
            _hitPollTimer.Start();
    }

    private void StopVisibleTimers()
    {
        _renderTimer.Stop();
        _hitPollTimer.Stop();
    }

    private void UpdateClickThroughFromCursor()
    {
        if (!IsVisible || _dragStart is not null) return;

        var screen = System.Windows.Forms.Control.MousePosition;
        var overInteractive = IsOverInteractive(new Point(screen.X, screen.Y));
        SetClickThrough(!overInteractive);
    }

    private bool IsOverInteractive(Point screenPoint)
    {
        try
        {
            return _animator.HitsPet(PetCanvas.PointFromScreen(screenPoint));
        }
        catch (InvalidOperationException)
        {

            return true;
        }
    }

    private void SetClickThrough(bool enabled)
    {
        if (_clickThrough == enabled) return;
        _clickThrough = enabled;
        OverlayClickThrough.SetClickThrough(this, enabled);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplySavedPosition(_session.CaptureSave().Window);
        OnSnapshotChanged(_session.Snapshot);
        Topmost = true;
        EnsureVisibleTimers();
    }

    private void OnSnapshotChanged(PetSnapshot snapshot)
    {
        void Update()
        {
            var current = _session.Snapshot;
            var prompt = current.IsQuiet ? null : current.ActivePrompt;
            PromptBubble.Visibility = prompt is not null ? Visibility.Visible : Visibility.Collapsed;
            if (prompt is not null)
            {
                PromptMarquee.SetText(OverlayConstants.PromptLabel(_content, prompt.MessageKey));
                PromptCount.Text = $"({prompt.RemainingClicks})";
            }
            else if (PromptMarquee.HasText)
            {
                PromptMarquee.Stop();
            }

            if (current.IsQuiet && ToastBubble.Visibility == Visibility.Visible)
            {
                _toastTimer.Stop();
                ToastMarquee.Stop();
                ToastBubble.Visibility = Visibility.Collapsed;
            }

            Opacity = current.IsQuiet
                ? QuietHours.ClampOpacity(_appearance.QuietOpacity)
                : 1.0;
        }

        if (Dispatcher.CheckAccess())
            Update();
        else
            Dispatcher.BeginInvoke(Update);
    }

    private void PetCanvas_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var local = e.GetPosition(PetCanvas);
        if (!_animator.HitsPet(local))
            return;

        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            EndWalk();
            _dragStart = e.GetPosition(this);
            CaptureMouse();
            SetClickThrough(false);
            e.Handled = true;
            return;
        }

        _session.Interact(PetActionIds.Pet);
        e.Handled = true;
    }

    private void PetCanvas_OnMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var local = e.GetPosition(PetCanvas);
        if (!_animator.HitsPet(local))
            return;

        var prompt = _session.Snapshot.ActivePrompt;
        if (prompt is null)
        {
            _session.Interact(PetActionIds.DismissPrompt);
            e.Handled = true;
            return;
        }

        if (_content.TryGetCareAction(prompt.ActionId, out _))
            _session.Interact(prompt.ActionId);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragStart is null || e.LeftButton != MouseButtonState.Pressed) return;

        var current = e.GetPosition(this);
        Left += current.X - _dragStart.Value.X;
        Top += current.Y - _dragStart.Value.Y;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_dragStart is null) return;
        _dragStart = null;
        ReleaseMouseCapture();
        ClampAndSave();
    }

    private void ClampAndSave()
    {
        EndWalk();
        OverlayMonitorBounds.ClampToScreens(this);
        PersistWindowBounds();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_suppressClose) return;
        e.Cancel = true;
        HidePet();
    }

    private void PersistWindowBounds()
    {
        _session.UpdateWindow(new WindowSave
        {
            Left = Left,
            Top = Top,
            IsVisible = Visibility == Visibility.Visible,
            MonitorDeviceName = OverlayMonitorBounds.ResolveDeviceName(this)
        });
    }

    private void ApplySavedPosition(WindowSave window)
    {
        if (!OverlayMonitorBounds.TryGetWorkAreaDip(this, window.MonitorDeviceName, out var work))
            work = new Rect(0, 0, SystemParameters.WorkArea.Width, SystemParameters.WorkArea.Height);

        if (window.Left is null || window.Top is null)
        {
            Left = work.Right - Width - OverlayConstants.DefaultMarginX;
            Top = work.Bottom - Height - OverlayConstants.DefaultMarginY;
        }
        else
        {
            Left = window.Left.Value;
            Top = window.Top.Value;
            OverlayMonitorBounds.ClampToScreens(this);
        }

    }
}
