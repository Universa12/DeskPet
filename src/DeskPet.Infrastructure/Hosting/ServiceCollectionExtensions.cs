using DeskPet.Core.Abstractions;
using DeskPet.Core.Activity;
using DeskPet.Core.Persistence;
using DeskPet.Core.Presence;
using DeskPet.Core.Secrets;
using DeskPet.Core.Simulation;
using DeskPet.Infrastructure.Autostart;
using DeskPet.Infrastructure.Content;
using DeskPet.Infrastructure.Fullscreen;
using DeskPet.Infrastructure.Hooks;
using DeskPet.Infrastructure.Persistence;
using DeskPet.Infrastructure.Time;
using Microsoft.Extensions.DependencyInjection;

namespace DeskPet.Infrastructure.Hosting;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDeskPetCore(this IServiceCollection services)
    {
        services.AddSingleton<IAppClock, SystemClock>();
        services.AddSingleton<ISaveStore, JsonSaveStore>();
        services.AddSingleton<ISaveMigrator, SaveMigrator>();
        services.AddSingleton<IContentCatalog, JsonFileContentCatalog>();
        services.AddSingleton<ISecretMatcher, CompositeSecretMatcher>();
        services.AddSingleton<IActivityIngress, ActivityIngress>();
        services.AddSingleton<IPresenceService, PresenceService>();
        services.AddSingleton<IPetSimulation, PetSimulation>();
        services.AddSingleton<IPetSession, PetSession>();
        services.AddSingleton<IAutostartService, WindowsAutostartService>();
        services.AddSingleton<FullscreenDetector>();
        services.AddSingleton<InputHookService>();

        services.AddHostedService<SimulationHostedService>();
        services.AddHostedService<InputHooksHostedService>();
        services.AddHostedService<PowerEventsHostedService>();
        return services;
    }
}
