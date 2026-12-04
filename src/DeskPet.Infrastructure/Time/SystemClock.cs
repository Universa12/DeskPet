using DeskPet.Core.Abstractions;

namespace DeskPet.Infrastructure.Time;

public sealed class SystemClock : IAppClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    public DateTimeOffset LocalNow => DateTimeOffset.Now;
}
