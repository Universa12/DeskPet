using DeskPet.App.Album;
using DeskPet.App.Audio;
using DeskPet.App.Corner;
using DeskPet.App.Events;
using DeskPet.App.Hotkeys;
using DeskPet.App.Onboarding;
using DeskPet.App.Overlay;
using DeskPet.App.Settings;
using DeskPet.App.Tray;
using DeskPet.Core;
using DeskPet.Core.Abstractions;
using DeskPet.Infrastructure.Hooks;
using DeskPet.Infrastructure.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using System.Windows;
using System.Windows.Interop;

namespace DeskPet.App;

public partial class App : Application
{
    private const string MutexName = "DeskPet.SingleInstance.v1";
    private Mutex? _mutex;
    private IHost? _host;
    private PetOverlayWindow? _overlay;
    private TrayIconService? _tray;
    private PetEventPresenter? _events;
    private AlbumWindow? _album;
    private CornerWindow? _corner;
    private SettingsWindow? _settings;
    private ToggleVisibilityHotkeyService? _hotkey;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args is ["--smoke-test"])
        {
            try
            {
                DeskPetSmokeTest.Run();
                Console.WriteLine("DeskPet WPF smoke test passed.");
                Shutdown(0);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                Shutdown(1);
            }
            return;
        }

        _mutex = new Mutex(true, MutexName, out var created);
        if (!created)
        {
            MessageBox.Show("DeskPet is already running.", "DeskPet",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        Log.Logger = new LoggerConfiguration()
#if DEBUG
            .MinimumLevel.Debug()
#else
            .MinimumLevel.Information()
#endif
            .WriteTo.File(
                Path.Combine(AppPaths.LogsDirectory, "deskpet-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7,
                shared: true)
            .CreateLogger();

        Log.Information("=== DeskPet starting === LogDir={LogDir}", AppPaths.LogsDirectory);

        _host = Host.CreateDefaultBuilder()
            .UseSerilog()
            .ConfigureServices(services =>
            {
                services.AddDeskPetCore();
                services.AddSingleton<SpriteAppearanceCatalog>();
                services.AddSingleton<PetOverlayWindow>();
                services.AddSingleton<AlbumWindow>();
                services.AddSingleton<CornerWindow>();
                services.AddSingleton<SettingsWindow>();
                services.AddSingleton<OnboardingWindow>();
                services.AddSingleton<TrayIconService>();
                services.AddSingleton<ISoundService>(sp =>
                    new GatedSoundService(
                        sp.GetRequiredService<IPetSession>(),
                        sp.GetRequiredService<ChimeSoundService>()));
                services.AddSingleton<ChimeSoundService>();
                services.AddSingleton<PetEventPresenter>();
            })
            .Build();

        var session = _host.Services.GetRequiredService<IPetSession>();
        var saveStore = _host.Services.GetRequiredService<ISaveStore>();
        var migrator = _host.Services.GetRequiredService<ISaveMigrator>();
        var autostart = _host.Services.GetRequiredService<IAutostartService>();

        try
        {
            var loaded = await saveStore.LoadAsync();
            if (loaded is not null)
                loaded = migrator.Migrate(loaded);
            session.Start(loaded);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to load save");
            session.Start(null);
        }

        try
        {
            var wantAutostart = session.CaptureSave().Settings.Autostart;
            if (autostart.IsEnabled() != wantAutostart)
                autostart.SetEnabled(wantAutostart);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Autostart sync failed");
        }

        _overlay = _host.Services.GetRequiredService<PetOverlayWindow>();
        _album = _host.Services.GetRequiredService<AlbumWindow>();
        _corner = _host.Services.GetRequiredService<CornerWindow>();
        _settings = _host.Services.GetRequiredService<SettingsWindow>();
        _tray = _host.Services.GetRequiredService<TrayIconService>();
        _events = _host.Services.GetRequiredService<PetEventPresenter>();

        _hotkey = new ToggleVisibilityHotkeyService(() =>
        {
            if (_overlay is null) return;
            if (_overlay.IsVisible)
                _overlay.HidePet();
            else
                _overlay.ShowPet();
        });
        _settings.TryApplyHotkey = _hotkey.TryConfigure;
        _settings.Applied = _overlay.ApplySettings;

        _tray.Bind(
            show: () => _overlay.ShowPet(),
            hide: () => _overlay.HidePet(),
            exit: () => Shutdown(),
            album: () => _album.ShowAlbum(),
            corner: () => _corner.ShowCorner(),
            settings: () => _settings.ShowSettings(),
            walk: _overlay.TakeAWalk);

        await _host.StartAsync();

        if (session.CaptureSave().Window.IsVisible)
            _overlay.ShowPet();
        _hotkey.Attach();
        _settings.HotkeyUnavailable = !_hotkey.TryConfigure(session.CaptureSave().Settings);

        var hooks = _host.Services.GetRequiredService<InputHookService>();
        _overlay.SourceInitialized += (_, _) =>
        {
            var helper = new WindowInteropHelper(_overlay);
            hooks.SetIgnoredWindow(helper.Handle);
        };

        {
            var helper = new WindowInteropHelper(_overlay);
            if (helper.Handle != IntPtr.Zero)
                hooks.SetIgnoredWindow(helper.Handle);
        }

        var onboarding = _host.Services.GetRequiredService<OnboardingWindow>();
        onboarding.ShowIfNeeded();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _hotkey?.Dispose();
            _overlay?.PrepareExit();
            _tray?.Dispose();
            _events?.Dispose();

            if (_host is { } host)
            {
                // Simulation owns the final save; WPF must not exit before the hosted service stops.
                try { Task.Run(() => host.StopAsync(TimeSpan.FromSeconds(5))).GetAwaiter().GetResult(); }
                finally { host.Dispose(); }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Shutdown failed");
        }
        finally
        {
            Log.CloseAndFlush();
            try { _mutex?.ReleaseMutex(); } catch {  }
            _mutex?.Dispose();
        }

        base.OnExit(e);
    }
}
