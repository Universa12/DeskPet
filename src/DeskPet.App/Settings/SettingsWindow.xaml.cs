using System.Windows;
using System.Windows.Controls;
using DeskPet.App.Windows;
using DeskPet.App.Overlay;
using DeskPet.Core.Abstractions;
using DeskPet.Core.Persistence;
using DeskPet.Core.Presence;
using DeskPet.Core.Simulation;

namespace DeskPet.App.Settings;

public partial class SettingsWindow : Window
{
    private readonly IPetSession _session;
    private readonly ISaveStore _saveStore;
    private readonly IAutostartService _autostart;
    private readonly SpriteAppearanceCatalog _appearance;
    private static readonly string[] HourLabels =
        Enumerable.Range(0, 24).Select(h => $"{h:00}:00").ToArray();

    public Func<SettingsSave, bool>? TryApplyHotkey { get; set; }
    public Action<SettingsSave>? Applied { get; set; }
    public bool HotkeyUnavailable { get; set; }

    public SettingsWindow(
        IPetSession session,
        ISaveStore saveStore,
        IAutostartService autostart,
        SpriteAppearanceCatalog appearance)
    {
        _session = session;
        _saveStore = saveStore;
        _autostart = autostart;
        _appearance = appearance;
        InitializeComponent();
        DisplayNameBox.MaxLength = SimConstants.MaxDisplayNameLength;
        CoatBox.ItemsSource = appearance.Coats;
        CoatBox.DisplayMemberPath = nameof(CoatStyle.Label);
        PetScaleSlider.Minimum = PetPreferences.MinimumPetScalePercent;
        PetScaleSlider.Maximum = PetPreferences.MaximumPetScalePercent;
        QuietStartBox.ItemsSource = HourLabels;
        QuietEndBox.ItemsSource = HourLabels;
        UtilityWindowChrome.AttachHideOnClose(this, Reload);
    }

    public void ShowSettings() => UtilityWindowChrome.ShowOrReload(this, Reload);

    private void Reload()
    {
        var save = _session.CaptureSave();
        DisplayNameBox.Text = save.DisplayName;
        var settings = PetPreferences.Normalize(save.Settings);
        CoatBox.SelectedItem = _appearance.Resolve(settings.CoatId);
        HotkeyChordBox.Text = settings.VisibilityHotkey;
        HotkeyStatus.Visibility = HotkeyUnavailable && settings.ToggleVisibilityHotkeyEnabled
            ? Visibility.Visible : Visibility.Collapsed;
        ReduceMotionBox.IsChecked = settings.ReduceMotion;
        ShowReactionGlyphsBox.IsChecked = settings.ShowReactionGlyphs;
        ShowAccessoriesBox.IsChecked = settings.ShowAccessories;
        PetScaleSlider.Value = settings.PetScalePercent;
        NightTintSlider.Value = settings.NightTintPercent;
        SoundVolumeSlider.Value = settings.SoundVolumePercent;
        SoundEnabledBox.IsChecked = settings.SoundEnabled;
        AutoDndBox.IsChecked = settings.AutoDndOnFullscreen;
        HotkeyBox.IsChecked = settings.ToggleVisibilityHotkeyEnabled;
        AutostartBox.IsChecked = settings.Autostart;
        AccumulateInDndBox.IsChecked = settings.AccumulateActivityInDnd;
        SecretsEnabledBox.IsChecked = settings.SecretsEnabled;
        ShowDiscoveryToastsBox.IsChecked = settings.ShowDiscoveryToasts;
        ShowSecretHintsBox.IsChecked = settings.ShowSecretHints;
        QuietHoursBox.IsChecked = settings.QuietHoursEnabled;
        QuietStartBox.SelectedIndex = QuietHours.ClampHour(settings.QuietHoursStartHour);
        QuietEndBox.SelectedIndex = QuietHours.ClampHour(settings.QuietHoursEndHour);
        QuietOpacitySlider.Value = QuietHours.ClampOpacity(settings.QuietOpacity);
        RefreshQuietOpacityLabel();
    }

    private async void OnSaveClick(object sender, RoutedEventArgs e)
    {
        var current = PetPreferences.Normalize(_session.CaptureSave().Settings);
        var hotkeyEnabled = HotkeyBox.IsChecked == true;
        var validChord = PetHotkey.TryParse(HotkeyChordBox.Text, out var chord);
        if (hotkeyEnabled && !validChord)
        {
            MessageBox.Show(this, "Use a shortcut such as Ctrl+Shift+P or Ctrl+Alt+K.", "DeskPet",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            HotkeyChordBox.Focus();
            return;
        }
        var next = PetPreferences.Normalize(current with
        {
            SoundEnabled = SoundEnabledBox.IsChecked == true,
            AutoDndOnFullscreen = AutoDndBox.IsChecked == true,
            ToggleVisibilityHotkeyEnabled = HotkeyBox.IsChecked == true,
            Autostart = AutostartBox.IsChecked == true,
            AccumulateActivityInDnd = AccumulateInDndBox.IsChecked == true,
            SecretsEnabled = SecretsEnabledBox.IsChecked == true,
            ShowDiscoveryToasts = ShowDiscoveryToastsBox.IsChecked == true,
            ShowSecretHints = ShowSecretHintsBox.IsChecked == true,
            QuietHoursEnabled = QuietHoursBox.IsChecked == true,
            QuietHoursStartHour = QuietHours.ClampHour(QuietStartBox.SelectedIndex),
            QuietHoursEndHour = QuietHours.ClampHour(QuietEndBox.SelectedIndex),
            QuietOpacity = QuietHours.ClampOpacity(QuietOpacitySlider.Value),
            CoatId = (CoatBox.SelectedItem as CoatStyle)?.Id ?? _appearance.Resolve(current.CoatId).Id,
            VisibilityHotkey = validChord ? chord.Label : current.VisibilityHotkey,
            ReduceMotion = ReduceMotionBox.IsChecked == true,
            ShowReactionGlyphs = ShowReactionGlyphsBox.IsChecked == true,
            ShowAccessories = ShowAccessoriesBox.IsChecked == true,
            PetScalePercent = (int)PetScaleSlider.Value,
            NightTintPercent = (int)NightTintSlider.Value,
            SoundVolumePercent = (int)SoundVolumeSlider.Value
        });

        var changedHotkey = next.ToggleVisibilityHotkeyEnabled != current.ToggleVisibilityHotkeyEnabled ||
                            next.VisibilityHotkey != current.VisibilityHotkey;
        var changedAutostart = next.Autostart != current.Autostart;
        var oldAutostart = current.Autostart;
        try
        {
            if (changedAutostart)
            {
                oldAutostart = _autostart.IsEnabled();
                _autostart.SetEnabled(next.Autostart);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Could not update Windows startup:\n{ex.Message}", "DeskPet",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (changedHotkey && TryApplyHotkey?.Invoke(next) == false)
        {
            var rollbackWarning = "";
            if (changedAutostart)
            {
                try { _autostart.SetEnabled(oldAutostart); }
                catch (Exception ex) { rollbackWarning = $"\nCould not restore Windows startup: {ex.Message}"; }
            }
            MessageBox.Show(this, "Windows could not register that shortcut. Choose another combination." + rollbackWarning,
                "DeskPet", MessageBoxButton.OK, MessageBoxImage.Warning);
            HotkeyChordBox.Focus();
            return;
        }

        if (changedHotkey) HotkeyUnavailable = false;

        _session.SetDisplayName(DisplayNameBox.Text);
        _session.UpdateSettings(next);
        Applied?.Invoke(next);

        SaveButton.IsEnabled = false;
        try
        {
            await _saveStore.SaveAsync(_session.CaptureSave());
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Settings applied, but save failed:\n{ex.Message}",
                "DeskPet",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        finally { SaveButton.IsEnabled = true; }

        Hide();
    }

    private void OnQuietOpacityChanged(object sender, RoutedPropertyChangedEventArgs<double> e) =>
        RefreshQuietOpacityLabel();

    private void RefreshQuietOpacityLabel()
    {
        if (QuietOpacityLabel is null) return;
        QuietOpacityLabel.Text = $"{(int)Math.Round(QuietOpacitySlider.Value * 100)}%";
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Hide();
}
