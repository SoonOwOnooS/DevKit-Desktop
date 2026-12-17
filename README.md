# 莉莉娅丝 · DevKit

Windows x64 桌面工具箱。给分层角色补图、绑定骨骼、播放动作，或者把莉莉娅丝留在桌面上。

**[打开下载网页](https://soonowonoos.github.io/DevKit-Desktop/)　·　[下载 Windows EXE](https://github.com/SoonOwOnooS/DevKit-Desktop/releases/latest/download/DevKit-Windows-x64.exe)　·　[备用 ZIP](https://github.com/SoonOwOnooS/DevKit-Desktop/releases/latest/download/DevKit-Windows-x64.zip)　·　[查看更新和校验值](https://github.com/SoonOwOnooS/DevKit-Desktop/releases/latest)**

下载后双击 DevKit-Windows-x64.exe 即可打开。首次运行会在本机准备程序文件，之后双击同一个文件即可再次启动。Windows 10 / 11 x64，需要 .NET Framework 4.8。程序自带 Node.js。也可以完整解压备用 ZIP，进入 DevKit 文件夹并运行 DevKit.exe。

![DevKit 绘画区](docs/art/linked-paint.png)

## 先画一笔

| 操作 | 快捷键 |
| --- | --- |
| 切换绘画工作区 | Ctrl + Shift + P |
| 工作室中补图，或从绘画区回传 | Ctrl + Enter |
| 查看绘画快捷键 | Shift + / |
| 切换笔尖，打开笔刷库，打开色板 | 1–8、F6、F7 |
| 切换笔压，切换像素显示 | Shift + P、F4 |
| 播放工作室动画，收放侧栏 | F5、F8 |
| 另存绘画 PSD 或角色工程 | Ctrl + S |

回传时新增的补图层在传递副本中合入下方部件，已绑定的部件请保持原顺序和画布大小。工作室加载补图会重置工作室的撤销历史，画布上的分层仍然保留。另存工程不会改写主页和桌宠。复杂 PSD 混合效果可能有差异，请保留原稿。

## 莉莉娅丝要去你那儿上班？

「那我能不能在工作经历里再添一行？」

使用莉莉娅丝无需登记，写工作经历只是个可选的[角色彩蛋](CHARACTER.md)。原创程序代码采用 [MIT](LICENSE)，角色美术单独授权，音乐与语音见[署名说明](app/desktop/design/music/CREDITS.md)。

## 从源码构建

Windows x64 需安装 Node.js 24、npm、.NET Framework 4.8、Visual Studio 的 C++ x64 生成工具和 Windows SDK。在项目根目录执行

```powershell
npm ci
npm run build
.\DevKit.exe
```

[可选组件与本地数据说明](PORTABLE.md)。本仓库独立维护公开版本，GitHub 的 Source code 压缩包仅包含源码。
