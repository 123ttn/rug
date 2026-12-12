# Rug 中文定制版（非官方）

[![Download](https://img.shields.io/badge/Download-Rug%20Chinese%201.2.9-2ea44f?style=for-the-badge)](https://github.com/123ttn/rug/releases/latest/download/Rug-zh-cn-win-x64-1.2.9.zip)
[![Releases](https://img.shields.io/badge/Releases-all%20versions-1f6feb)](https://github.com/123ttn/rug/releases)

Rug 中文定制版是基于 [thecodeblanks/rug](https://github.com/thecodeblanks/rug) v1.1.0（MIT）的**非官方中文定制版**。
一张有物理效果的地毯铺在 Windows 桌面上，把图标盖住、扫到地毯下；支持用自己的图片作为地毯或桌面地面。

## 下载

- **安装包（Windows 10/11 x64）**：[Rug-zh-cn-win-x64-1.2.9.zip](https://github.com/123ttn/rug/releases/latest/download/Rug-zh-cn-win-x64-1.2.9.zip)
- **源码包**：[Rug-zh-cn-1.2.9-source.zip](https://github.com/123ttn/rug/releases/latest/download/Rug-zh-cn-1.2.9-source.zip)
- **全部版本**：[Releases](https://github.com/123ttn/rug/releases)
- **运行时**：[.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0)

> 直链指向 1.2.9；以后版本请到 Releases 选择。GitHub 下载慢时，可把同一个 zip 镜像到自己的对象存储/CDN 后替换链接。

## 效果

![设置界面](https://raw.githubusercontent.com/123ttn/rug/main/docs/settings-zh.png)

![色调匹配：原图与随桌面柔化后](https://raw.githubusercontent.com/123ttn/rug/main/docs/tint-before-after.png)

> 设置界面截图来自实际程序；色调示例取样自当前桌面，只调整地毯色偏，保留纹理与光影。

## 功能

- 中文界面，可切换 English。
- 自定义地毯：任意 jpg/png/bmp，可右键删除。
- 自定义桌面地面：用图片替换壁纸，可恢复原壁纸。
- 色调匹配：实时读取桌面（Wallpaper Engine / 幻灯片 / 纯色都支持），柔和贴近；可调柔和度、关闭自动跟随。
- 柔韧度：0（硬）～100（软），只改变物理，不重置褶皱。
- 尺寸调整保留褶皱并按比例缩放；不同长宽比换图按新比例重铺，同比例/调色只换花纹。
- 图标扫描：扫到地毯下、放回；结果显示在设置窗口。
- 托盘菜单只有打开/退出，其余在设置窗口。
- 诊断日志与启动自检（屏幕外位置、Explorer 重启、层级）。

## 下载与运行

1. 从 Releases 下载 `Rug-zh-cn-win-x64-1.2.9.zip`，解压到**本机磁盘**任意文件夹。
   - 不要直接从网络共享盘运行：42MB 的 Rug.dll 通过 SMB 加载会很慢。
2. 双击 `Start-Rug.cmd`。它会把程序复制到 `%LOCALAPPDATA%\RugApp`，再从本机启动。
   - 以后可以直接给 `%LOCALAPPDATA%\RugApp\Rug.exe` 建桌面快捷方式。
   - 更新版本时先退出 Rug，再运行新的 `Start-Rug.cmd`。
3. 需要 [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0)。

## 操作

- 拖动地毯任意一边可掀开；滚轮旋转；Alt+滚轮缩放；按住 Alt 拖动角点可旋转/缩放。
- 设置窗口里的滑杆只有拖动滑块才调整；滚轮用于滚动页面。
- 扫图标前请在桌面右键 → 查看 → 取消“自动排列图标”。

## 已知限制

- 只覆盖主显示器。
- Wallpaper Engine 等动态壁纸程序会盖住“桌面地面”。
- 程序未签名，个别安全软件首次运行可能提示。
- 柔韧度通过调整原生布料参数实现；替换原生组件后滑杆可能自动禁用。

## 故障排查

1. 任务管理器结束所有 `Rug.exe`，再启动。
2. 看托盘图标；没有 = 程序已退出。
3. 设置窗口里可“重新落下”“居中”。
4. “诊断信息…”会打开 `%AppData%\Rugug.log`，包含系统、屏幕、overlay 层级等信息。
5. 图标扫描无效时，检查是否开启了“自动排列图标”。

## 构建

本修改版的源码在本仓库中。构建沿用原版要求：

- Visual Studio 2026（或更新）的 .NET 桌面开发与 C++ 桌面开发工作负载；
- .NET 8 SDK；
- 原生 `rug_native` 项目使用 v145 工具集。

原始构建说明见 `README-original.md`。

## 致谢与许可

- 原 Windows 版 Rug：CodeBlanks（[thecodeblanks/rug](https://github.com/thecodeblanks/rug)），MIT。
- 创意来源：Terkel；原 macOS 版：Artem。
- 本中文定制版同样以 MIT 许可发布，详见 [LICENSE](LICENSE)。
