using DeskPet.Core.Abstractions;
using DeskPet.Core.Behavior;
using DeskPet.Core.Events;
using DeskPet.Core.Model;
using DeskPet.Core.Persistence;

namespace DeskPet.Core.Simulation;

public sealed class PetSession : IPetSession
{
    private readonly IPetSimulation _simulation;
    private readonly IAppClock _clock;
    private readonly object _gate = new();
    private bool _running;

    public PetSession(IPetSimulation simulation, IAppClock clock)
    {
        _simulation = simulation;
        _clock = clock;
    }

    public PetSnapshot Snapshot
    {
        get
        {
            lock (_gate) return _simulation.Snapshot;
        }
    }

    public bool IsStarted
    {
        get
        {
            lock (_gate) return _running;
        }
    }

    public event Action<PetSnapshot>? SnapshotChanged;
    public event Action<IReadOnlyList<IPetEvent>>? EventsCommitted;

    public void Start(PetSaveData? loaded)
    {
        PetSnapshot snap;
        IReadOnlyList<IPetEvent> loadEvents;
        lock (_gate)
        {
            if (_running) return;

            loadEvents = _simulation.Load(loaded ?? new PetSaveData
            {
                DisplayName = SimConstants.DefaultDisplayName,
                Presence = new PresenceSave
                {
                    LastTickUtc = _clock.UtcNow,
                    LastWakeUtc = _clock.UtcNow
                }
            });
            _running = true;
            snap = _simulation.Snapshot;
        }

        SnapshotChanged?.Invoke(snap);
        if (loadEvents.Count > 0)
            EventsCommitted?.Invoke(loadEvents);
    }

    public void Stop()
    {
        lock (_gate) _running = false;
    }

    public PetSaveData CaptureSave()
    {
        lock (_gate) return _simulation.CaptureSave();
    }

    public void UpdateWindow(WindowSave window)
    {
        lock (_gate) _simulation.UpdateWindow(window);
    }

    public void SetDoNotDisturb(bool enabled)
    {
        PetSnapshot snap;
        lock (_gate)
        {
            _simulation.SetDoNotDisturb(enabled);
            snap = _simulation.Snapshot;
        }

        SnapshotChanged?.Invoke(snap);
    }

    public void UpdateSettings(SettingsSave settings)
    {
        PetSnapshot snap;
        lock (_gate)
        {
            _simulation.UpdateSettings(settings);
            snap = _simulation.Snapshot;
        }

        SnapshotChanged?.Invoke(snap);
    }

    public void SetDisplayName(string displayName)
    {
        PetSnapshot snap;
        lock (_gate)
        {
            _simulation.SetDisplayName(displayName);
            snap = _simulation.Snapshot;
        }

        SnapshotChanged?.Invoke(snap);
    }

    public void Interact(string actionId)
    {
        PetSnapshot snap;
        IReadOnlyList<IPetEvent> events;
        lock (_gate)
        {
            events = _simulation.Interact(actionId);
            snap = _simulation.Snapshot;
        }

        SnapshotChanged?.Invoke(snap);
        if (events.Count > 0)
            EventsCommitted?.Invoke(events);
    }

    public void PreviewAnimation(string behaviorId)
    {
        PetSnapshot snap;
        lock (_gate)
        {
            _simulation.PreviewAnimation(behaviorId);
            snap = _simulation.Snapshot;
        }

        SnapshotChanged?.Invoke(snap);
    }

    public void PreviewAnimationSequence(IReadOnlyList<string> behaviorIds)
    {
        PetSnapshot snap;
        lock (_gate)
        {
            _simulation.PreviewAnimationSequence(behaviorIds);
            snap = _simulation.Snapshot;
        }

        SnapshotChanged?.Invoke(snap);
    }

    public void ApplyPresence(in PresenceSignal signal)
    {
        PetSnapshot snap;
        IReadOnlyList<IPetEvent> events;
        lock (_gate)
        {
            events = _simulation.ApplyPresence(signal);
            snap = _simulation.Snapshot;
        }

        SnapshotChanged?.Invoke(snap);
        if (events.Count > 0)
            EventsCommitted?.Invoke(events);
    }

    public void CommitTick(in SimTickContext context)
    {
        PetSnapshot snap;
        IReadOnlyList<IPetEvent> events;
        lock (_gate)
        {
            if (!_running) return;
            var result = _simulation.Tick(context);
            snap = result.Snapshot;
            events = result.Events;
        }

        SnapshotChanged?.Invoke(snap);
        if (events.Count > 0)
            EventsCommitted?.Invoke(events);
    }

    public PetBehaviorRef PeekBehavior(DateTimeOffset utcNow)
    {
        lock (_gate) return _simulation.PeekBehavior(utcNow);
    }
}
