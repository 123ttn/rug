using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Rug;

internal sealed class SettingsForm : Form
{
    private readonly TrayContext _tray;
    private readonly FlowLayoutPanel _root;
    private readonly AppSettings _settings;
    private readonly FlowLayoutPanel _rugTiles = new()
    {
        AutoSize = true, WrapContents = true, Width = 600,
        MinimumSize = new Size(600, 0), MaximumSize = new Size(600, 0),
    };
    private readonly FlowLayoutPanel _floorTiles = new()
    {
        AutoSize = true, WrapContents = true, Width = 600,
        MinimumSize = new Size(600, 0), MaximumSize = new Size(600, 0),
    };
    private readonly DragSlider _size = new() { Minimum = 25, Maximum = 75, TickFrequency = 5, Width = 400 };
    private readonly DragSlider _flexibility = new() { Minimum = 0, Maximum = 100, TickFrequency = 10, Width = 360 };
    private readonly Label _flexibilityValue = new() { AutoSize = true };
    private readonly Button _rugToggle = new() { AutoSize = true };
    private readonly Button _floorToggle = new() { AutoSize = true };
    private readonly List<(Button Button, string Path)> _rugTileList = new();
    private readonly List<(Button Button, string Path)> _floorTileList = new();
    private bool _rugExpanded;
    private bool _floorExpanded;
    private bool _dirty = true;
    private int _rebuildVersion;
    private bool _rebuildRunning;
    private const int CollapsedTiles = 5;
    private readonly Button _restoreFloor = new() { Text = Loc.RestoreWallpaperButton, AutoSize = true };
    private readonly Button _putBack = new() { Text = Loc.PutBackButton, AutoSize = true };
    private readonly CheckBox _startAtSignIn = new() { Text = Loc.StartAtSignInLabel, AutoSize = true };
    private readonly CheckBox _tintEnabled = new() { Text = Loc.TintEnableLabel, AutoSize = true };
    private readonly CheckBox _tintAuto = new() { Text = Loc.TintAutoLabel, AutoSize = true };
    private readonly DragSlider _tintStrength = new() { Minimum = 0, Maximum = 100, TickFrequency = 10, Width = 360 };
    private readonly Label _tintStrengthValue = new() { AutoSize = true };
    private readonly Panel _tintSwatch = new() { Size = new Size(26, 26), BorderStyle = BorderStyle.FixedSingle };
    private readonly Label _tintStatus = new() { AutoSize = true, MaximumSize = new Size(430, 0) };
    private readonly CheckBox _language = new() { AutoSize = true };
    private readonly Label _iconStatus = new() { AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(600, 0) };
    private int _rugTotal;
    private int _floorTotal;
    private bool _startupChanging;

    private readonly Dictionary<string, Image> _thumbs = new();

    public SettingsForm(TrayContext tray, AppSettings settings)
    {
        _tray = tray;
        _settings = settings;

        Text = Loc.AppTitle;
        Font = new Font("Microsoft YaHei UI", 9F);
        try { Icon = Assets.AppIcon(0); }
        catch (Exception) { }
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        ShowInTaskbar = true;

        var root = _root = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            // AutoSize ignores Width; MinimumSize is what actually keeps the content column wide enough.
            MinimumSize = new Size(640, 0),
            Padding = new Padding(18),
            Width = 640,
        };

        root.Controls.Add(Note(Loc.SettingsNote));

        root.Controls.Add(Header(Loc.HeaderLanguage));
        _language.Text = Loc.LanguageSwitch;
        _language.Checked = Loc.English;
        _language.Click += (_, _) => _tray.SetLanguage(_language.Checked);
        root.Controls.Add(_language);

        root.Controls.Add(Header(Loc.HeaderRug));
        root.Controls.Add(_rugTiles);
        var rugActions = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        rugActions.Controls.Add(MakeButton(Loc.OwnRugButton, (_, _) => { _rugExpanded = true; _tray.OwnRugImage(); }));
        rugActions.Controls.Add(MakeButton(Loc.OpenPicturesButton, (_, _) => _tray.OpenPicturesFolder()));
        _rugToggle.Click += (_, _) => { _rugExpanded = !_rugExpanded; Rebuild(); };
        rugActions.Controls.Add(_rugToggle);
        root.Controls.Add(rugActions);

        root.Controls.Add(Header(Loc.HeaderSize));
        _size.MouseUp += (_, _) => _tray.ResizeTo(_size.Value / 100f);
        _size.KeyUp += (_, _) => _tray.ResizeTo(_size.Value / 100f);
        root.Controls.Add(_size);

        root.Controls.Add(Header(Loc.HeaderPhysics));
        var flexRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        _flexibilityValue.Margin = new Padding(0, 8, 8, 0);
        _flexibility.ValueChanged += (_, _) => UpdateFlexibilityText();
        _flexibility.MouseUp += (_, _) => ApplyFlexibility();
        _flexibility.KeyUp += (_, _) => ApplyFlexibility();
        flexRow.Controls.Add(_flexibilityValue);
        flexRow.Controls.Add(_flexibility);
        root.Controls.Add(flexRow);
        root.Controls.Add(Note(Loc.FlexibilityNote));

        root.Controls.Add(Header(Loc.HeaderTone));
        _tintEnabled.Click += (_, _) => { _tray.SetTintEnabled(_tintEnabled.Checked); UpdateTintControls(); };
        root.Controls.Add(_tintEnabled);

        var strengthRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        _tintStrengthValue.Margin = new Padding(0, 8, 8, 0);
        _tintStrength.ValueChanged += (_, _) => UpdateStrengthText();
        _tintStrength.MouseUp += (_, _) => ApplyTintStrength();
        _tintStrength.KeyUp += (_, _) => ApplyTintStrength();
        strengthRow.Controls.Add(_tintStrengthValue);
        strengthRow.Controls.Add(_tintStrength);
        root.Controls.Add(strengthRow);

        _tintAuto.Click += (_, _) => { _tray.SetTintAuto(_tintAuto.Checked); UpdateTintControls(); };
        root.Controls.Add(_tintAuto);

        var toneRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        _tintSwatch.Margin = new Padding(0, 6, 8, 0);
        _tintStatus.Margin = new Padding(0, 9, 8, 0);
        toneRow.Controls.Add(_tintSwatch);
        toneRow.Controls.Add(_tintStatus);
        toneRow.Controls.Add(MakeButton(Loc.RematchButton, (_, _) => _tray.RematchTone()));
        root.Controls.Add(toneRow);

        root.Controls.Add(Header(Loc.HeaderFloor));
        root.Controls.Add(_floorTiles);
        var floorActions = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        floorActions.Controls.Add(MakeButton(Loc.OwnFloorButton, (_, _) => { _floorExpanded = true; _tray.OwnFloorImage(); }));
        _restoreFloor.Click += (_, _) => { _tray.RestoreFloor(); _restoreFloor.Enabled = Wallpaper.CanRestore(_settings); };
        floorActions.Controls.Add(_restoreFloor);
        _floorToggle.Click += (_, _) => { _floorExpanded = !_floorExpanded; Rebuild(); };
        floorActions.Controls.Add(_floorToggle);
        root.Controls.Add(floorActions);

        root.Controls.Add(Header(Loc.HeaderIcons));
        var iconRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        var sweep = MakeButton(Loc.SweepButton, (_, _) => { Overlay.PileIcons(); });
        _putBack.Click += (_, _) => { Overlay.RestoreIcons(); };
        iconRow.Controls.Add(sweep);
        iconRow.Controls.Add(_putBack);
        iconRow.Controls.Add(MakeButton(Loc.CoverButton, (_, _) => Overlay.CoverIcons()));
        root.Controls.Add(iconRow);
        _iconStatus.Margin = new Padding(0, 4, 0, 4);
        root.Controls.Add(_iconStatus);
        root.Controls.Add(Note(Loc.AutoArrangeNote));

        root.Controls.Add(Header(Loc.HeaderStartup));
        // Click, not CheckedChanged: Rebuild sets Checked from the registry, and only the user's click may write it.
        _startAtSignIn.Click += async (_, _) => await ChangeStartup(_startAtSignIn.Checked);
        root.Controls.Add(_startAtSignIn);
        root.Controls.Add(Note(Loc.StartupNote));

        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        actions.Controls.Add(MakeButton(Loc.DropAgainButton, (_, _) => Overlay.Redrop()));
        actions.Controls.Add(MakeButton(Loc.CenterButton, (_, _) => Overlay.Center()));
        actions.Controls.Add(MakeButton(Loc.MenuDiagnostics, (_, _) => _tray.ShowDiagnostics()));
        actions.Controls.Add(MakeButton(Loc.QuitButton, (_, _) => _tray.Quit()));
        root.Controls.Add(actions);

        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        scroll.Controls.Add(root);
        Controls.Add(scroll);
        FitHeight();

        FormClosing += (_, e) =>
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
        };
        VisibleChanged += (_, _) =>
        {
            if (!Visible) return;
            if (_dirty) Rebuild();
            else
            {
                RefreshSelection();
                UpdateTintControls();
            }
        };

        _tray.TintStateChanged += OnTintStateChanged;
        Overlay.IconPileChanged += OnIconPileChanged;
        Overlay.IconPileMessage += OnIconPileMessage;
    }

    public void Rebuild()
    {
        if (IsDisposed) return;
        int version = ++_rebuildVersion;
        if (_rebuildRunning) return;
        _rebuildRunning = true;

        if (_rugTiles.Controls.Count == 0) _rugTiles.Controls.Add(Note(Loc.LoadingPictures));
        if (_floorTiles.Controls.Count == 0) _floorTiles.Controls.Add(Note(Loc.LoadingPictures));

        // Extract pictures and decode thumbnails off the UI thread, so the window appears at once.
        Task.Run(() =>
        {
            try
            {
                List<string> rugs = Assets.AllRugs();
                List<string> floors = Assets.Floors();
                var thumbs = new Dictionary<string, Image>();
                foreach (string path in rugs.Concat(floors).Distinct())
                {
                    Bitmap bitmap = Assets.Thumbnail(path, out bool fresh);
                    if (fresh) Assets.StoreThumbnail(path, bitmap);
                    thumbs[path] = bitmap;
                }
                try
                {
                    BeginInvoke(new Action(() => ApplyLoaded(version, rugs, floors, thumbs)));
                }
                catch (InvalidOperationException)
                {
                    foreach (var image in thumbs.Values) image.Dispose();
                }
            }
            catch (Exception e)
            {
                Diagnostics.Write("settings load failed: " + e);
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        _rebuildRunning = false;
                        if (IsDisposed) return;
                        _rugTiles.Controls.Add(Note(Loc.LoadPicturesFailed));
                        _floorTiles.Controls.Add(Note(Loc.LoadPicturesFailed));
                    }));
                }
                catch (InvalidOperationException)
                {
                }
            }
        });
    }

    private void ApplyLoaded(int version, List<string> rugs, List<string> floors, Dictionary<string, Image> thumbs)
    {
        _rebuildRunning = false;
        if (IsDisposed || version != _rebuildVersion)
        {
            foreach (var image in thumbs.Values) image.Dispose();
            if (!IsDisposed) Rebuild();
            return;
        }

        foreach (var entry in thumbs)
        {
            if (_thumbs.ContainsKey(entry.Key)) entry.Value.Dispose();
            else _thumbs[entry.Key] = entry.Value;
        }
        BuildTiles(rugs, floors);
        _dirty = false;
        FitHeight();
    }

    private void BuildTiles(List<string> rugs, List<string> floors)
    {
        DisposeTiles(_rugTiles);
        DisposeTiles(_floorTiles);
        _rugTileList.Clear();
        _floorTileList.Clear();

        string? selected = _settings.RugPath ?? rugs.FirstOrDefault();
        int selectedIndex = selected == null ? -1 : rugs.FindIndex(p => Assets.SameImage(p, selected));
        if (selectedIndex < 0) selected = rugs.FirstOrDefault();
        // Keep the selected rug visible even when the list is collapsed.
        if (!_rugExpanded && selectedIndex >= CollapsedTiles)
            _rugExpanded = true;

        foreach (string path in (_rugExpanded ? rugs : rugs.Take(CollapsedTiles).ToList()))
        {
            string p = path;
            var tile = Tile(p, Assets.DisplayName(path), Assets.SameImage(p, selected), () => _tray.PickRug(p));
            _rugTiles.Controls.Add(tile);
            _rugTileList.Add((tile, p));
        }

        foreach (string path in (_floorExpanded ? floors : floors.Take(CollapsedTiles).ToList()))
        {
            string p = path;
            var tile = Tile(p, Assets.DisplayName(path), false, () => _tray.PickFloor(p));
            _floorTiles.Controls.Add(tile);
            _floorTileList.Add((tile, p));
        }
        if (_floorTiles.Controls.Count == 0)
            _floorTiles.Controls.Add(Note(Loc.NoFloorImages));

        _rugTotal = rugs.Count;
        _floorTotal = floors.Count;
        UpdateToggleButtons();

        _size.Value = Math.Clamp((int)Math.Round(Overlay.CurrentScale * 100), _size.Minimum, _size.Maximum);
        _flexibility.Value = Math.Clamp(_settings.Flexibility, _flexibility.Minimum, _flexibility.Maximum);
        _flexibility.Enabled = !Overlay.Started || _tray.FlexibilityAvailable;
        UpdateFlexibilityText();
        _restoreFloor.Enabled = Wallpaper.CanRestore(_settings);
        _putBack.Enabled = IconPile.HasHome;
        if (!_startupChanging)
        {
            _startAtSignIn.Checked = Autostart.IsOn();
            _startAtSignIn.Enabled = Autostart.Available;
        }

        _tintStrength.Value = Math.Clamp(_settings.TintStrength, _tintStrength.Minimum, _tintStrength.Maximum);
        UpdateStrengthText();
        UpdateTintControls();
    }

    private string? SelectedRugPath()
    {
        if (_settings.RugPath != null) return _settings.RugPath;
        return _rugTileList.Count > 0 ? _rugTileList[0].Path : Assets.ResolveRugPath(null);
    }

    /// <summary>Called by the tray after a rug is picked: only the selection borders change, nothing is rebuilt.</summary>
    public void RefreshSelection()
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(RefreshSelection));
            return;
        }

        string? selected = SelectedRugPath();
        bool shown = selected != null && _rugTileList.Any(t => Assets.SameImage(t.Path, selected));
        if (!shown)
        {
            // The selected rug is outside the collapsed list (or the list changed); rebuild once so it is visible.
            _dirty = true;
            Rebuild();
            return;
        }
        UpdateRugSelection();
        _restoreFloor.Enabled = Wallpaper.CanRestore(_settings);
    }

    /// <summary>Called by the tray after a floor is applied or restored: update the button, do not rebuild.</summary>
    public void RefreshFloorState()
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(RefreshFloorState));
            return;
        }
        _restoreFloor.Enabled = Wallpaper.CanRestore(_settings);
    }

    private void UpdateRugSelection()
    {
        string? selected = SelectedRugPath();
        foreach (var entry in _rugTileList)
        {
            bool sel = Assets.SameImage(entry.Path, selected);
            entry.Button.FlatAppearance.BorderSize = sel ? 3 : 1;
            entry.Button.FlatAppearance.BorderColor = sel ? Color.FromArgb(0, 122, 255) : Color.Silver;
        }
    }

    private void UpdateToggleButtons()
    {
        _rugToggle.Visible = _rugTotal > CollapsedTiles;
        _rugToggle.Text = _rugExpanded ? Loc.Collapse : string.Format(Loc.ExpandAll, _rugTotal);
        _floorToggle.Visible = _floorTotal > CollapsedTiles;
        _floorToggle.Text = _floorExpanded ? Loc.Collapse : string.Format(Loc.ExpandAll, _floorTotal);
    }

    /// <summary>Adds one uploaded picture to the visible list without rebuilding or reloading the page.</summary>
    /// <summary>Removes one deleted picture's card without rebuilding or reloading the page.</summary>
    public void RemoveImageTile(string path)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => RemoveImageTile(path)));
            return;
        }

        bool floor = Assets.IsUserFloor(path);
        var list = floor ? _floorTileList : _rugTileList;
        int index = list.FindIndex(t => Assets.SameImage(t.Path, path));
        if (index < 0) return;

        var (button, _) = list[index];
        list.RemoveAt(index);
        button.Parent?.Controls.Remove(button);
        var menu = button.ContextMenuStrip;
        button.ContextMenuStrip = null;
        Image? image = _thumbs.TryGetValue(path, out Image? cached) ? cached : null;
        _thumbs.Remove(path);

        // Disposing the button from its own context-menu click would be unsafe; let that click finish first.
        Action dispose = () =>
        {
            menu?.Dispose();
            button.Dispose();
            image?.Dispose();
        };
        if (IsHandleCreated) BeginInvoke(dispose);
        else dispose();

        if (floor) _floorTotal = Math.Max(0, _floorTotal - 1);
        else _rugTotal = Math.Max(0, _rugTotal - 1);

        UpdateToggleButtons();
        if (!floor) UpdateRugSelection();
        _restoreFloor.Enabled = Wallpaper.CanRestore(_settings);
        FitHeight();
    }

    public void AddImageTile(string path, bool floor)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => AddImageTile(path, floor)));
            return;
        }

        var list = floor ? _floorTileList : _rugTileList;
        if (list.Any(t => Assets.SameImage(t.Path, path))) return;

        if (!_thumbs.ContainsKey(path))
        {
            Bitmap bitmap = Assets.Thumbnail(path, out bool fresh);
            if (fresh) Assets.StoreThumbnail(path, bitmap);
            _thumbs[path] = bitmap;
        }

        if (floor)
        {
            _floorExpanded = true;
            _floorTotal++;
        }
        else
        {
            _rugExpanded = true;
            _rugTotal++;
        }

        var tile = Tile(path, Assets.DisplayName(path), !floor, () =>
        {
            if (floor) _tray.PickFloor(path);
            else _tray.PickRug(path);
        });

        if (floor)
        {
            _floorTiles.Controls.Add(tile);
            _floorTileList.Add((tile, path));
        }
        else
        {
            _rugTiles.Controls.Add(tile);
            _rugTileList.Add((tile, path));
            UpdateRugSelection();
        }

        _restoreFloor.Enabled = Wallpaper.CanRestore(_settings);
        UpdateToggleButtons();
        FitHeight();
    }

    private void OnIconPileMessage(string message)
    {
        if (IsDisposed || Disposing) return;
        try
        {
            if (IsHandleCreated)
                BeginInvoke(new Action(() => { if (!IsDisposed) _iconStatus.Text = message; }));
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void UpdateTintControls()
    {
        _tintEnabled.Checked = _settings.TintEnabled;
        _tintAuto.Checked = _settings.TintAuto;
        _tintAuto.Enabled = _settings.TintEnabled;
        _tintStrength.Enabled = _settings.TintEnabled;
        UpdateTintState();
    }

    // The box shows what the registry holds after the write, not what was asked, so a change that Windows or
    // security software refused is visible.
    private async Task ChangeStartup(bool on)
    {
        _startupChanging = true;
        _startAtSignIn.Enabled = false;
        string? error = await Task.Run(() => Autostart.TrySet(on));
        _startupChanging = false;
        if (IsDisposed) return;
        _startAtSignIn.Checked = Autostart.IsOn();
        _startAtSignIn.Enabled = true;
        if (error != null)
            _tray.Warn(Loc.StartupChangeFailed + error);
        else if (_startAtSignIn.Checked != on)
            _tray.Warn(Loc.StartupNotKept);
    }

    private void ApplyTintStrength()
    {
        _tray.SetTintStrength(_tintStrength.Value);
        UpdateStrengthText();
    }

    private void ApplyFlexibility()
    {
        _tray.SetFlexibility(_flexibility.Value);
        UpdateFlexibilityText();
    }

    private void UpdateFlexibilityText() =>
        _flexibilityValue.Text = $"{Loc.FlexibilityLabel} {_flexibility.Value}%";

    private void OnIconPileChanged()
    {
        if (IsDisposed || Disposing) return;
        try
        {
            if (IsHandleCreated) BeginInvoke(new Action(() => _putBack.Enabled = IconPile.HasHome));
        }
        catch (InvalidOperationException)
        {
            // The window is going away.
        }
    }

    private void UpdateStrengthText() =>
        _tintStrengthValue.Text = $"{Loc.TintStrengthLabel} {_tintStrength.Value}%";

    private void UpdateTintState()
    {
        if (IsDisposed) return;
        _tintSwatch.BackColor = _tray.TintColor;
        _tintStatus.Text = _tray.TintStatus;
    }

    private void OnTintStateChanged()
    {
        if (IsDisposed || Disposing) return;
        try
        {
            if (IsHandleCreated) BeginInvoke(new Action(UpdateTintState));
            else UpdateTintState();
        }
        catch (InvalidOperationException)
        {
            // The window is going away.
        }
    }

    private void FitHeight()
    {
        int screen = Screen.PrimaryScreen?.WorkingArea.Height ?? 900;
        // The root has a fixed width; AutoSize alone can report a narrower preferred width and clip the tiles.
        int width = Math.Max(_root.PreferredSize.Width, _root.Width) + 40;
        ClientSize = new Size(width, Math.Min(_root.PreferredSize.Height + 20, screen - 80));
    }

    private Button Tile(string imagePath, string name, bool selected, Action onClick)
    {
        var tile = new Button
        {
            Text = name,
            Image = Thumbnail(imagePath),
            ImageAlign = ContentAlignment.TopCenter,
            TextAlign = ContentAlignment.BottomCenter,
            TextImageRelation = TextImageRelation.ImageAboveText,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(112, 100),
            Margin = new Padding(4),
        };
        tile.FlatAppearance.BorderSize = selected ? 3 : 1;
        tile.FlatAppearance.BorderColor = selected ? Color.FromArgb(0, 122, 255) : Color.Silver;
        tile.Click += (_, _) => onClick();

        if (Assets.IsUserRug(imagePath) || Assets.IsUserFloor(imagePath))
        {
            string p = imagePath;
            var menu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = false };
            var delete = new ToolStripMenuItem(Loc.DeletePictureMenu);
            delete.Click += (_, _) => _tray.DeletePicture(p);
            menu.Items.Add(delete);
            tile.ContextMenuStrip = menu;
        }
        return tile;
    }

    // Clear() only detaches the old tiles; each one keeps its window handle until it is disposed. A tile's own
    // click rebuilds the panel, so the disposal waits until that click has finished. Thumbnails stay in _thumbs,
    // since a Button does not dispose its Image.
    private void DisposeTiles(Control panel)
    {
        Control[] old = panel.Controls.Cast<Control>().ToArray();
        panel.Controls.Clear();
        if (old.Length == 0) return;
        Action dispose = () =>
        {
            foreach (Control control in old)
            {
                control.ContextMenuStrip?.Dispose();
                control.Dispose();
            }
        };
        if (IsHandleCreated) BeginInvoke(dispose);
        else dispose();
    }

    // Decode one at a time: Assets.Thumbnail uses System.Drawing (GDI+), which is not safe to call from several
    // threads at once and throws a sporadic "generic error" under concurrency. The cache files are written one at
    // a time too.
    private Image Thumbnail(string path)
    {
        if (!_thumbs.TryGetValue(path, out Image? image))
        {
            var bitmap = Assets.Thumbnail(path, out bool fresh);
            if (fresh) Assets.StoreThumbnail(path, bitmap);
            image = bitmap;
            _thumbs[path] = image;
        }
        return image;
    }

    private static Label Header(string text) => new()
    {
        Text = text,
        Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold),
        AutoSize = true,
        Margin = new Padding(0, 14, 0, 4),
    };

    private static Label Note(string text) => new()
    {
        Text = text,
        ForeColor = SystemColors.GrayText,
        AutoSize = true,
        MaximumSize = new Size(600, 0),
        Margin = new Padding(0, 4, 0, 4),
    };

    private static Button MakeButton(string text, EventHandler onClick)
    {
        var button = new Button { Text = text, AutoSize = true, Margin = new Padding(0, 4, 8, 4) };
        button.Click += onClick;
        return button;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tray.TintStateChanged -= OnTintStateChanged;
            Overlay.IconPileChanged -= OnIconPileChanged;
            Overlay.IconPileMessage -= OnIconPileMessage;
            foreach (var image in _thumbs.Values) image.Dispose();
            _thumbs.Clear();
        }
        base.Dispose(disposing);
    }
}
