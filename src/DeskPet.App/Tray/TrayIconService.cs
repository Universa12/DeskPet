using System.Drawing;
using System.Windows.Forms;
using DeskPet.Core.Abstractions;
#if DEBUG
using DeskPet.Core.Behavior;
#endif
using DeskPet.Core.Economy;
using DeskPet.Core.Model;
using WpfApp = System.Windows.Application;

namespace DeskPet.App.Tray;

public sealed class TrayIconService : IDisposable
{
    private const string ProductName = "DeskPet";
    private const string ShowLabel = "Show";
    private const string HideLabel = "Hide";
    private const string ExitLabel = "Exit";
    private const string DndLabel = "Do not disturb";
    private const string AlbumLabel = "Album";
    private const string CornerLabel = "Corner";
    private const string SettingsLabel = "Settings";
#if DEBUG
    private const string TestAnimationsLabel = "Test animations";

    private static readonly HashSet<string> SequenceCoveredBehaviors =
        new(StringComparer.OrdinalIgnoreCase)
        {
            BehaviorIds.StartRepose,
            BehaviorIds.Repose,
            BehaviorIds.Sleep,
            BehaviorIds.WakeUp
        };

    private readonly IContentCatalog _content;
#endif

    private readonly IPetSession _session;
    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _dndItem;
    private Action? _show;
    private Action? _hide;
    private Action? _exit;
    private Action? _album;
    private Action? _corner;
    private Action? _settings;
    private Action? _walk;

    public TrayIconService(IPetSession session, IContentCatalog content)
    {
        _session = session;
#if DEBUG
        _content = content;
#endif
        _statusItem = new ToolStripMenuItem("…") { Enabled = false };
        _dndItem = new ToolStripMenuItem(DndLabel) { CheckOnClick = true };
        _dndItem.Click += (_, _) => _session.SetDoNotDisturb(_dndItem.Checked);

        var menu = new ContextMenuStrip();
        menu.Items.Add(_statusItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(ShowLabel, null, (_, _) => _show?.Invoke());
        menu.Items.Add(HideLabel, null, (_, _) => _hide?.Invoke());
        menu.Items.Add(_dndItem);
        menu.Items.Add(AlbumLabel, null, (_, _) => _album?.Invoke());
        menu.Items.Add(CornerLabel, null, (_, _) => _corner?.Invoke());
        menu.Items.Add(SettingsLabel, null, (_, _) => _settings?.Invoke());
        menu.Items.Add("Take a walk", null, (_, _) => RunOnUi(() => _walk?.Invoke()));
#if DEBUG
        menu.Items.Add(BuildAnimationTestMenu());
#endif
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(ExitLabel, null, (_, _) => _exit?.Invoke());

        _notifyIcon = new NotifyIcon
        {
            Text = ProductName,
            Icon = SystemIcons.Application,
            Visible = true,
            ContextMenuStrip = menu
        };
        _notifyIcon.DoubleClick += (_, _) => _show?.Invoke();

        _session.SnapshotChanged += OnSnapshot;
        OnSnapshot(_session.Snapshot);
    }

    public void Bind(
        Action show,
        Action hide,
        Action exit,
        Action? album = null,
        Action? corner = null,
        Action? settings = null,
        Action? walk = null)
    {
        _show = show;
        _hide = hide;
        _exit = exit;
        _album = album;
        _corner = corner;
        _settings = settings;
        _walk = walk;
    }

#if DEBUG
    private ToolStripMenuItem BuildAnimationTestMenu()
    {
        var root = new ToolStripMenuItem(TestAnimationsLabel);
        root.DropDownItems.Add(
            "start.repose → repose",
            null,
            (_, _) => PreviewSequence(BehaviorIds.StartRepose, BehaviorIds.Repose));
        root.DropDownItems.Add(
            "sleep → wake.up",
            null,
            (_, _) => PreviewSequence(BehaviorIds.Sleep, BehaviorIds.WakeUp));
        root.DropDownItems.Add(new ToolStripSeparator());

        foreach (var behaviorId in _content.AllBehaviorIds
                     .Where(id => !SequenceCoveredBehaviors.Contains(id))
                     .OrderBy(id => id, StringComparer.OrdinalIgnoreCase))
        {
            var id = behaviorId;
            var label = id;
            if (_content.TryGetBehavior(id, out var def) &&
                !string.Equals(def.ClipId, id, StringComparison.OrdinalIgnoreCase))
                label = $"{id}  ({def.ClipId})";

            root.DropDownItems.Add(label, null, (_, _) => Preview(id));
        }

        return root;
    }

    private void Preview(string behaviorId)
    {
        RunOnUi(() =>
        {
            _show?.Invoke();
            _session.PreviewAnimation(behaviorId);
        });
    }

    private void PreviewSequence(params string[] behaviorIds)
    {
        RunOnUi(() =>
        {
            _show?.Invoke();
            _session.PreviewAnimationSequence(behaviorIds);
        });
    }

#endif

    private void OnSnapshot(PetSnapshot snapshot)
    {
        RunOnUi(() =>
        {
            var coins = snapshot.Resources.TryGetValue(ResourceIds.Coins, out var c) ? c : 0;
            _statusItem.Text =
                $"{snapshot.DisplayName}: mood {Pct(snapshot.Needs.Mood)} · hunger {Pct(snapshot.Needs.Hunger)} · thirst {Pct(snapshot.Needs.Thirst)} · {coins}c";
            _dndItem.Checked = snapshot.DoNotDisturb;
            _notifyIcon.Text = $"{ProductName} - {snapshot.DisplayName}";
        });
    }

    private static void RunOnUi(Action action)
    {
        if (WpfApp.Current?.Dispatcher is { } d)
        {
            if (d.CheckAccess())
                action();
            else
                d.BeginInvoke(action);
        }
        else
            action();
    }

    private static string Pct(float v) => $"{(int)(v * 100)}%";

    public void Dispose()
    {
        _session.SnapshotChanged -= OnSnapshot;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
