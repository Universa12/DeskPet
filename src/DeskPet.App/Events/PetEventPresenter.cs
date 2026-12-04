using DeskPet.App.Overlay;
using DeskPet.Core.Abstractions;
using DeskPet.Core.Events;
using Microsoft.Extensions.Logging;

namespace DeskPet.App.Events;

public sealed class PetEventPresenter : IDisposable
{
    private readonly IPetSession _session;
    private readonly PetOverlayWindow _overlay;
    private readonly ISoundService _sound;
    private readonly IContentCatalog _catalog;
    private readonly ILogger<PetEventPresenter> _logger;

    public PetEventPresenter(
        IPetSession session,
        PetOverlayWindow overlay,
        ISoundService sound,
        IContentCatalog catalog,
        ILogger<PetEventPresenter> logger)
    {
        _session = session;
        _overlay = overlay;
        _sound = sound;
        _catalog = catalog;
        _logger = logger;
        _session.EventsCommitted += OnEvents;
    }

    private void OnEvents(IReadOnlyList<IPetEvent> events)
    {
        bool? showDiscoveries = null;
        foreach (var e in events)
        {
            _logger.LogInformation("PetEvent {Type} {Detail}", e.GetType().Name, PetEventUiMap.Detail(e));
            if (_session.Snapshot.IsQuiet) continue;
            if (e is SecretUnlocked or LoreUnlocked or DreamUnlocked or CosmeticUnlocked or BlueprintUnlocked)
            {
                showDiscoveries ??= _session.CaptureSave().Settings.ShowDiscoveryToasts;
                if (showDiscoveries != true) continue;
            }

            if (PetEventUiMap.Toast(_catalog, e) is { } toast) _overlay.ShowToast(toast);
            if (PetEventUiMap.Cue(e) is { } cue) _sound.Play(cue);
        }
    }

    public void Dispose()
    {
        _session.EventsCommitted -= OnEvents;
    }
}
