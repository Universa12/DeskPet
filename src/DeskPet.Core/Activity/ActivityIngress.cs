using DeskPet.Core.Abstractions;
using DeskPet.Core.Secrets;
using DeskPet.Core.Simulation;

namespace DeskPet.Core.Activity;

public sealed class ActivityIngress : IActivityIngress
{
    private readonly IAppClock _clock;
    private readonly DateTimeOffset _startedUtc;
    private int _clicks;
    private int _keys;
    private int _words;
    private bool _inWord;
    private readonly byte[] _secretRing = new byte[SecretKeyCodes.WindowCapacity];
    private int _secretHead;
    private int _secretCount;
    private DateTimeOffset? _lastEventUtc;
    private DateTimeOffset _windowStartUtc;
    private int _windowCount;
    private readonly object _gate = new();

    public ActivityIngress(IAppClock clock)
    {
        _clock = clock;
        _startedUtc = clock.UtcNow;
        _windowStartUtc = clock.UtcNow;
    }

    public void OnClick(DateTimeOffset utcTimestamp)
    {
        lock (_gate)
        {
            if (!TryAccept(utcTimestamp)) return;
            _clicks++;
            _lastEventUtc = utcTimestamp;
        }
    }

    public void OnKey(KeySignal key, DateTimeOffset utcTimestamp)
    {
        lock (_gate)
        {
            if (!TryAccept(utcTimestamp)) return;
            _keys++;
            _words += WordBoundary.OnKey(key.VirtualKey, ref _inWord);
            if (SecretKeyCodes.IsTrackable(key.VirtualKey))
                AppendSecretKey((byte)key.VirtualKey);

            _lastEventUtc = utcTimestamp;
        }
    }

    public ActivitySample SampleAndReset()
    {
        lock (_gate)
        {
            var now = _clock.UtcNow;
            var idle = _lastEventUtc is { } last
                ? now - last
                : now - _startedUtc;
            if (idle < TimeSpan.Zero) idle = TimeSpan.Zero;

            byte[]? secretKeys = null;
            if (_secretCount > 0)
            {
                secretKeys = new byte[_secretCount];
                CopySecretRing(secretKeys);
                _secretHead = 0;
                _secretCount = 0;
            }

            var clicks = _clicks;
            var keys = _keys;
            var words = _words;
            var sample = new ActivitySample(
                clicks,
                keys,
                idle >= SimConstants.AfkThreshold,
                IdleBeforeSample: idle,
                SecretKeys: secretKeys,
                StyleId: InputStyleCatalog.Classify(clicks, keys),
                Words: words);

            _clicks = 0;
            _keys = 0;
            _words = 0;
            return sample;
        }
    }

    private void AppendSecretKey(byte vk)
    {
        _secretRing[_secretHead] = vk;
        _secretHead = (_secretHead + 1) % SecretKeyCodes.WindowCapacity;
        if (_secretCount < SecretKeyCodes.WindowCapacity)
            _secretCount++;
    }

    private void CopySecretRing(byte[] dest)
    {
        var start = (_secretHead - _secretCount + SecretKeyCodes.WindowCapacity) % SecretKeyCodes.WindowCapacity;
        for (var i = 0; i < _secretCount; i++)
            dest[i] = _secretRing[(start + i) % SecretKeyCodes.WindowCapacity];
    }

    private bool TryAccept(DateTimeOffset utcTimestamp)
    {
        if (utcTimestamp - _windowStartUtc >= TimeSpan.FromSeconds(1))
        {
            _windowStartUtc = utcTimestamp;
            _windowCount = 0;
        }

        if (_windowCount >= SimConstants.MaxInputEventsPerSecond)
            return false;

        _windowCount++;
        return true;
    }
}
