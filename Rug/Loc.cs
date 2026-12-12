namespace Rug;

/// <summary>
/// Every user-facing string, in Chinese and English. Set <see cref="English"/> before a window or menu is built.
/// The app ships Chinese by default; the switch lives at the bottom of the settings window.
/// </summary>
internal static class Loc
{
    public static bool English { get; set; }

    private static string P(string zh, string en) => English ? en : zh;

    // Window and tray shell
    public static string AppTitle => P("Rug · 桌面地毯", "Rug");
    public static string TrayText => P("Rug 桌面地毯", "Rug");
    public static string WarningTitle => AppTitle;

    // Settings window
    public static string SettingsNote => P(
        "拖动地毯的任意一边，可以掀开看看下面的桌面。在地毯上滚动滚轮可旋转，按住 Alt 滚动可缩放。右键托盘图标打开快捷菜单。关闭本窗口后，地毯仍留在桌面上。",
        "Drag the rug by any edge to peek at the desk below. Scroll over it to turn it, Alt + scroll to resize. Right-click the tray icon for the quick menu. Closing this window keeps the rug on the desktop.");

    public static string HeaderRug => P("地毯", "Rug");
    public static string OwnRugButton => P("用我的图片作为地毯…", "Your image…");
    public static string OpenPicturesButton => P("打开图片文件夹", "Open picture folder");

    public static string HeaderSize => P("尺寸", "Size");

    public static string HeaderPhysics => P("物理", "Physics");
    public static string FlexibilityLabel => P("柔韧度", "Flexibility");
    public static string FlexibilityNote => P("调整后地毯会重新落下，尝试新的手感。", "The rug drops again after a change so the new feel can be tried.");
    public static string FlexibilityUnavailable => P("当前原生组件不支持调节柔韧度。", "This native component does not allow the flexibility to be changed.");

    public static string HeaderTone => P("色调匹配", "Tone match");
    public static string TintEnableLabel => P("让地毯色调贴近当前桌面", "Match the rug to the desktop tone");
    public static string TintStrengthLabel => P("柔和度", "Strength");
    public static string TintAutoLabel => P("自动跟随桌面变化（关闭后保持当前色调）", "Follow desktop changes (keeps the current tone when off)");
    public static string TintAutoOff => P("自动跟随已关闭，保持当前色调", "Auto-follow is off; the current tone stays");
    public static string RematchButton => P("立即重新匹配", "Match again");
    public static string TintSwatchCaption => P("当前桌面主色调", "Desktop tone");
    public static string TintOff => P("色调匹配已关闭", "Tone match is off");
    public static string TintSampling => P("正在读取桌面色调…", "Reading the desktop tone…");
    public static string TintReady => P("已匹配桌面色调", "Matched to the desktop tone");
    public static string TintReadyFile => P("已按壁纸文件匹配色调", "Matched from the wallpaper file");
    public static string TintCovered => P("桌面被窗口遮挡，沿用上次色调", "The desktop is covered; keeping the last tone");
    public static string TintNoDesktop => P("读取不到桌面画面，保留原图", "Could not read the desktop; keeping the original");
    public static string TintPending => P("色调已更新，拖动地毯后应用", "Tone updated; drag the rug to apply");

    public static string ExpandAll => P("展开全部（{0}）", "Show all ({0})");
    public static string Collapse => P("收起", "Show less");
    public static string LoadingPictures => P("正在加载图片…", "Loading pictures…");
    public static string LoadPicturesFailed => P("图片加载失败，可打开“诊断信息…”查看原因。", "Pictures could not be loaded; open Diagnostics for details.");

    public static string HeaderFloor => P("桌面地面", "Desktop floor");
    public static string OwnFloorButton => P("用我的图片作为桌面地面…", "Floor from your image…");
    public static string RestoreWallpaperButton => P("恢复原来的壁纸", "Restore previous wallpaper");
    public static string NoFloorImages => P("没有找到桌面地面图片。", "No floor pictures found.");

    public static string HeaderIcons => P("图标", "Icons");
    public static string SweepButton => P("把图标扫到地毯下", "Sweep under the rug");
    public static string PutBackButton => P("把图标放回去", "Put them back");
    public static string CoverButton => P("用地毯盖住图标", "Cover icons with the rug");
    public static string AutoArrangeNote => P(
        "扫完后如果图标弹回原位，请关闭自动排列：右键桌面空白处 → 查看 → 取消勾选“自动排列图标”。",
        "If the icons snap back after a sweep, turn off Auto arrange: right-click an empty spot on the desktop, View, and clear \"Auto arrange icons\".");

    public static string HeaderStartup => P("启动", "Startup");
    public static string StartAtSignInLabel => P("登录 Windows 时自动启动 Rug", "Start Rug when I sign in to Windows");
    public static string StartupNote => P(
        "勾选后 Rug 会在登录时以托盘方式启动，不会自动打开设置窗口。任务管理器会在“启动应用”中列出它。",
        "Rug then starts in the tray without opening this window. Task Manager lists it under Startup apps.");

    public static string DropAgainButton => P("重新落下", "Drop again");
    public static string CenterButton => P("居中", "Center");
    public static string QuitButton => P("退出 Rug", "Quit Rug");

    public static string HeaderLanguage => P("语言", "Language");
    // The label stays bilingual so the switch reads the same whichever language the window is currently in.
    public static string LanguageSwitch => "English / 英文界面";

    // Picture management
    public static string DeletePictureMenu => P("删除这张图片…", "Delete this picture…");
    public static string DeletePictureTitle => P("删除图片", "Delete picture");
    public static string DeletePictureConfirm(string name) =>
        English ? $"Delete \"{name}\"?" : $"确定要删除“{name}”吗？";

    public static string OwnRugDialogTitle => P("选择地毯图片", "Your rug picture");
    public static string OwnFloorDialogTitle => P("选择桌面地面图片", "Your floor picture");
    public static string PicturesFilter => P("图片|*.jpg;*.jpeg;*.png;*.bmp|所有文件|*.*", "Pictures|*.jpg;*.jpeg;*.png;*.bmp|All files|*.*");

    // Warnings and errors
    public static string PictureInvalid => P("这张图片无法读取，或尺寸太小（至少 64×64）。", "This picture cannot be read, or is too small (at least 64×64).");
    public static string PictureCopyFailed => P("图片复制失败：", "The picture could not be copied: ");
    public static string DeleteFailed => P("无法删除图片：", "The picture could not be deleted: ");
    public static string OpenFolderFailed => P("无法打开文件夹：", "The folder could not be opened: ");
    public static string FloorSetFailed => P("无法设置桌面地面：", "The floor could not be set: ");
    public static string FloorRejected => P("Windows 没有接受新的桌面地面。", "Windows did not accept the new floor.");
    public static string FloorNotApplied => P("桌面地面没有生效，可能被其他程序接管了桌面壁纸。", "The floor did not take effect; another program may be controlling the wallpaper.");
    public static string LiveWallpaperHint => P("桌面地面已设置，但检测到 Wallpaper Engine / 动态壁纸程序正在运行，它可能会盖住桌面地面。请先关闭它的壁纸或退出该程序。", "The floor was set, but Wallpaper Engine or another live-wallpaper program is running and may cover it. Close its wallpaper or the program first.");
    public static string StartupChangeFailed => P("无法更改启动设置：", "The startup setting could not be changed: ");
    public static string StartupNotKept => P("Windows 没有保留启动设置，可能被安全软件拦截。", "Windows did not keep the startup setting. Security software may have blocked the change.");

    // Tray menu
    public static string MenuOpenApp => P("打开 Rug", "Open Rug");
    public static string MenuSettings => P("设置…", "Settings…");
    public static string MenuIcons => P("图标", "Icons");
    public static string MenuSweep => P("把图标扫到地毯下", "Sweep icons under the rug");
    public static string MenuPutBack => P("把图标放回去", "Put icons back");
    public static string MenuCover => P("用地毯盖住图标", "Cover icons with the rug");
    public static string MenuRedrop => P("重新落下", "Drop again");
    public static string MenuCenter => P("居中", "Center");
    public static string MenuSize => P("尺寸", "Size");
    public static string SizeSmall => P("小", "Small");
    public static string SizeMedium => P("中", "Medium");
    public static string SizeLarge => P("大", "Large");
    public static string MenuRug => P("地毯", "Rug");
    public static string MenuRugFromImage => P("用我的图片作为地毯…", "Rug from your image…");
    public static string MenuFloor => P("桌面地面", "Desktop floor");
    public static string MenuFloorFromImage => P("用我的图片作为桌面地面…", "Floor from your image…");
    public static string MenuRestoreWallpaper => P("恢复原来的壁纸", "Restore previous wallpaper");
    public static string MenuRematch => P("重新匹配色调", "Match tone again");
    public static string MenuQuit => P("退出 Rug", "Quit Rug");

    // Desktop icon messages
    public static string IconNoDesktop => P("找不到桌面图标。", "Could not find the desktop icons.");
    public static string IconAutoArrange => P("桌面开启了自动排列，图标会被弹回去。请右键桌面 → 查看 → 取消“自动排列图标”。", "Desktop auto arrange is on, so the icons snap back. Right-click the desktop, View, and clear \"Auto arrange icons\".");
    public static string IconNone => P("桌面上没有可移动的图标。", "There are no desktop icons to move.");
    public static string IconReadFailed => P("无法读取图标位置。", "Could not read the icon positions.");
    public static string IconMoveFailed => P("Explorer 没有接受新的图标位置。", "Explorer did not accept the new icon positions.");
    public static string IconNoHome => P("没有保存的图标布局可以放回。", "There is no saved layout to put back.");
    public static string IconHomeCorrupt => P("保存的图标布局无法读取。", "The saved icon layout could not be read.");
    public static string IconCountChanged => P("桌面图标数量变了，旧布局无法放回。", "The number of desktop icons has changed, so the old layout cannot be restored.");
    public static string IconRestoreFailed => P("Explorer 没有接受图标位置，保存的布局仍然保留。", "Explorer did not accept the icon positions. The saved layout was kept.");
    public static string IconSweepDone => P("已把图标扫到地毯下。", "Icons swept under the rug.");
    public static string IconRestoreDone => P("已把图标放回去。", "Icons put back.");

    // Overlay start errors
    public static string ErrStartFailed => P("Rug 启动失败：", "The rug could not be started: ");
    public static string ErrDesktopNotFound => P("找不到桌面窗口，无法显示地毯。", "Could not find the desktop window, so the rug cannot be shown.");
    public static string ErrD3D => P("此电脑无法启动 Direct3D 11。", "Direct3D 11 could not be started on this computer.");
    public static string ErrRugLoad => P("地毯图片无法加载。", "The rug picture could not be loaded.");
    public static string ZombieInstance => P(
        "Rug 已经在运行，但没有找到地毯窗口，可能是旧版本或卡住的实例。请在任务管理器结束所有 Rug.exe 后再启动。",
        "Rug is already running, but no rug window was found. An old or stuck instance may be left; end every Rug.exe in Task Manager and start again.");
    public static string MenuDiagnostics => P("诊断信息…", "Diagnostics…");
    public static string ErrFileLockedHint => P(
        "这个文件正被其他程序占用。请退出所有 Rug 进程，或删除 %AppData%\\Rug\\assets 后重新启动。",
        "The file is in use by another program. Quit every Rug process, or delete %AppData%\\Rug\\assets and start again.");
    public static string ErrOverlayCreate => P("无法创建地毯覆盖窗口。", "The overlay window could not be created.");

    // Built-in picture names
    public static string NamePersian => P("波斯", "Persian");
    public static string NameNeural => P("神经电路", "Neural");
    public static string NameSoviet => P("苏维埃", "Soviet");
    public static string NamePixel => P("像素", "Pixel");
    public static string NameTurkish => P("土耳其", "Turkish");
    public static string NameHerringbone => P("人字拼", "Herringbone");
    public static string NameMosaic => P("苏维埃马赛克", "Soviet mosaic");
    public static string NameOak => P("橡木地板", "Oak planks");
}
