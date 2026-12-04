using System.Diagnostics;
using System.IO;
using System.Media;
using DeskPet.Core.Abstractions;
using Serilog;

namespace DeskPet.App.Audio;

// Short original chimes, synthesized in memory; no downloads or system-wide volume changes.
internal sealed class ChimeSoundService : ISoundService, IDisposable
{
    private readonly IPetSession _session;
    private readonly object _gate = new();
    private readonly Dictionary<(string Cue, int Volume), SoundPlayer> _players = new();
    private long _lastStarted;
    private bool _disposed;

    public ChimeSoundService(IPetSession session) => _session = session;

    public void Play(string cueId)
    {
        var volume = Math.Clamp(_session.CaptureSave().Settings.SoundVolumePercent, 0, 100);
        if (volume == 0) return;

        lock (_gate)
        {
            if (_disposed || (_lastStarted != 0 && Stopwatch.GetElapsedTime(_lastStarted).TotalMilliseconds < 450))
                return;
            try
            {
                if (!_players.TryGetValue((cueId, volume), out var player))
                {
                    if (_players.Count >= 12) ClearPlayers();
                    player = new SoundPlayer(CreateWave(cueId, volume));
                    _players[(cueId, volume)] = player;
                }
                player.Play();
                _lastStarted = Stopwatch.GetTimestamp();
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or TimeoutException)
            {
                Log.Debug(ex, "DeskPet sound cue could not play");
                _lastStarted = Stopwatch.GetTimestamp();
            }
        }
    }

    private static MemoryStream CreateWave(string id, int volume)
    {
        double[] notes = id switch
        {
            SoundCueIds.Wake => [523.25, 659.25, 783.99],
            SoundCueIds.Care => [659.25, 523.25],
            SoundCueIds.Secret => [587.33, 783.99, 987.77],
            SoundCueIds.Cosmetic => [659.25, 880],
            SoundCueIds.Shop => [523.25, 698.46],
            _ => [440, 523.25]
        };
        const int rate = 22050;
        const int perNote = rate / 11;
        var bytes = notes.Length * perNote * sizeof(short);
        var stream = new MemoryStream(44 + bytes);
        using var writer = new BinaryWriter(stream, System.Text.Encoding.ASCII, leaveOpen: true);
        writer.Write("RIFF"u8); writer.Write(36 + bytes); writer.Write("WAVEfmt "u8);
        writer.Write(16); writer.Write((short)1); writer.Write((short)1); writer.Write(rate);
        writer.Write(rate * 2); writer.Write((short)2); writer.Write((short)16);
        writer.Write("data"u8); writer.Write(bytes);
        foreach (var note in notes)
            for (var i = 0; i < perNote; i++)
            {
                var t = (double)i / rate;
                var envelope = Math.Min(1, i / 120.0) * Math.Pow(1 - (double)i / perNote, 1.8);
                var a = 2 * Math.PI * note * t;
                writer.Write((short)((Math.Sin(a) + 0.12 * Math.Sin(a * 2)) * envelope * 65 * volume));
            }
        stream.Position = 0;
        return stream;
    }

    private void ClearPlayers()
    {
        foreach (var player in _players.Values)
        {
            player.Stop();
            player.Stream?.Dispose();
            player.Dispose();
        }
        _players.Clear();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            ClearPlayers();
        }
    }
}
