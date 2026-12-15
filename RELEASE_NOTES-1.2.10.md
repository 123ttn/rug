## Rug 中文定制版 1.2.10

基于 thecodeblanks/rug v1.1.0（MIT）的非官方中文定制版。

### 下载
- 安装包：[Rug-zh-cn-win-x64-1.2.10.zip](https://github.com/123ttn/rug/releases/latest/download/Rug-zh-cn-win-x64-1.2.10.zip)
- 源码：[Rug-zh-cn-1.2.10-source.zip](https://github.com/123ttn/rug/releases/latest/download/Rug-zh-cn-1.2.10-source.zip)
- 全部版本：[Releases](https://github.com/123ttn/rug/releases)
- 需要 [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0)

### 本版
- 修复“把图标扫到地毯下”时有的图标扫进去了、有的留在外面：按布料实际轮廓（旋转、褶皱后）找位置，并用满整块地毯，不再只撒在包围盒中央。
- 扫描时临时关闭桌面的“对齐到网格”，让图标可以重叠放到小地毯下；点“把图标放回去”时自动恢复。
- 放回时确保图标精确回到原来的位置。

### 提示
- 先退出旧 Rug，再运行 `Start-Rug.cmd`。
- 扫图标前关闭“自动排列图标”。
- 非官方版本；原版权与致谢见 LICENSE 与 README。
