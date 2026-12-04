namespace DeskPet.Core.Abstractions;

public interface IActivityIngress
{
    void OnClick(DateTimeOffset utcTimestamp);
    void OnKey(KeySignal key, DateTimeOffset utcTimestamp);
    ActivitySample SampleAndReset();
}

public readonly record struct KeySignal(int VirtualKey);

public readonly record struct ActivityDelta(
    int Clicks,
    int Keys,
    int Words);

public readonly record struct ActivitySample(
    int Clicks,
    int Keys,
    bool WasAfk,
    TimeSpan IdleBeforeSample,
    byte[]? SecretKeys = null,
    string StyleId = "neutral",
    int Words = 0);
