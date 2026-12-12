# Rug 中文定制版（非官方）

基于 [thecodeblanks/rug](https://github.com/thecodeblanks/rug) v1.1.0（MIT）的中文定制版。
在 Windows 桌面上铺一张有物理效果的地毯，把桌面图标盖住、扫到地毯下，并支持用自己的图片作为地毯或桌面地面。

> 本仓库是第三方修改版，不是 CodeBlanks 官方版本。原版版权与致谢见文末。

## 下载与运行

1. 从 Releases 下载 `Rug-zh-cn-win-x64-1.2.9.zip`，解压到**本机磁盘**任意文件夹。
   - 不要直接从网络共享盘运行：42MB 的 Rug.dll 通过 SMB 加载会非常慢。
2. 双击 `Start-Rug.cmd`。它会把程序复制到 `%LOCALAPPDATA%\RugApp`，然后从本机启动。
   - 以后可以直接给 `%LOCALAPPDATA%\RugApp\Rug.exe` 建桌面快捷方式。
   - 更新版本时请先退出 Rug，再运行新的 `Start-Rug.cmd`。
3. 需要 [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0)。

## 功能

- 界面中文，可切换 English。
- 自定义地毯：任意 jpg/png/bmp 作为地毯，可删除。
- 自定义桌面地面：用自己的图片替换壁纸，可恢复原壁纸。
- 色调匹配：实时读取桌面画面（支持 Wallpaper Engine、幻灯片、纯色等），把地毯色调柔和地贴近桌面；可调柔和度、可关闭自动跟随。
- 柔韧度：0（硬）～100（软），只改变物理，不重置地毯状态。
- 尺寸调整保留褶皱并按比例缩放。
- 地毯按图片比例重新铺；同比例图片/调色更新只换花纹，不重置褶皱。
- 图标扫描：把桌面图标扫到地毯下、再放回去；结果显示在设置窗口。
- 托盘菜单只有“打开 Rug / 退出 Rug”，其余功能都在设置窗口。
- 诊断日志：设置窗口的“诊断信息…”，或 `%AppData%\Rug\rug.log`。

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
4. 托盘/设置窗口的“诊断信息…”会打开 `%AppData%\Rug\rug.log`，包含系统、屏幕、overlay 层级等信息。
5. 如果托盘或设置窗口里的图标扫描无效，检查是否开启了“自动排列图标”。

## 构建

本修改版的源码在本仓库中。构建沿用原版要求：

- Visual Studio 2026（或更新）的 .NET 桌面开发与 C++ 桌面开发工作负载；
- .NET 8 SDK；
- 原生 `rug_native` 项目使用 v145 工具集。

原始构建说明见原仓库 README（`README-original.md`）。

## 致谢与许可

- 原 Windows 版 Rug：CodeBlanks（[thecodeblanks/rug](https://github.com/thecodeblanks/rug)），MIT。
- 创意来源：Terkel；原 macOS 版：Artem。
- 本中文定制版同样以 MIT 许可发布，详见 `LICENSE`。
