using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Rug;

internal sealed class TrayContext : ApplicationContext
{
    // How much the sampled desktop tone may drift before the rug picture is re-rendered. A dynamic wallpaper
    // changes slowly, so the hysteresis keeps the CPU cost down and the rug from flickering.
    private const float ToneChangeThreshold = 6f;

    private readonly NotifyIcon _tray;
    private readonly AppSettings _settings;
    private readonly Control _host = new();
    private SettingsForm? _form;
    private readonly System.Threading.Timer _toneTimer;
    private int _toneBusy;
    private volatile string? _appliedTexture;
    private volatile string? _pendingTexture;
    private ToneSample? _sample;
    private string _tintStatus;
    private Color _tintColor = Color.FromArgb(96, 96, 96);

    public event Action? TintStateChanged;

    public string TintStatus => _tintStatus;
    public Color TintColor => _tintColor;

    public TrayContext(AppSettings settings)
    {
        _settings = settings;
        _sample = ToneSample.FromArray(settings.LastTone);
        _tintStatus = !settings.TintEnabled ? Loc.TintOff
            : !settings.TintAuto ? Loc.TintAutoOff
            : Loc.TintSampling;

        _ = _host.Handle;
        var trayMenu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = false };
        _tray = new NotifyIcon
        {
            Icon = LoadAppIcon(),
            Text = Loc.TrayText,
            Visible = true,
            ContextMenuStrip = trayMenu,
        };
        _tray.ContextMenuStrip.Opening += (_, _) => BuildMenu();
        _tray.DoubleClick += (_, _) => ShowSettings();

        // One initial pass after the overlay has laid the rug out, then a cheap screen probe every 20 seconds.
        // The first pass is delayed so the settings window and its thumbnails load first instead of competing.
        _toneTimer = new System.Threading.Timer(_ => ToneTick(false), null, 4000, 20000);

        Task.Run(() =>
        {
            string? error = Overlay.Start(settings);
            if (error != null)
                _host.BeginInvoke(new Action(() =>
                {
                    MessageBox.Show(error, Loc.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    // Leaving a tray-only instance behind would make the next double-click look dead.
                    Quit();
                }));
        });
        Overlay.Notifier = message => _host.BeginInvoke(new Action(() => _tray.ShowBalloonTip(4000, Loc.AppTitle, message, ToolTipIcon.Warning)));
        Overlay.RugGrabbed += ApplyPendingTexture;
        BuildMenu();
    }

    public void ShowSettingsFromAnyThread() => _host.BeginInvoke(new Action(ShowSettings));

    public void ShowSettings()
    {
        _form ??= new SettingsForm(this, _settings);
        if (!_form.Visible) _form.Show();
        _form.WindowState = FormWindowState.Normal;
        _form.Activate();
    }

    public void PickRug(string path)
    {
        _settings.RugPath = path;
        _settings.Save();
        _appliedTexture = null;
        _pendingTexture = null;
        if (_settings.TintEnabled)
            ThreadPool.QueueUserWorkItem(_ => ToneTick(true));
        else
        {
            ApplyTexture(path);
            SetTintState(Loc.TintOff, null);
        }
        _form?.RefreshSelection();
    }

    public void ResizeTo(float scale)
    {
        ApplyPendingTexture();
        _settings.Scale = scale;
        _settings.Save();
        Overlay.SetScale(scale);
    }

    public void PickFloor(string floorPath)
    {
        string applied;
        try
        {
            applied = Wallpaper.Apply(_settings, floorPath);
        }
        catch (Exception e)
        {
            Warn(Loc.FloorSetFailed + e.Message);
            return;
        }
        _appliedTexture = null;
        _pendingTexture = null;
        _form?.RefreshFloorState();
        ScheduleFloorVerification(applied);
        // Give Explorer a moment to paint the new wallpaper before sampling it.
        ScheduleToneRefresh(900);
    }

    public void RestoreFloor()
    {
        Wallpaper.Restore(_settings);
        _appliedTexture = null;
        _pendingTexture = null;
        _form?.RefreshFloorState();
        ScheduleToneRefresh(900);
    }

    public void Warn(string message)
    {
        try
        {
            _host.BeginInvoke(new Action(() => _tray.ShowBalloonTip(4000, Loc.AppTitle, message, ToolTipIcon.Warning)));
        }
        catch (Exception)
        {
        }
    }

    public void ShowDiagnostics()
    {
        try
        {
            Diagnostics.Write("diagnostics requested by user");
            Diagnostics.Write($"settings rug={CurrentRugPath()} tint={_settings.TintEnabled}/{_settings.TintStrength}/{_settings.TintAuto} flex={_settings.Flexibility} overlayStarted={Overlay.Started} settled={Overlay.IsSettled}");
            Process.Start(new ProcessStartInfo("notepad.exe", $"\"{Diagnostics.LogPath}\"") { UseShellExecute = true });
        }
        catch (Exception e)
        {
            Warn(Loc.OpenFolderFailed + e.Message);
        }
    }

    public void OwnRugImage() => OwnImage(floor: false);

    public void OwnFloorImage() => OwnImage(floor: true);

    private void OwnImage(bool floor)
    {
        using var dialog = new OpenFileDialog
        {
            Title = floor ? Loc.OwnFloorDialogTitle : Loc.OwnRugDialogTitle,
            Filter = Loc.PicturesFilter,
        };
        if (dialog.ShowDialog() != DialogResult.OK) return;

        if (!IsValidPicture(dialog.FileName))
        {
            Warn(Loc.PictureInvalid);
            return;
        }

        string dir = floor ? Assets.UserFloorDir : Assets.UserRugDir;
        string copy = Path.Combine(dir, Path.GetFileName(dialog.FileName));
        try
        {
            Directory.CreateDirectory(dir);
            if (!string.Equals(Path.GetFullPath(dialog.FileName), Path.GetFullPath(copy), StringComparison.OrdinalIgnoreCase))
                File.Copy(dialog.FileName, copy, true);
        }
        catch (Exception e)
        {
            Warn(Loc.PictureCopyFailed + e.Message);
            return;
        }

        // Add just this new tile; a full rebuild made every section reload and flash.
        if (floor)
        {
            _form?.AddImageTile(copy, floor: true);
            PickFloor(copy);
        }
        else
        {
            _form?.AddImageTile(copy, floor: false);
            PickRug(copy);
        }
    }

    private static bool IsValidPicture(string path)
    {
        try
        {
            lock (Assets.GdiLock)
            {
                using var bmp = new Bitmap(path);
                return bmp.Width >= 64 && bmp.Height >= 64;
            }
        }
        catch (Exception)
        {
            return false;
        }
    }

    public void DeletePicture(string path)
    {
        if (!Assets.IsUserRug(path) && !Assets.IsUserFloor(path)) return;

        string name = Assets.DisplayName(path);
        if (MessageBox.Show(Loc.DeletePictureConfirm(name), Loc.DeletePictureTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        try
        {
            File.Delete(path);
        }
        catch (Exception e)
        {
            Warn(Loc.DeleteFailed + e.Message);
            return;
        }

        if (Assets.SameImage(_settings.RugPath, path))
        {
            _settings.RugPath = null;
            _settings.Save();
            string? fallback = Assets.FirstBuiltinRug();
            if (fallback != null) PickRug(fallback);
        }
        // Remove just this card; the rest of the page stays as-is.
        _form?.RemoveImageTile(path);
    }

    public void OpenPicturesFolder()
    {
        try
        {
            Directory.CreateDirectory(Assets.UserRugDir);
            Directory.CreateDirectory(Assets.UserFloorDir);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{AppSettings.DataDir}\"") { UseShellExecute = true });
        }
        catch (Exception e)
        {
            Warn(Loc.OpenFolderFailed + e.Message);
        }
    }

    public void SetTintEnabled(bool on)
    {
        _settings.TintEnabled = on;
        _settings.Save();
        _appliedTexture = null;
        _pendingTexture = null;
        if (on)
        {
            ThreadPool.QueueUserWorkItem(_ => ToneTick(true));
        }
        else
        {
            ApplyTexture(CurrentRugPath());
            SetTintState(Loc.TintOff, null);
        }
    }

    public void SetTintStrength(int value)
    {
        int strength = Math.Clamp(value, 0, 100);
        if (_settings.TintStrength == strength) return;
        _settings.TintStrength = strength;
        _settings.Save();
        _appliedTexture = null;
        _pendingTexture = null;
        if (_settings.TintEnabled)
            ThreadPool.QueueUserWorkItem(_ => ToneTick(true));
    }

    public void SetTintAuto(bool on)
    {
        _settings.TintAuto = on;
        _settings.Save();
        if (on)
        {
            if (_settings.TintEnabled) ThreadPool.QueueUserWorkItem(_ => ToneTick(true));
        }
        else
        {
            // Stop automatic updates completely: drop a tint that was deferred while the rug was asleep,
            // otherwise the next drag would still swap in the auto-matched picture after the box was cleared.
            _pendingTexture = null;
            SetTintState(Loc.TintAutoOff, null);
        }
    }

    public void RematchTone()
    {
        _appliedTexture = null;
        _pendingTexture = null;
        ThreadPool.QueueUserWorkItem(_ => ToneTick(true));
    }

    public bool FlexibilityAvailable => NativeTuning.Available;

    public void SetFlexibility(int value)
    {
        int flexibility = Math.Clamp(value, 0, 100);
        if (_settings.Flexibility == flexibility) return;
        _settings.Flexibility = flexibility;
        _settings.Save();
        ApplyPendingTexture();
        if (NativeTuning.Set(flexibility))
            Overlay.RebuildForTuning();
        else
            Warn(Loc.FlexibilityUnavailable);
    }

    public void SetLanguage(bool english)
    {
        if (_settings.English == english) return;
        _settings.Language = english ? "en" : "zh";
        _settings.Save();
        Loc.English = english;
        _tray.Text = Loc.TrayText;
        BuildMenu();
        ThreadPool.QueueUserWorkItem(_ => ToneTick(true));

        _host.BeginInvoke(new Action(() =>
        {
            var old = _form;
            _form = null;
            if (old != null)
            {
                old.Hide();
                old.Dispose();
            }
            ShowSettings();
        }));
    }

    public void Quit()
    {
        _toneTimer.Dispose();
        Overlay.Stop();
        _settings.Scale = Overlay.CurrentScale;
        _settings.Save();
        _tray.Visible = false;
        _tray.Dispose();
        _form?.Dispose();
        ExitThread();
    }

    private void ScheduleToneRefresh(int delayMs) =>
        Task.Delay(delayMs).ContinueWith(_ => ToneTick(true), TaskScheduler.Default);

    private void ToneTick(bool force)
    {
        if (Interlocked.Exchange(ref _toneBusy, 1) == 1) return;
        try
        {
            if (!_settings.TintEnabled)
            {
                ApplyTexture(CurrentRugPath());
                SetTintState(Loc.TintOff, null);
                return;
            }
            if (!force && !_settings.TintAuto) return;

            if (!Overlay.Started)
            {
                if (!Overlay.StartFailed) ScheduleToneRefresh(2000);
                return;
            }

            string rug = CurrentRugPath();
            if (rug.Length == 0) return;

            SetTintState(Loc.TintSampling, null);

            ToneSample? sample = DesktopToneSampler.Sample(
                Overlay.BoundsSnapshot, Overlay.ScreenWidth, Overlay.ScreenHeight, Overlay.IconBumps, out ToneSource source);

            bool covered = false;
            if (sample == null)
            {
                sample = ToneSample.FromArray(_settings.LastTone);
                covered = true;
                if (sample == null)
                {
                    ApplyTexture(rug);
                    SetTintState(Loc.TintNoDesktop, null);
                    return;
                }
            }

            ToneSample value = sample.Value;
            bool changed = force || _appliedTexture == null || _sample == null || value.DistanceTo(_sample.Value) > ToneChangeThreshold;
            _sample = value;

            ToneSample? saved = ToneSample.FromArray(_settings.LastTone);
            if (saved == null || value.DistanceTo(saved.Value) > 1f)
            {
                _settings.LastTone = value.ToArray();
                _settings.Save();
            }

            SetTintState(
                covered ? Loc.TintCovered : source == ToneSource.WallpaperFile ? Loc.TintReadyFile : Loc.TintReady,
                value);

            if (!changed) return;

            string? tinted = ToneMatch.Apply(rug, value, _settings.TintStrength);
            string target = tinted ?? rug;

            // Loading a texture calls the native Touch(), which wakes a sleeping cloth. For automatic updates
            // keep the new picture pending and apply it when the user next grabs the rug, so the tone change does
            // not look like a mysterious tremble. Manual actions pass force and apply at once.
            bool firstApplication = _appliedTexture == null;
            if (!force && !firstApplication && Overlay.IsSettled)
            {
                _pendingTexture = target;
                SetTintState(Loc.TintPending, value);
                return;
            }

            _pendingTexture = null;
            ApplyTexture(target);
        }
        catch (Exception e)
        {
            Debug.WriteLine("Tone match failed: " + e);
            SetTintState(Loc.TintNoDesktop, null);
        }
        finally
        {
            Interlocked.Exchange(ref _toneBusy, 0);
        }
    }

    private void ApplyTexture(string path)
    {
        if (path.Length == 0) return;
        if (string.Equals(_appliedTexture, path, StringComparison.OrdinalIgnoreCase)) return;
        _appliedTexture = path;
        Overlay.SetRug(path);
    }

    // Called when the user grabs the rug or turns/resizes it with the wheel. The cloth is awake then, so the
    // texture may be swapped without an extra wake-up.
    private void ApplyPendingTexture()
    {
        string? pending = _pendingTexture;
        if (pending == null) return;
        _pendingTexture = null;
        ApplyTexture(pending);
        SetTintState(Loc.TintReady, _sample);
    }

    private void ScheduleFloorVerification(string applied)
    {
        Task.Delay(700).ContinueWith(_ =>
        {
            string? current = Wallpaper.Current();
            if (current == null || !PathsEqual(current, applied))
            {
                Warn(Loc.FloorNotApplied);
                return;
            }
            if (LiveWallpaperRunning())
                Warn(Loc.LiveWallpaperHint);
        }, TaskScheduler.Default);
    }

    private static bool PathsEqual(string a, string b)
    {
        try
        {
            return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static bool LiveWallpaperRunning()
    {
        try
        {
            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    string name = process.ProcessName.ToLowerInvariant();
                    if (name is "wallpaper32" or "wallpaper64" or "ui32" or "ui64" or "lively" or "livelywpf")
                        return true;
                }
            }
        }
        catch (Exception)
        {
        }
        return false;
    }

    private void SetTintState(string text, ToneSample? sample)
    {
        _tintStatus = text;
        if (sample != null)
            _tintColor = ColorLab.LabToColor(sample.Value.L, sample.Value.A, sample.Value.B);
        TintStateChanged?.Invoke();
    }

    private string CurrentRugPath() => Assets.ResolveRugPath(_settings.RugPath) ?? "";

    private void BuildMenu()
    {
        // Two items only. Everything else lives in the settings window, so the menu can never overflow
        // (no scroll button / white square) and Quit is always visible.
        var menu = _tray.ContextMenuStrip!;
        menu.Items.Clear();
        Add(menu, Loc.MenuOpenApp, (_, _) => ShowSettings());
        menu.Items.Add(new ToolStripSeparator());
        Add(menu, Loc.MenuQuit, (_, _) => Quit());
    }

    private static void Add(ToolStripItemCollection items, string text, EventHandler onClick)
    {
        var item = new ToolStripMenuItem(text);
        item.Click += onClick;
        items.Add(item);
    }

    private static void Add(ToolStrip menu, string text, EventHandler onClick) => Add(menu.Items, text, onClick);

    private static void Add(ToolStripDropDownItem parent, string text, EventHandler onClick) => Add(parent.DropDownItems, text, onClick);

    private static Icon LoadAppIcon()
    {
        try { return Assets.AppIcon(32); }
        catch (Exception) { return CreateIcon(); }
    }

    private static Icon CreateIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var brush = new SolidBrush(Color.FromArgb(0, 122, 255));
            g.FillRectangle(brush, 3, 7, 26, 18);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }
}
