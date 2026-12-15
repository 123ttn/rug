# Rug 中文定制版

[![Download](https://img.shields.io/badge/Download-Rug%20Chinese%201.2.10-2ea44f?style=for-the-badge)](https://github.com/123ttn/rug/releases/latest/download/Rug-zh-cn-win-x64-1.2.10.zip)
[![Releases](https://img.shields.io/badge/Releases-all%20versions-1f6feb)](https://github.com/123ttn/rug/releases)

Rug 中文定制版是基于 [thecodeblanks/rug](https://github.com/thecodeblanks/rug) v1.1.0（MIT）的**中文定制版**。
Windows 桌面物理地毯，可把图标扫到地毯下；支持自定义地毯和桌面地面图片、实时桌面色调匹配、柔韧度调节、中文界面。

## 下载

- **安装包（Windows 10/11 x64）**：[Rug-zh-cn-win-x64-1.2.10.zip](https://github.com/123ttn/rug/releases/latest/download/Rug-zh-cn-win-x64-1.2.10.zip)

## 效果

![设置界面](https://raw.githubusercontent.com/123ttn/rug/main/docs/settings-zh.png)

![色调匹配：原图与随桌面柔化后](https://raw.githubusercontent.com/123ttn/rug/main/docs/tint-before-after.png)

> 设置界面截图来自实际程序；色调示例取样自当前桌面，只调整地毯色偏，保留纹理与光影。

### 自定义图片与色调匹配

| 上传的图片 | 关闭匹配色调 | 开启匹配色调 |
| :---: | :---: | :---: |
| ![上传的图片](https://raw.githubusercontent.com/123ttn/rug/main/docs/tone-uploaded.png) | ![关闭匹配色调](https://raw.githubusercontent.com/123ttn/rug/main/docs/tone-off.png) | ![开启匹配色调](https://raw.githubusercontent.com/123ttn/rug/main/docs/tone-on.png) |

## 功能

- 中文界面，可切换 English。
- 自定义地毯：任意 jpg/png/bmp，可右键删除。
- 自定义桌面地面：用图片替换壁纸，可恢复原壁纸。
- 色调匹配：实时读取桌面（Wallpaper Engine / 幻灯片 / 纯色都支持），柔和贴近；可调柔和度、关闭自动跟随。
- 柔韧度：0（硬）～100（软），只改变物理，不重置褶皱。
- 尺寸调整保留褶皱并按比例缩放；不同长宽比换图按新比例重铺，同比例/调色只换花纹。
- 图标扫描：按地毯实际轮廓把图标放到布料下（旋转、垂坠时也能全部藏住），可一键放回原位；结果显示在设置窗口。
- 诊断日志与启动自检（屏幕外位置、Explorer 重启、层级）。

## 下载与运行

1. 从上方链接处下载，并解压压缩包。
2. 双击解压目录里的 `Start-Rug.cmd`（首次会复制到本机 `%LOCALAPPDATA%\RugApp` 并启动；以后可给该目录下的 `Rug.exe` 建快捷方式）。
3. 更新版本时先退出 Rug，再运行新的 `Start-Rug.cmd`。
4. 需要 [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0)。

## 操作

- 拖动地毯任意一边可掀开；滚轮旋转；Alt+滚轮缩放；按住 Alt 拖动角点可旋转/缩放。
- 设置窗口里的滑杆只有拖动滑块才调整；滚轮用于滚动页面。
- 扫图标前请在桌面右键 → 查看 → 取消“自动排列图标”。
- 扫描时会临时关闭桌面的“对齐到网格”让图标都能藏到地毯下，点“把图标放回去”时自动恢复。

## 已知限制

- 只覆盖主显示器。
- Wallpaper Engine 等动态壁纸程序会盖住“桌面地面”，使得“桌面地面”无效；如果需要使用“桌面地面”，请先关闭 Wallpaper Engine 等动态壁纸。
- 程序未签名，个别安全软件首次运行可能提示。
- 柔韧度通过调整原生布料参数实现；替换原生组件后滑杆可能自动禁用。

## 故障排查

1. 任务管理器结束所有 `Rug.exe`，再启动。
2. 看托盘图标；没有 = 程序已退出。
3. 设置窗口里可“重新落下”“居中”。
4. “诊断信息…”会打开 `%AppData%\Rug\rug.log`，包含系统、屏幕、overlay 层级等信息。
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
