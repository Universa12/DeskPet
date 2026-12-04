using DeskPet.Core.Abstractions;
using DeskPet.Core.Actions;
using DeskPet.Core.Activity;
using DeskPet.Core.Behavior;
using DeskPet.Core.Care;
using DeskPet.Core.Content;
using DeskPet.Core.Economy;
using DeskPet.Core.Events;
using DeskPet.Core.Lore;
using DeskPet.Core.Model;
using DeskPet.Core.Persistence;
using DeskPet.Core.Presence;
using DeskPet.Core.Secrets;

namespace DeskPet.Core.Simulation;

public sealed class PetSimulation : IPetSimulation
{
    private readonly IAppClock _clock;
    private readonly IPresenceService _presence;
    private readonly IContentCatalog _content;
    private readonly ISecretMatcher _matcher;
    private readonly PetEconomy _economy;
    private readonly CarePipeline _care;
    private readonly SecretRewardApplier _secretRewards;
    private readonly Func<double> _unitRandom;
    private readonly Dictionary<string, DateTimeOffset> _dreamDiscoveries =
        new(StringComparer.OrdinalIgnoreCase);

    private PetSaveData _save = new();
    private PetSnapshot _snapshot;
    private bool _doNotDisturb;
    private bool _fullscreenQuiet;
    private bool _isSleeping;
    private DateTimeOffset? _sleepStartedUtc;
    private ActiveReaction? _reaction;
    private DateTimeOffset _hourlyBudgetUtcHour;
    private double _hourlyEnergyGained;
    private bool _isAfk;
    private DateTimeOffset? _afkSinceUtc;
    private bool _isReposing;
    private bool _justWokeFromSleep;
    private bool _skipNextAwakeDecay;
    private TimeSpan? _pendingWakeSlept;
    private DateTimeOffset? _wakeAtUtc;
    private DayPhase? _lastPhase;
    private Queue<string>? _previewQueue;
    private bool _previewHoldSleep;
    private bool _previewReposing;
    private DateTimeOffset _idleTwoHour;
    private DateTimeOffset _idleTwoFireAt;
    private bool _idleTwoConsumed;
    private readonly Dictionary<string, DateTimeOffset> _styleCooldownUntil =
        new(StringComparer.OrdinalIgnoreCase);

    public PetSimulation(
        IAppClock clock,
        IContentCatalog? content = null,
        ISecretMatcher? matcher = null,
        IPresenceService? presence = null,
        Func<double>? unitRandom = null)
    {
        _clock = clock;
        _presence = presence ?? new PresenceService();
        _content = content ?? EmptyContentCatalog.Instance;
        _matcher = matcher ?? new CompositeSecretMatcher(_content);
        _economy = new PetEconomy(_content);
        _care = new CarePipeline(clock, _content, _economy, r => PushReaction(r));
        _secretRewards = new SecretRewardApplier(_content, _economy, r => PushReaction(r));
        _unitRandom = unitRandom ?? Random.Shared.NextDouble;
        _snapshot = CreateDefaultSnapshot(clock);
    }

    public PetSnapshot Snapshot => _snapshot;

    public IReadOnlyList<IPetEvent> Load(PetSaveData data)
    {
        _save = data;
        _doNotDisturb = data.Settings.DoNotDisturb;
        _sleepStartedUtc = data.Presence.SleepStartedUtc;
        _hourlyBudgetUtcHour = AlignHour(data.Progress.HourlyBudgetUtcHour == default
            ? _clock.UtcNow
            : data.Progress.HourlyBudgetUtcHour);
        _hourlyEnergyGained = data.Progress.HourlyClickBudgetUsed;
        _care.Reset();
        _isAfk = false;
        _afkSinceUtc = null;
        _isReposing = false;
        _reaction = null;
        _skipNextAwakeDecay = false;
        _justWokeFromSleep = false;
        _pendingWakeSlept = null;
        _wakeAtUtc = null;
        _lastPhase = null;
        _previewQueue = null;
        _previewHoldSleep = false;
        _previewReposing = false;
        _idleTwoHour = default;
        _idleTwoFireAt = default;
        _idleTwoConsumed = false;
        _styleCooldownUntil.Clear();
        _secretRewards.LoadFrom(data.Progress, data.SavedAtUtc);
        _economy.LoadFrom(data.Progress, _clock.UtcNow);
        _dreamDiscoveries.Clear();
        DiscoveryLog.Load(_dreamDiscoveries, data.Progress.DreamDiscoveries, data.Progress.UnlockedDreamIds, data.SavedAtUtc);

        var phase = _presence.CurrentPhase(_clock.LocalNow);
        _lastPhase = phase;
        _isSleeping = _sleepStartedUtc is not null;
        _snapshot = ToSnapshot(data, phase, _isSleeping, _clock.UtcNow, _economy.SnapshotResources());

        if (_sleepStartedUtc is { } sleepStart)
        {
            var slept = _clock.UtcNow - sleepStart;
            if (slept < TimeSpan.Zero) slept = TimeSpan.Zero;
            BeginDeferredWake(slept, _clock.UtcNow);
        }

        return Array.Empty<IPetEvent>();
    }

    public PetSaveData CaptureSave()
    {
        return _save with
        {
            SaveVersion = PetSaveVersions.Current,
            PetId = _snapshot.PetId,
            DisplayName = _snapshot.DisplayName,
            SavedAtUtc = _clock.UtcNow,
            Needs = new NeedsSave
            {
                Hunger = _snapshot.Needs.Hunger,
                Mood = _snapshot.Needs.Mood,
                Energy = _snapshot.Needs.Energy,
                Thirst = _snapshot.Needs.Thirst,
                Trust = _snapshot.Needs.Trust
            },
            Presence = _save.Presence with
            {
                LastTickUtc = _snapshot.LastTickUtc,
                SleepStartedUtc = _sleepStartedUtc,
                LastWakeUtc = _save.Presence.LastWakeUtc,
                SessionUptimeSeconds = _save.Presence.SessionUptimeSeconds
            },
            Settings = _save.Settings with { DoNotDisturb = _doNotDisturb },
            Progress = _secretRewards.CaptureProgress(_economy.CaptureProgress(_save.Progress)) with
            {
                HourlyClickBudgetUsed = _hourlyEnergyGained,
                HourlyBudgetUtcHour = _hourlyBudgetUtcHour,
                DreamDiscoveries = DiscoveryLog.Capture(_dreamDiscoveries),
                UnlockedDreamIds = DiscoveryLog.SortedIds(_dreamDiscoveries)
            }
        };
    }

    public SimTickResult Tick(in SimTickContext context)
    {
        List<IPetEvent>? events = null;
        TryCompleteDeferredWake(context.UtcNow, ref events);
        var appliedOffline = ApplyOfflineCatchupIfNeeded(context);
        EnsureHourlyBudget(context.UtcNow);

        var needs = _snapshot.Needs;
        var dtHours = Math.Clamp((float)context.Delta.TotalHours, 0f, 1f);
        var phase = _presence.CurrentPhase(context.LocalNow);

        if (_isSleeping)
        {
            needs = ApplySleepDrift(needs, dtHours);
        }
        else
        {
            if (appliedOffline || _skipNextAwakeDecay)
                _skipNextAwakeDecay = false;
            else
                needs = ApplyAwakeDecay(needs, dtHours, context.ActivitySinceLastTick, phase);

            needs = RunAwakeActivityPipeline(needs, context, ref events);
        }

        needs = ClampNeeds(needs);
        ExpireReaction(context.UtcNow);
        _fullscreenQuiet = context.IsFullscreenQuiet && _save.Settings.AutoDndOnFullscreen;
        ProcessSecrets(context, needs, phase, ref events);
        needs = ClampNeeds(needs);
        _economy.TryUnlockCosmetics(needs.Trust, context.UtcNow, ref events);
        ApplyPhaseTransition(phase, context, ref events);

        var quiet = IsQuiet(context);
        _justWokeFromSleep = false;

        if (!_isSleeping)
            TryPlayIdleTwo(needs, context, quiet);

        _snapshot = _snapshot with
        {
            Needs = needs,
            Phase = phase,
            IsSleeping = _isSleeping,
            DoNotDisturb = _doNotDisturb,
            IsQuiet = quiet,
            SoundEnabled = _save.Settings.SoundEnabled,
            ActivePrompt = quiet || _isSleeping ? null : _care.ActivePrompt,
            EquippedCosmeticId = _economy.EquippedCosmeticId,
            Resources = _economy.SnapshotResources(),
            Behavior = ResolveBehavior(needs, context.UtcNow),
            LastTickUtc = context.UtcNow
        };

        if (!_isSleeping)
        {
            _save = _save with
            {
                Presence = _save.Presence with
                {
                    LastTickUtc = context.UtcNow,
                    SessionUptimeSeconds = _save.Presence.SessionUptimeSeconds + context.Delta.TotalSeconds
                }
            };
        }
        else
        {
            _save = _save with
            {
                Presence = _save.Presence with { LastTickUtc = context.UtcNow }
            };
        }

        return new SimTickResult(_snapshot, (IReadOnlyList<IPetEvent>?)events ?? Array.Empty<IPetEvent>());
    }

    private void ApplyActivity(in ActivityDelta delta, DateTimeOffset localNow)
    {
        var clicks = Math.Max(0, delta.Clicks);
        var keys = Math.Max(0, delta.Keys);
        var words = Math.Max(0, delta.Words);
        if (clicks == 0 && keys == 0 && words == 0)
            return;

        var progress = _save.Progress;
        var stats = RollActivityPeriods(progress.Activity, localNow);
        stats = stats with
        {
            DayClicks = stats.DayClicks + clicks,
            DayKeys = stats.DayKeys + keys,
            DayWords = stats.DayWords + words,
            MonthClicks = stats.MonthClicks + clicks,
            MonthKeys = stats.MonthKeys + keys,
            MonthWords = stats.MonthWords + words,
            LifetimeClicks = stats.LifetimeClicks + clicks,
            LifetimeKeys = stats.LifetimeKeys + keys,
            LifetimeWords = stats.LifetimeWords + words
        };

        _save = _save with
        {
            Progress = progress with { Activity = stats }
        };
    }

    private static ActivityStatsSave RollActivityPeriods(ActivityStatsSave stats, DateTimeOffset localNow)
    {
        var day = localNow.ToString("yyyy-MM-dd");
        var month = localNow.ToString("yyyy-MM");

        if (!string.Equals(stats.DayLocal, day, StringComparison.Ordinal))
        {
            stats = stats with
            {
                DayLocal = day,
                DayClicks = 0,
                DayKeys = 0,
                DayWords = 0
            };
        }

        if (!string.Equals(stats.MonthLocal, month, StringComparison.Ordinal))
        {
            stats = stats with
            {
                MonthLocal = month,
                MonthClicks = 0,
                MonthKeys = 0,
                MonthWords = 0
            };
        }

        return stats;
    }

    public IReadOnlyList<IPetEvent> ApplyPresence(in PresenceSignal signal)
    {
        if (signal.Kind is PowerSignalKind.Sleep or PowerSignalKind.Shutdown)
        {
            _isSleeping = true;
            _sleepStartedUtc = signal.UtcTimestamp;
            _isReposing = false;
            _care.ClearPrompt();
            _reaction = null;
            _previewQueue = null;
            _previewHoldSleep = false;
            _previewReposing = false;
            _snapshot = _snapshot with
            {
                IsSleeping = true,
                Behavior = BehaviorCatalog.Sleep,
                ActivePrompt = null
            };
            _save = _save with
            {
                Presence = _save.Presence with { SleepStartedUtc = _sleepStartedUtc }
            };
            return Array.Empty<IPetEvent>();
        }

        if (signal.Kind is PowerSignalKind.Resume)
        {
            var slept = signal.SleepDuration
                ?? (_sleepStartedUtc is { } start ? signal.UtcTimestamp - start : TimeSpan.Zero);
            if (slept < TimeSpan.Zero) slept = TimeSpan.Zero;

            BeginDeferredWake(slept, signal.UtcTimestamp);
            return Array.Empty<IPetEvent>();
        }

        return Array.Empty<IPetEvent>();
    }

    public IReadOnlyList<IPetEvent> Interact(string actionId)
    {
        if (string.IsNullOrWhiteSpace(actionId))
            return Array.Empty<IPetEvent>();

        List<IPetEvent>? events = null;
        var needs = _snapshot.Needs;
        var utc = _clock.UtcNow;
        actionId = actionId.Trim();
        if (_content.TryGetCareAction(actionId, out var care) && care.RequiresAvailableReaction &&
            (_isSleeping || IsQuietNow() ||
             (_reaction is { } current && current.IsActive(utc) &&
              current.Priority >= BehaviorResolver.ForBehaviorId(_content, care.ReactionId!, utc).Priority)))
            return Array.Empty<IPetEvent>();

        var services = new InteractServices
        {
            Care = _care,
            Economy = _economy,
            Content = _content,
            ClearAfk = ClearAfkState,
            PushReaction = r => PushReaction(r)
        };

        var outcome = InteractRouter.Dispatch(
            actionId, in services, ref needs, utc, ref events);

        if (outcome is InteractOutcome.NotMatched or InteractOutcome.Rejected)
            return Array.Empty<IPetEvent>();

        if (outcome is InteractOutcome.Applied)
            _economy.TryUnlockCosmetics(needs.Trust, utc, ref events);

        _snapshot = PublishNeeds(needs);
        return (IReadOnlyList<IPetEvent>?)events ?? Array.Empty<IPetEvent>();
    }

    public void TriggerReaction(string behaviorId, string clipId, TimeSpan duration, int priority = BehaviorPriorities.Secret)
    {
        if (string.IsNullOrWhiteSpace(behaviorId) || string.IsNullOrWhiteSpace(clipId))
            throw new ArgumentException("behaviorId and clipId are required.");
        if (duration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(duration));

        PushReaction(BehaviorResolver.Custom(behaviorId, clipId, duration, _clock.UtcNow, priority));
        _snapshot = _snapshot with
        {
            Behavior = ResolveBehavior(_snapshot.Needs, _clock.UtcNow)
        };
    }

    public void PreviewAnimation(string behaviorId) =>
        PreviewAnimationSequence([behaviorId]);

    public void PreviewAnimationSequence(IReadOnlyList<string> behaviorIds)
    {
        if (behaviorIds is null || behaviorIds.Count == 0)
            throw new ArgumentException("At least one behavior id is required.", nameof(behaviorIds));

        var steps = behaviorIds.Select(id => id.Trim()).ToArray();
        foreach (var id in steps)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("Behavior id is required.", nameof(behaviorIds));
            if (!_content.TryGetBehavior(id, out _))
                throw new ArgumentException($"Unknown behavior '{id}'.", nameof(behaviorIds));
        }

        _previewQueue = null;
        _previewHoldSleep = false;
        _previewReposing = false;

        if (IsReposePreviewChain(steps))
        {
            _previewReposing = true;
            PlayPreviewReaction(BehaviorIds.StartRepose, _clock.UtcNow);
            _snapshot = _snapshot with
            {
                Behavior = ResolveBehavior(_snapshot.Needs, _clock.UtcNow)
            };
            return;
        }

        if (IsSleepWakePreviewChain(steps))
        {
            _previewHoldSleep = true;
            _previewQueue = new Queue<string>([BehaviorIds.WakeUp]);
            PlayPreviewReaction(BehaviorIds.Sleep, _clock.UtcNow);
            _snapshot = _snapshot with
            {
                Behavior = ResolveBehavior(_snapshot.Needs, _clock.UtcNow)
            };
            return;
        }

        _previewQueue = new Queue<string>(steps);
        PlayNextPreviewStep(_clock.UtcNow);
        _snapshot = _snapshot with
        {
            Behavior = ResolveBehavior(_snapshot.Needs, _clock.UtcNow)
        };
    }

    private static bool IsReposePreviewChain(IReadOnlyList<string> steps) =>
        steps.Count >= 2
        && string.Equals(steps[0], BehaviorIds.StartRepose, StringComparison.OrdinalIgnoreCase)
        && string.Equals(steps[^1], BehaviorIds.Repose, StringComparison.OrdinalIgnoreCase);

    private static bool IsSleepWakePreviewChain(IReadOnlyList<string> steps) =>
        steps.Count >= 2
        && string.Equals(steps[0], BehaviorIds.Sleep, StringComparison.OrdinalIgnoreCase)
        && string.Equals(steps[^1], BehaviorIds.WakeUp, StringComparison.OrdinalIgnoreCase);

    private void PlayNextPreviewStep(DateTimeOffset utcNow)
    {
        if (_previewQueue is null || _previewQueue.Count == 0)
        {
            _previewQueue = null;
            return;
        }

        var behaviorId = _previewQueue.Dequeue();
        PlayPreviewReaction(behaviorId, utcNow);
        if (string.Equals(behaviorId, BehaviorIds.WakeUp, StringComparison.OrdinalIgnoreCase))
            _previewHoldSleep = false;
    }

    private void PlayPreviewReaction(string behaviorId, DateTimeOffset utcNow)
    {
        if (!_content.TryGetBehavior(behaviorId, out var def))
        {
            _previewQueue = null;
            return;
        }

        var clipId = string.IsNullOrWhiteSpace(def.ClipId) ? behaviorId : def.ClipId;
        var duration = ResolvePreviewDuration(def, clipId);
        PushReaction(
            BehaviorResolver.Custom(
                behaviorId,
                clipId,
                duration,
                utcNow,
                BehaviorPriorities.Preview),
            force: true);
    }

    private TimeSpan ResolvePreviewDuration(BehaviorContent def, string clipId)
    {
        if (def.Duration is { } d && d > TimeSpan.Zero)
            return d;

        if (string.Equals(clipId, ClipIds.StartRepose, StringComparison.OrdinalIgnoreCase))
            return SimConstants.StartReposeFlash;
        if (string.Equals(clipId, ClipIds.WakeUp, StringComparison.OrdinalIgnoreCase))
            return SimConstants.WakeUpFlash;

        if (_content.TryGetClip(clipId, out var clip) && clip.Loop)
            return TimeSpan.FromSeconds(6);

        return TimeSpan.FromSeconds(3);
    }

    public void SetDoNotDisturb(bool enabled)
    {
        UpdateSettings(_save.Settings with { DoNotDisturb = enabled });
    }

    public void UpdateSettings(SettingsSave settings)
    {
        _save = _save with { Settings = settings };
        _doNotDisturb = settings.DoNotDisturb;
        if (_doNotDisturb)
            _care.ClearPrompt();

        _snapshot = _snapshot with
        {
            DoNotDisturb = _doNotDisturb,
            IsQuiet = IsQuietNow(),
            ActivePrompt = _doNotDisturb ? null : _care.ActivePrompt,
            SoundEnabled = settings.SoundEnabled,
            Behavior = ResolveBehavior(_snapshot.Needs, _clock.UtcNow)
        };
    }

    public void SetDisplayName(string displayName)
    {
        var name = NormalizeDisplayName(displayName);
        _save = _save with { DisplayName = name };
        _snapshot = _snapshot with { DisplayName = name };
    }

    public static string NormalizeDisplayName(string? displayName)
    {
        var trimmed = (displayName ?? string.Empty).Trim();
        if (trimmed.Length == 0)
            return SimConstants.DefaultDisplayName;
        if (trimmed.Length > SimConstants.MaxDisplayNameLength)
            trimmed = trimmed[..SimConstants.MaxDisplayNameLength].TrimEnd();
        return trimmed.Length == 0 ? SimConstants.DefaultDisplayName : trimmed;
    }

    public void UpdateWindow(WindowSave window)
    {
        _save = _save with { Window = window };
    }

    private PetSnapshot PublishNeeds(PetNeeds needs)
    {
        needs = ClampNeeds(needs);
        return _snapshot with
        {
            Needs = needs,
            ActivePrompt = _care.ActivePrompt,
            EquippedCosmeticId = _economy.EquippedCosmeticId,
            Resources = _economy.SnapshotResources(),
            Behavior = ResolveBehavior(needs, _clock.UtcNow),
            IsQuiet = IsQuietNow(),
            SoundEnabled = _save.Settings.SoundEnabled
        };
    }

    private void BeginDeferredWake(TimeSpan slept, DateTimeOffset now)
    {
        _pendingWakeSlept = slept;
        _wakeAtUtc = now + SimConstants.PostSleepLinger;
        _isSleeping = true;
        _isReposing = false;
        _care.ClearPrompt();
        _reaction = null;
        _previewQueue = null;
        _previewHoldSleep = false;
        _previewReposing = false;
        _skipNextAwakeDecay = true;

        _snapshot = _snapshot with
        {
            IsSleeping = true,
            Behavior = BehaviorCatalog.Sleep,
            ActivePrompt = null,
            LastTickUtc = now
        };
    }

    private void TryCompleteDeferredWake(DateTimeOffset utcNow, ref List<IPetEvent>? events)
    {
        if (_pendingWakeSlept is not { } slept || _wakeAtUtc is not { } at)
            return;
        if (utcNow < at)
            return;

        _pendingWakeSlept = null;
        _wakeAtUtc = null;
        ApplyWakeInternal(slept, utcNow, ref events);
        PetEventLog.Add(ref events, new PetWokeFromSleep(slept, WakeReactionTable.ReactionKey(slept), utcNow));
    }

    private void ApplyWakeInternal(TimeSpan slept, DateTimeOffset utcNow, ref List<IPetEvent>? events)
    {
        var hours = Math.Clamp((float)slept.TotalHours, 0f, SimConstants.OfflineCatchupMaxHours);
        var needs = ClampNeeds(ApplySleepDrift(_snapshot.Needs, hours));

        _isSleeping = false;
        _sleepStartedUtc = null;
        PushWakeReaction(slept, utcNow);
        _justWokeFromSleep = true;

        _skipNextAwakeDecay = true;
        GrantDreamsFromSleep(slept, utcNow, ref events);
        _snapshot = _snapshot with
        {
            IsSleeping = false,
            Needs = needs,
            Resources = _economy.SnapshotResources(),
            Behavior = ResolveBehavior(needs, utcNow),
            LastTickUtc = utcNow
        };
        _save = _save with
        {
            Presence = _save.Presence with
            {
                SleepStartedUtc = null,
                LastWakeUtc = utcNow,
                LastTickUtc = utcNow,
                SessionUptimeSeconds = 0
            }
        };
    }

    private void GrantDreamsFromSleep(TimeSpan slept, DateTimeOffset utcNow, ref List<IPetEvent>? events)
    {
        if (slept < SimConstants.DreamsMinSleep) return;
        var amount = Math.Clamp(
            (int)Math.Floor(slept.TotalHours * SimConstants.DreamsPerSleepHour),
            0,
            SimConstants.DreamsPerWakeCap);
        if (amount > 0)
            _economy.GainResource(ResourceIds.Dreams, amount, utcNow, ref events);

        TryUnlockDreamJournal(slept, utcNow, ref events);
    }

    private void TryUnlockDreamJournal(TimeSpan slept, DateTimeOffset utcNow, ref List<IPetEvent>? events)
    {
        var hours = slept.TotalHours;

        DreamDefinition? candidate = null;
        foreach (var dream in _content.Dreams)
        {
            if (_dreamDiscoveries.ContainsKey(dream.Id)) continue;
            if (hours + 1e-9 < dream.MinSleepHours) continue;
            candidate = dream;
            break;
        }

        if (candidate is null) return;
        if (_unitRandom() >= SimConstants.DreamUnlockChance) return;

        _dreamDiscoveries[candidate.Id] = utcNow;
        PetEventLog.Add(ref events, new DreamUnlocked(candidate.Id, utcNow));
    }

    private void PushWakeReaction(TimeSpan slept, DateTimeOffset utcNow) =>
        PushReaction(WakeReactionTable.ToReaction(WakeReactionTable.Resolve(slept), _content, utcNow));

    private PetNeeds RunAwakeActivityPipeline(
        PetNeeds needs,
        in SimTickContext context,
        ref List<IPetEvent>? events)
    {
        needs = ApplyActivityEnergy(needs, context.ActivitySinceLastTick, ref events, context.UtcNow);
        needs = _care.ApplyPromptProgress(needs, context.ActivitySinceLastTick, _doNotDisturb, _isSleeping, context.UtcNow, ref events);
        ApplyInputStyle(ref needs, context);
        UpdateAfk(context, ref events);
        TryAskForCare(needs, context, ref events, quiet: IsQuiet(context));
        return needs;
    }

    private void PushReaction(in ActiveReaction next, bool force = false)
    {
        if (!force &&
            _reaction is { } current &&
            current.IsActive(_clock.UtcNow) &&
            current.Priority > next.Priority)
            return;

        _reaction = next;
    }

    private void ExpireReaction(DateTimeOffset utcNow)
    {
        if (_reaction is not { } r || r.IsActive(utcNow))
            return;

        if (_previewQueue is { Count: > 0 })
        {
            PlayNextPreviewStep(utcNow);
            return;
        }

        _reaction = null;
        _previewQueue = null;
        _previewHoldSleep = false;
        // Keep _previewReposing so base stays repose after start.repose.
    }

    private void ApplyInputStyle(ref PetNeeds needs, in SimTickContext context)
    {
        if (_isSleeping || IsQuiet(context)) return;

        var styleId = context.ActivitySinceLastTick.StyleId;
        if (!InputStyleCatalog.TryGetEffect(styleId, out var effect))
            return;

        var utc = context.UtcNow;
        if (_styleCooldownUntil.TryGetValue(effect.Id, out var until) && utc < until)
            return;

        if (effect.MoodDelta != 0f)
            needs = needs with { Mood = needs.Mood + effect.MoodDelta };

        if (!string.IsNullOrWhiteSpace(effect.ReactionBehaviorId) &&
            effect.ReactionDuration > TimeSpan.Zero)
        {
            PushReaction(BehaviorResolver.FromContentOrDefault(
                _content,
                effect.ReactionBehaviorId,
                effect.FallbackClipId,
                effect.ReactionPriority,
                effect.ReactionDuration,
                utc));
        }

        _styleCooldownUntil[effect.Id] = utc + effect.Cooldown;
    }

    private void ApplyPhaseTransition(DayPhase phase, in SimTickContext context, ref List<IPetEvent>? events)
    {
        if (_lastPhase is { } prev && prev == phase)
            return;

        var first = _lastPhase is null;
        _lastPhase = phase;
        if (first || _isSleeping || IsQuiet(context))
            return;

        var profile = PhaseAmbience.For(phase);
        PetEventLog.Add(ref events, new PetPhaseChanged(phase, profile.ToastKey, context.UtcNow));

        if (profile.TransitionBehaviorId is null) return;

        PushReaction(BehaviorResolver.FromContentOrDefault(
            _content,
            profile.TransitionBehaviorId,
            profile.FallbackClipId,
            BehaviorPriorities.Phase,
            SimConstants.PhaseTransitionFlash,
            context.UtcNow));
    }

    private void ProcessSecrets(
        in SimTickContext context,
        PetNeeds needs,
        DayPhase phase,
        ref List<IPetEvent>? events)
    {
        var keys = context.ActivitySinceLastTick.SecretKeys;
        if (!_save.Settings.SecretsEnabled || _isSleeping || keys is null || keys.Length == 0)
            return;

        var matchCtx = new SecretMatchContext(
            context.LocalNow,
            phase,
            _justWokeFromSleep,
            needs.Trust,
            IsQuiet(context));

        foreach (var vk in keys)
        {
            if (_matcher.TryPushKey(vk, matchCtx, out var match))
                _secretRewards.Apply(match, context.UtcNow, ref events);
        }
    }

    private bool ApplyOfflineCatchupIfNeeded(in SimTickContext context)
    {
        if (_pendingWakeSlept is not null) return false;

        var last = _snapshot.LastTickUtc;
        if (last == default) return false;

        var gap = context.UtcNow - last;
        if (gap < SimConstants.OfflineCatchupMinGap) return false;

        var hours = Math.Clamp((float)gap.TotalHours, 0f, SimConstants.OfflineCatchupMaxHours);
        var needs = ClampNeeds(ApplySleepDrift(_snapshot.Needs, hours));
        _snapshot = _snapshot with { Needs = needs };
        _skipNextAwakeDecay = true;
        return true;
    }

    private PetNeeds ApplyAwakeDecay(
        PetNeeds needs,
        float dtHours,
        ActivitySample activity,
        DayPhase phase)
    {
        var (hungerScale, moodScale) = _economy.DecayScales();
        var hunger = needs.Hunger
                     - SimConstants.HungerDecayPerHourAwake * dtHours
                     * PhaseAmbience.HungerDecayScale(phase) * hungerScale;
        var thirst = needs.Thirst
                     - SimConstants.ThirstDecayPerHourAwake * dtHours
                     * hungerScale;
        var mood = needs.Mood;
        if (activity.WasAfk || activity.Clicks + activity.Keys == 0)
        {
            mood -= SimConstants.MoodDecayPerHourAfk * dtHours
                    * SimConstants.MoodDecayAfkScale
                    * PhaseAmbience.MoodDecayScale(phase) * moodScale;
        }

        var energy = needs.Energy - SimConstants.EnergyIdleDecayPerHour * dtHours;
        return needs with { Hunger = hunger, Mood = mood, Energy = energy, Thirst = thirst };
    }

    private static PetNeeds ApplySleepDrift(PetNeeds needs, float hours)
    {
        return needs with
        {
            Hunger = needs.Hunger - SimConstants.SleepHungerDriftPerHour * hours,
            Thirst = needs.Thirst - SimConstants.SleepThirstDriftPerHour * hours,
            Mood = needs.Mood - SimConstants.SleepMoodDriftPerHour * hours,
            Energy = needs.Energy + SimConstants.SleepEnergyRestorePerHour * hours
        };
    }

    private PetNeeds ApplyActivityEnergy(
        PetNeeds needs,
        ActivitySample activity,
        ref List<IPetEvent>? events,
        DateTimeOffset utcNow)
    {
        if (activity.Clicks == 0 && activity.Keys == 0 && activity.Words == 0)
            return needs;

        if (_doNotDisturb && !_save.Settings.AccumulateActivityInDnd)
            return needs;

        ApplyActivity(new ActivityDelta(activity.Clicks, activity.Keys, activity.Words), _clock.LocalNow);

        var raw = activity.Clicks * SimConstants.EnergyPerClick
                  + activity.Keys * SimConstants.EnergyPerKey;
        var room = Math.Max(0, SimConstants.HourlyEnergyCap - (float)_hourlyEnergyGained);
        var gained = Math.Min(raw, room);
        _hourlyEnergyGained += gained;

        if (_isAfk)
        {
            var afkIdle = _afkSinceUtc is { } since
                ? utcNow - since
                : activity.IdleBeforeSample;
            if (afkIdle < TimeSpan.Zero) afkIdle = TimeSpan.Zero;

            ClearAfkState();

            string? reactionKey = null;
            if (afkIdle >= SimConstants.LongAbsenceForWakeEvent)
            {
                reactionKey = WakeReactionTable.MissedYou.ReactionKey;
                PushReaction(WakeReactionTable.ToReaction(WakeReactionTable.MissedYou, _content, utcNow));
            }

            PetEventLog.Add(ref events, new PetLeftAfk(afkIdle, reactionKey, utcNow));
        }

        _economy.ApplyCoinDrip(activity, needs.Trust, utcNow, ref events);

        return needs with
        {
            Energy = needs.Energy + gained,
            Mood = needs.Mood + gained * SimConstants.MoodFromEnergyScale
        };
    }

    private void UpdateAfk(in SimTickContext context, ref List<IPetEvent>? events)
    {
        if (_isSleeping) return;

        var idle = context.ActivitySinceLastTick.IdleBeforeSample;
        if (!_isAfk && idle >= SimConstants.AfkThreshold)
        {
            _isAfk = true;
            _afkSinceUtc = context.UtcNow - idle;
            PetEventLog.Add(ref events, new PetEnteredAfk(idle, context.UtcNow));
        }

        TryBeginRepose(context.UtcNow, idle);
    }

    private void TryBeginRepose(DateTimeOffset utcNow, TimeSpan idleBeforeSample)
    {
        if (_isReposing || _isSleeping) return;

        var afkFor = _afkSinceUtc is { } since
            ? utcNow - since
            : idleBeforeSample;
        if (afkFor < SimConstants.ReposeThreshold) return;

        _isReposing = true;
        PushReaction(BehaviorResolver.ForBehaviorId(_content, BehaviorIds.StartRepose, utcNow));
    }

    private void ClearAfkState()
    {
        _isAfk = false;
        _afkSinceUtc = null;
        _isReposing = false;
    }

    private bool IsQuiet(in SimTickContext context) =>
        _doNotDisturb
        || (context.IsFullscreenQuiet && _save.Settings.AutoDndOnFullscreen)
        || QuietHours.IsActive(context.LocalNow, _save.Settings);

    private bool IsQuietNow() =>
        _doNotDisturb
        || _fullscreenQuiet
        || QuietHours.IsActive(_clock.LocalNow, _save.Settings);

    private void TryAskForCare(PetNeeds needs, in SimTickContext context, ref List<IPetEvent>? events, bool quiet)
    {
        if (quiet)
        {
            _care.ClearPrompt();
            return;
        }

        _care.MaybeAskForCare(needs, _doNotDisturb, _isSleeping, context.UtcNow, ref events);
    }

    private PetBehaviorRef ResolveBehavior(PetNeeds needs, DateTimeOffset utcNow)
    {
        var isBored = needs.Mood < SimConstants.BoredMoodThreshold || (_isAfk && !_isReposing);
        var prompt = _care.ActivePrompt is not null && !_isSleeping && !_previewHoldSleep
            ? _care.ActivePrompt
            : null;
        var baseBehavior = BehaviorResolver.ResolveBase(
            _isSleeping || _previewHoldSleep,
            _isReposing || _previewReposing,
            hasPrompt: prompt is not null,
            isBored);
        var reaction = _reaction is { } r && r.IsActive(utcNow) ? _reaction : null;
        return BehaviorResolver.Resolve(baseBehavior, reaction, utcNow, prompt?.ActionId);
    }

    public PetBehaviorRef PeekBehavior(DateTimeOffset utcNow) =>
        ResolveBehavior(_snapshot.Needs, utcNow);

    private void EnsureHourlyBudget(DateTimeOffset utcNow)
    {
        var hour = AlignHour(utcNow);
        if (hour != _hourlyBudgetUtcHour)
        {
            _hourlyBudgetUtcHour = hour;
            _hourlyEnergyGained = 0;
        }

        _economy.EnsureHour(utcNow);
    }

    private void EnsureIdleTwoSchedule(DateTimeOffset utcNow)
    {
        var hour = AlignHour(utcNow);
        if (hour == _idleTwoHour)
            return;

        _idleTwoHour = hour;
        _idleTwoConsumed = false;
        var offsetSec = _unitRandom() * TimeSpan.FromHours(1).TotalSeconds;
        _idleTwoFireAt = hour.AddSeconds(offsetSec);
    }

    private void TryPlayIdleTwo(PetNeeds needs, in SimTickContext context, bool quiet)
    {
        EnsureIdleTwoSchedule(context.UtcNow);
        if (_idleTwoConsumed || context.UtcNow < _idleTwoFireAt)
            return;

        _idleTwoConsumed = true;
        if (quiet || _isSleeping)
            return;

        var isBored = needs.Mood < SimConstants.BoredMoodThreshold || (_isAfk && !_isReposing);
        var hasPrompt = _care.ActivePrompt is not null;
        var baseBehavior = BehaviorResolver.ResolveBase(
            isSleeping: false,
            _isReposing || _previewReposing,
            hasPrompt,
            isBored);
        if (baseBehavior != BaseBehavior.Idle)
            return;
        if (_reaction is { } r && r.IsActive(context.UtcNow))
            return;

        PushReaction(BehaviorResolver.ForBehaviorId(_content, BehaviorIds.IdleTwo, context.UtcNow));
    }

    private static DateTimeOffset AlignHour(DateTimeOffset utc) => HourBudget.Align(utc);

    private static PetNeeds ClampNeeds(PetNeeds n) =>
        n with
        {
            Hunger = Clamp(n.Hunger),
            Mood = Clamp(n.Mood),
            Energy = Clamp(n.Energy),
            Thirst = Clamp(n.Thirst),
            Trust = Clamp(n.Trust)
        };

    private static float Clamp(float v) => PetNeedLimits.Clamp(v);

    private static PetSnapshot CreateDefaultSnapshot(IAppClock clock) =>
        ToSnapshot(
            new PetSaveData { DisplayName = SimConstants.DefaultDisplayName },
            DayPhase.Day,
            isSleeping: false,
            clock.UtcNow,
            resources: null);

    private static PetSnapshot ToSnapshot(
        PetSaveData data,
        DayPhase phase,
        bool isSleeping,
        DateTimeOffset fallbackTickUtc,
        IReadOnlyDictionary<string, int>? resources) =>
        new(
            data.PetId,
            string.IsNullOrWhiteSpace(data.DisplayName) ? SimConstants.DefaultDisplayName : NormalizeDisplayName(data.DisplayName),
            isSleeping ? BehaviorCatalog.Sleep : BehaviorCatalog.Idle,
            new PetNeeds(data.Needs.Hunger, data.Needs.Mood, data.Needs.Energy, data.Needs.Thirst, data.Needs.Trust),
            phase,
            IsSleeping: isSleeping,
            DoNotDisturb: data.Settings.DoNotDisturb,
            IsQuiet: data.Settings.DoNotDisturb,
            SoundEnabled: data.Settings.SoundEnabled,
            ActivePrompt: null,
            EquippedCosmeticId: data.Progress.EquippedCosmeticId,
            Resources: ResourceLedger.Copy(resources ?? data.Progress.Resources),
            data.Presence.LastTickUtc == default ? fallbackTickUtc : data.Presence.LastTickUtc);
}
