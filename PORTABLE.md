# Windows 便携版说明

## 运行

下载 DevKit-Windows-x64.exe 后直接双击。第一次打开会校验内置压缩包并解压到 `%LOCALAPPDATA%\DevKit-Desktop\5.3.6.4\DevKit`，随后启动 DevKit。以后双击相同的 EXE 即可，无需联网或管理员权限。移除前先备份项目、设置及自行添加的内容，再删除本版本目录和下载的文件。

如果想自己选择存放位置，可以把备用 ZIP 完整解压到可写的文件夹，再打开其中的 DevKit.exe。包内的 dk.exe 是命令行入口，RigStudio.exe 用来直接进入同一窗口中的角色工作室。两个下载包都没有代码签名，可用 PowerShell 的 Get-FileHash 对照发布页的 SHA256SUMS.txt 检查文件。

首次运行可以从「全部工具」固定常用功能。主界面可以进入桌宠和角色问答，小游戏入口在问答内。游戏库从本机已安装的游戏和客户端获取列表。

## 可选组件

- 绘画、桌宠、角色动画和小游戏不需要 AI 模型。模型文件、合成语音运行环境、FFmpeg、浏览器均未打包。
- 本地文字推理使用 llama.cpp 的 llama-completion.exe 及同版依赖，放在 runtime/llama。通过本地 AI 选取可信的 GGUF 模型。角色对话需 Gemma 3 4B IT，普通文字任务可选兼容 ChatML 的模型。命令行默认使用 runtime/models/Qwen3-1.7B-Q8_0.gguf。本公开版以文字对话为主，内置问候音频独立于模型。
- 网页检查使用电脑上已有的 Edge 或 Chrome。视频工具需要 runtime/ffmpeg/ffmpeg.exe。只处理自己信任的本地网页和文件。

## 本机数据

画稿与工程请另存到自己的文件夹。设置、模型路径和游戏库记录等可能写在程序目录，笔刷和色板保存在当前用户的本机应用数据目录。分享给朋友时请分享原始下载链接，不要重新压缩用过的程序文件夹。

## 授权与署名

原创程序代码见 LICENSE，角色约定见 CHARACTER.md。音乐及语音来源见 app/desktop/design/music/CREDITS.md。Node.js 的许可随附在 runtime/node/LICENSE，各个软件依赖的许可在 node_modules 的对应目录。
