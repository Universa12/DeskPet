using DeskPet.Infrastructure.Hooks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DeskPet.Infrastructure.Hosting;

public sealed class InputHooksHostedService : IHostedService, IDisposable
{
    private readonly InputHookService _hooks;
    private readonly ILogger<InputHooksHostedService> _logger;

    public InputHooksHostedService(InputHookService hooks, ILogger<InputHooksHostedService> logger)
    {
        _hooks = hooks;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            _hooks.Attach();
            _logger.LogInformation("Input hooks attached");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to attach input hooks");
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _hooks.Detach();
        _logger.LogInformation("Input hooks detached");
        return Task.CompletedTask;
    }

    public void Dispose() => _hooks.Dispose();
}
