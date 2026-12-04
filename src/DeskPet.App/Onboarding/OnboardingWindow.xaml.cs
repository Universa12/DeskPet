using System.Windows;
using DeskPet.App.Windows;
using DeskPet.Core.Abstractions;

namespace DeskPet.App.Onboarding;

public partial class OnboardingWindow : Window
{
    private readonly IPetSession _session;
    private readonly ISaveStore _saveStore;

    public OnboardingWindow(IPetSession session, ISaveStore saveStore)
    {
        _session = session;
        _saveStore = saveStore;
        InitializeComponent();
        UtilityWindowChrome.AttachHideOnClose(this);
    }

    public void ShowIfNeeded()
    {
        if (_session.CaptureSave().Settings.OnboardingCompleted)
            return;

        Show();
        Activate();
    }

    private async void OnGotItClick(object sender, RoutedEventArgs e)
    {
        var settings = _session.CaptureSave().Settings with { OnboardingCompleted = true };
        _session.UpdateSettings(settings);
        try
        {
            await _saveStore.SaveAsync(_session.CaptureSave());
        }
        catch
        {

        }

        Hide();
    }
}
