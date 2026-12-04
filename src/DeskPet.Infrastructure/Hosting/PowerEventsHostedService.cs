using DeskPet.Core.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace DeskPet.Infrastructure.Hosting;

public sealed class PowerEventsHostedService : IHostedService
{
    private readonly IPetSession _session;
    private readonly IAppClock _clock;
    private readonly ISaveStore _saveStore;
    private readonly ILogger<PowerEventsHostedService> _logger;
    private DateTimeOffset? _sleepStartedUtc;
    private readonly SemaphoreSlim _saveGate = new(1, 1);

    public PowerEventsHostedService(
        IPetSession session,
        IAppClock clock,
        ISaveStore saveStore,
        ILogger<PowerEventsHostedService> logger)
    {
        _session = session;
        _clock = clock;
        _saveStore = saveStore;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {

        var sleep = _session.CaptureSave().Presence.SleepStartedUtc;
        if (sleep is not null)
            _sleepStartedUtc = sleep;

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.SessionEnding += OnSessionEnding;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.SessionEnding -= OnSessionEnding;
        return Task.CompletedTask;
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        try
        {
            var now = _clock.UtcNow;
            switch (e.Mode)
            {
                case PowerModes.Suspend:
                    _sleepStartedUtc = now;
                    _session.ApplyPresence(new PresenceSignal(PowerSignalKind.Sleep, now, null));
                    PersistSyncBestEffort();
                    _logger.LogInformation("System suspend → pet sleep");
                    break;

                case PowerModes.Resume:
                {
                    var slept = _sleepStartedUtc is { } start ? now - start : (TimeSpan?)null;
                    _sleepStartedUtc = null;
                    _session.ApplyPresence(new PresenceSignal(PowerSignalKind.Resume, now, slept));
                    _logger.LogInformation("System resume → pet wake ({Sleep})", slept);
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Power event handling failed");
        }
    }

    private void OnSessionEnding(object sender, SessionEndingEventArgs e)
    {
        try
        {
            var now = _clock.UtcNow;
            _session.ApplyPresence(new PresenceSignal(PowerSignalKind.Shutdown, now, null));
            PersistSyncBestEffort();
            _logger.LogInformation("Session ending ({Reason})", e.Reason);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Session ending handler failed");
        }
    }

    private void PersistSyncBestEffort()
    {
        if (!_saveGate.Wait(TimeSpan.FromSeconds(2)))
            return;

        try
        {
            _saveStore.SaveAsync(_session.CaptureSave()).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Emergency save failed");
        }
        finally
        {
            _saveGate.Release();
        }
    }
}
