using DeskPet.Core.Events;
using DeskPet.Core.Model;
using DeskPet.Core.Persistence;
using DeskPet.Core.Behavior;

namespace DeskPet.Core.Abstractions;

public interface IPetSession
{
    PetSnapshot Snapshot { get; }
    bool IsStarted { get; }

    void Start(PetSaveData? loaded);
    void Stop();
    PetSaveData CaptureSave();

    void SetDoNotDisturb(bool enabled);
    void UpdateSettings(SettingsSave settings);
    void SetDisplayName(string displayName);
    void Interact(string actionId);

    void PreviewAnimation(string behaviorId);
    void PreviewAnimationSequence(IReadOnlyList<string> behaviorIds);
    void ApplyPresence(in PresenceSignal signal);
    void CommitTick(in SimTickContext context);
    void UpdateWindow(WindowSave window);
    PetBehaviorRef PeekBehavior(DateTimeOffset utcNow);

    event Action<PetSnapshot>? SnapshotChanged;
    event Action<IReadOnlyList<IPetEvent>>? EventsCommitted;
}

public interface IPetSimulation
{
    PetSnapshot Snapshot { get; }

    IReadOnlyList<IPetEvent> Load(PetSaveData data);
    PetSaveData CaptureSave();

    SimTickResult Tick(in SimTickContext context);

    IReadOnlyList<IPetEvent> ApplyPresence(in PresenceSignal signal);
    IReadOnlyList<IPetEvent> Interact(string actionId);
    void TriggerReaction(string behaviorId, string clipId, TimeSpan duration, int priority = Behavior.BehaviorPriorities.Secret);

    void PreviewAnimation(string behaviorId);
    void PreviewAnimationSequence(IReadOnlyList<string> behaviorIds);
    void SetDoNotDisturb(bool enabled);
    void UpdateSettings(SettingsSave settings);
    void SetDisplayName(string displayName);
    void UpdateWindow(WindowSave window);
    PetBehaviorRef PeekBehavior(DateTimeOffset utcNow);
}

public readonly record struct SimTickContext(
    DateTimeOffset UtcNow,
    DateTimeOffset LocalNow,
    TimeSpan Delta,
    ActivitySample ActivitySinceLastTick,
    bool IsFullscreenQuiet);

public readonly record struct SimTickResult(
    PetSnapshot Snapshot,
    IReadOnlyList<IPetEvent> Events);
