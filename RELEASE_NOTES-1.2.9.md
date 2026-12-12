## Rug 中文定制版 1.2.9

基于 thecodeblanks/rug v1.1.0（MIT）的非官方中文定制版。

### 下载
- 安装包：[Rug-zh-cn-win-x64-1.2.9.zip](https://github.com/123ttn/rug/releases/latest/download/Rug-zh-cn-win-x64-1.2.9.zip)
- 源码：[Rug-zh-cn-1.2.9-source.zip](https://github.com/123ttn/rug/releases/latest/download/Rug-zh-cn-1.2.9-source.zip)
- 全部版本：[Releases](https://github.com/123ttn/rug/releases)
- 需要 [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0)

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
- 非官方版本；原版权与致谢见 LICENSE 与 README。
