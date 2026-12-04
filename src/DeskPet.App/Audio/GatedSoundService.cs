using DeskPet.Core.Abstractions;

namespace DeskPet.App.Audio;

public sealed class GatedSoundService : ISoundService
{
    private readonly IPetSession _session;
    private readonly ISoundService _inner;

    public GatedSoundService(IPetSession session, ISoundService inner)
    {
        _session = session;
        _inner = inner;
    }

    public void Play(string cueId)
    {
        var snap = _session.Snapshot;
        if (!snap.SoundEnabled || snap.IsQuiet)
            return;

        _inner.Play(cueId);
    }
}
