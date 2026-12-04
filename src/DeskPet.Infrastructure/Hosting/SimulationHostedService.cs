using DeskPet.Core.Abstractions;
using DeskPet.Core.Simulation;
using DeskPet.Infrastructure.Fullscreen;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DeskPet.Infrastructure.Hosting;

public sealed class SimulationHostedService : BackgroundService
{
    private readonly IPetSession _session;
    private readonly IActivityIngress _activity;
    private readonly IAppClock _clock;
    private readonly ISaveStore _saveStore;
    private readonly FullscreenDetector _fullscreen;
    private readonly ILogger<SimulationHostedService> _logger;
    private DateTimeOffset _lastTickUtc;
    private DateTimeOffset _lastSaveUtc;
    private bool _lastFullscreenQuiet;

    public SimulationHostedService(
        IPetSession session,
        IActivityIngress activity,
        IAppClock clock,
        ISaveStore saveStore,
        FullscreenDetector fullscreen,
        ILogger<SimulationHostedService> logger)
    {
        _session = session;
        _activity = activity;
        _clock = clock;
        _saveStore = saveStore;
        _fullscreen = fullscreen;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_session.IsStarted)
        {
            _session.Start(null);
            _logger.LogWarning("Session was not started by App; using defaults");
        }

        _lastTickUtc = _clock.UtcNow;
        _lastSaveUtc = _clock.UtcNow;
        _logger.LogInformation("Simulation loop running ({Name})", _session.Snapshot.DisplayName);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(SimConstants.TickInterval, stoppingToken);
                TickOnce();

                if (_clock.UtcNow - _lastSaveUtc >= SimConstants.AutosaveInterval)
                    await PersistAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Simulation tick failed");
            }
        }

        await PersistAsync(CancellationToken.None);
        _session.Stop();
    }

    private void TickOnce()
    {
        var now = _clock.UtcNow;
        var sample = _activity.SampleAndReset();
        var fullscreen = _fullscreen.IsForegroundFullscreen();
        if (fullscreen != _lastFullscreenQuiet)
        {
            _lastFullscreenQuiet = fullscreen;
            _logger.LogInformation(
                "Fullscreen quiet={Quiet} class={Class}",
                fullscreen,
                _fullscreen.LastForegroundClass ?? "?");
        }

        var ctx = new SimTickContext(
            now,
            _clock.LocalNow,
            now - _lastTickUtc,
            sample,
            fullscreen);
        _session.CommitTick(ctx);
        _lastTickUtc = now;
    }

    private async Task PersistAsync(CancellationToken ct)
    {
        try
        {
            await _saveStore.SaveAsync(_session.CaptureSave(), ct);
            _lastSaveUtc = _clock.UtcNow;
            _logger.LogDebug("Save written");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Save failed");
        }
    }
}
