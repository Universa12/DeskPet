using System.Windows;
using DeskPet.App.Windows;
using DeskPet.Core.Abstractions;
using DeskPet.Core.Persistence;

namespace DeskPet.App.Album;

public partial class AlbumWindow : Window
{
    private readonly IPetSession _session;
    private readonly IContentCatalog _catalog;

    public AlbumWindow(IPetSession session, IContentCatalog catalog)
    {
        _session = session;
        _catalog = catalog;
        InitializeComponent();
        UtilityWindowChrome.AttachHideOnClose(this, Reload);
    }

    public void ShowAlbum() => UtilityWindowChrome.ShowOrReload(this, Reload);

    private void Reload()
    {
        var save = _session.CaptureSave();
        var progress = save.Progress;
        var stats = progress.Activity;

        StatsDayLabel.Text = string.IsNullOrEmpty(stats.DayLocal) ? "Today" : $"Today ({stats.DayLocal})";
        StatsDayBody.Text = FormatCounts(stats.DayClicks, stats.DayKeys, stats.DayWords);
        StatsMonthLabel.Text = string.IsNullOrEmpty(stats.MonthLocal) ? "This month" : $"This month ({stats.MonthLocal})";
        StatsMonthBody.Text = FormatCounts(stats.MonthClicks, stats.MonthKeys, stats.MonthWords);
        StatsLifetimeBody.Text = FormatCounts(stats.LifetimeClicks, stats.LifetimeKeys, stats.LifetimeWords);

        var secrets = MapSecretDiscoveries(
            progress.SecretDiscoveries,
            progress.SecretEntryCounts,
            id => _catalog.TryGetSecret(id, out var s) ? s.DisplayName : id);

        var lore = MapDiscoveries(
            progress.LoreDiscoveries,
            id => _catalog.TryGetLore(id, out var e) ? (e.Title, e.Body) : (id, string.Empty));

        var dreams = MapDiscoveries(
            progress.DreamDiscoveries,
            id => _catalog.TryGetDream(id, out var e) ? (e.Title, e.Body) : (id, string.Empty));

        if (save.Settings.SecretsEnabled && save.Settings.ShowSecretHints)
        {
            var unlocked = progress.DiscoveredSecretIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var clues = _catalog.Secrets.Where(x => !unlocked.Contains(x.Id))
                .Select(x => x.Conditions.RequiresAfterSleep == true ? "Some secrets wake up after the computer sleeps."
                    : x.Conditions.RepeatCount > 1 ? "A ritual sometimes needs more than one visit."
                    : x.Conditions.Phases is { Length: > 0 } ? "Try coming back at a different time of day."
                    : x.Conditions.MinTrust > 0 ? "Spend time caring for your cat before trying again."
                    : "Think of the things a cat might want, then try a short word.")
                .Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray();
            SecretHint.Text = clues.Length == 0 ? "You found every secret." : "Hint: " +
                clues[DateOnly.FromDateTime(DateTime.Today).DayNumber % clues.Length];
            SecretHint.Visibility = Visibility.Visible;
        }
        else
        {
            SecretHint.Visibility = Visibility.Collapsed;
        }

        SecretsList.ItemsSource = secrets;
        LoreList.ItemsSource = lore;
        DreamsList.ItemsSource = dreams;
        SecretsEmpty.Visibility = secrets.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        LoreEmpty.Visibility = lore.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        DreamsEmpty.Visibility = dreams.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string FormatCounts(long clicks, long keys, long words) =>
        $"clicks {clicks:N0}  ·  keys {keys:N0}  ·  words {words:N0}";

    private static List<AlbumEntryVm> MapSecretDiscoveries(
        IEnumerable<DiscoveryEntry> discoveries,
        IReadOnlyDictionary<string, int> entryCounts,
        Func<string, string> resolveTitle) =>
        discoveries
            .OrderByDescending(d => d.DiscoveredAtUtc)
            .ThenBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
            .Select(d =>
            {
                entryCounts.TryGetValue(d.Id, out var count);
                return new AlbumEntryVm(
                    resolveTitle(d.Id),
                    string.Empty,
                    FormatDate(d.DiscoveredAtUtc),
                    count);
            })
            .ToList();

    private static List<AlbumEntryVm> MapDiscoveries(
        IEnumerable<DiscoveryEntry> discoveries,
        Func<string, (string Title, string Body)> resolve) =>
        discoveries
            .OrderByDescending(d => d.DiscoveredAtUtc)
            .ThenBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
            .Select(d =>
            {
                var (title, body) = resolve(d.Id);
                return new AlbumEntryVm(title, body, FormatDate(d.DiscoveredAtUtc));
            })
            .ToList();

    private static string FormatDate(DateTimeOffset utc) =>
        utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

    private sealed record AlbumEntryVm(string Title, string Body, string DateLabel, int EntryCount = 0)
    {
        public string CountLabel => $"typed ×{EntryCount:N0}";
    }
}
