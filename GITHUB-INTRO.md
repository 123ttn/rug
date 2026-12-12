# GitHub 仓库介绍文案

## About（仓库简介，350 字符内）

Rug 中文定制版：Windows 桌面物理地毯，可把图标扫到地毯下；支持自定义图片、实时桌面色调匹配、柔韧度调节、中文界面与诊断日志（非官方，基于 thecodeblanks/rug，MIT）。

English:
Unofficial Chinese edition of Rug: a physics-based desktop rug for Windows. Custom images, live desktop tone matching, adjustable softness, Chinese UI, diagnostics (based on thecodeblanks/rug, MIT).

## Topics（仓库标签）

`windows` `desktop` `rug` `wallpaper` `desktop-customization` `desktop-icons` `dotnet` `winforms` `csharp` `chinese` `physics` `mit-license`

## Tagline

把桌面图标扫到地毯下，让桌面安静一点。
Sweep your desktop under the rug.

## 下载入口

- 安装包直链：https://github.com/123ttn/rug/releases/latest/download/Rug-zh-cn-win-x64-1.2.9.zip
- 全部版本：https://github.com/123ttn/rug/releases
- 源码包：https://github.com/123ttn/rug/releases/latest/download/Rug-zh-cn-1.2.9-source.zip
- 运行时：https://dotnet.microsoft.com/download/dotnet/8.0

## README 首屏（可放在 README 标题下方）

![Windows 10/11](https://img.shields.io/badge/Windows-10%2F11-0078D4)
![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4)
![MIT](https://img.shields.io/badge/license-MIT-green)

Rug 中文定制版是 [thecodeblanks/rug](https://github.com/thecodeblanks/rug) v1.1.0 的**非官方中文定制版**。
一张有物理效果的地毯铺在 Windows 桌面上，把图标盖住、扫到地毯下；支持用自己的图片作为地毯或桌面地面。

[![Download](https://img.shields.io/badge/Download-Rug%20Chinese%201.2.9-2ea44f?style=for-the-badge)](https://github.com/123ttn/rug/releases/latest/download/Rug-zh-cn-win-x64-1.2.9.zip)

![设置界面](https://raw.githubusercontent.com/123ttn/rug/main/docs/settings-zh.png)
![色调匹配示例](https://raw.githubusercontent.com/123ttn/rug/main/docs/tint-before-after.png)

- 中文界面（可切 English）
- 自定义地毯 / 桌面地面图片
- 实时桌面色调匹配（Wallpaper Engine / 幻灯片 / 纯色都支持）
- 柔韧度、尺寸调整不重置褶皱
- 托盘只有“打开 / 退出”，其余集中在设置窗口
- 诊断日志与启动自检

> 下载与运行见 Releases；需要 .NET 8 Desktop Runtime (x64)。

## Release 1.2.9 正文

## Rug 中文定制版 1.2.9

基于 thecodeblanks/rug v1.1.0（MIT）的非官方中文定制版。

### 下载
- 安装包：`Rug-zh-cn-win-x64-1.2.9.zip`（Windows 10/11 x64，需 .NET 8 Desktop Runtime）
- 源码：`Rug-zh-cn-1.2.9-source.zip`
- SHA256：`Rug-zh-cn-1.2.9-SHA256.txt`

### 本版
- 删除用户图片改为增量移除，不再整页重建。
- 新增图片只添加一张卡片，其他区域不重新加载。
- 地毯/桌面地面列表固定宽度、自动换行，窗口不再向右变宽。
- 自动跟随关闭后停止自动采样，并丢弃未应用的自动色调。
- 图标扫描/放回结果显示在设置窗口。
- 自绘滑杆：拖动才调整，滚轮滚页面；修复点击滑杆崩溃。
- 托盘菜单只保留“打开 Rug / 退出 Rug”。
- Start-Rug.cmd 复制到本机启动，避免共享盘 10 秒加载。

### 提示
- 先退出旧 Rug，再运行 `Start-Rug.cmd`。
- 扫图标前关闭“自动排列图标”。
- 非官方版本；原版权与致谢见 `LICENSE` 与 `README.md`。

## 首次发布公告

Rug 中文定制版 1.2.9 发布：中文界面、自定义地毯/桌面地面、实时桌面色调匹配、柔韧度调节、图标收纳与诊断日志；修复原版若干体验问题。基于 thecodeblanks/rug v1.1.0（MIT），非官方修改版。

## 用 gh 设置仓库简介与标签

```bat
I:\xinagmu\tools\gh.exe repo edit 123ttn/rug --description "Rug 中文定制版：Windows 桌面物理地毯，可把图标扫到地毯下；支持自定义图片、实时桌面色调匹配、柔韧度调节、中文界面与诊断日志（非官方，基于 thecodeblanks/rug，MIT）。" --add-topic windows --add-topic desktop --add-topic rug --add-topic wallpaper --add-topic desktop-customization --add-topic desktop-icons --add-topic dotnet --add-topic winforms --add-topic csharp --add-topic chinese --add-topic physics --add-topic mit-license
```

## gh Release 命令

```bat
I:\xinagmu\tools\gh.exe release create v1.2.9 "I:\xinagmu\rug-src\dist\Rug-zh-cn-win-x64-1.2.9.zip" "I:\xinagmu\rug-src\dist\Rug-zh-cn-1.2.9-source.zip" "I:\xinagmu\rug-src\dist\Rug-zh-cn-1.2.9-SHA256.txt" --title "Rug 中文定制版 1.2.9" --notes-file "I:\xinagmu\rug-src\dist\RELEASE_NOTES-1.2.9.md" -R 123ttn/rug
```
